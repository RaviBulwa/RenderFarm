using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Diagnostics;
using RenderFarm.Data;
using RenderFarm.Data.Sqlite; // [sqlite]
using RenderFarm.Domain;
using RenderFarm.Logic;
using RenderFarm.Orchestration;
using RenderFarm.Protocol;
using RenderFarm.Web;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;
var services = builder.Services;

// --- Trwalosc: Sqlite (domyslnie) albo InMemory (do szybkich testow: Persistence__Provider=InMemory) ---
var inMemory = string.Equals(config["Persistence:Provider"], "InMemory", StringComparison.OrdinalIgnoreCase);
if (inMemory)
{
    services.AddSingleton<IUserRepository, InMemoryUserRepository>();
    services.AddSingleton<IJobRepository, InMemoryJobRepository>();
    services.AddSingleton<ISubTaskRepository, InMemorySubTaskRepository>();
    services.AddSingleton<INodeRepository, InMemoryNodeRepository>();
}
else
{
    services.AddSqlitePersistence(config["Persistence:ConnectionString"] ?? "Data Source=renderfarm.db"); // [sqlite]
}

// --- Transport w pamieci, orkiestrator (symulowane wezly), planista ---
services.AddSingleton<InMemoryNetwork>();
services.AddSingleton<IPlannerTransport>(sp => sp.GetRequiredService<InMemoryNetwork>());
services.AddSingleton<INodeConnector>(sp => sp.GetRequiredService<InMemoryNetwork>());
services.AddSingleton(new SimulationOptions { TimeUnit = TimeSpan.FromMilliseconds(config.GetValue("Simulation:TimeUnitMs", 500)) });
services.AddSingleton<Orchestrator>();
services.AddSingleton<IOrchestratorControl>(sp => sp.GetRequiredService<Orchestrator>());
services.AddSingleton<SchedulerOptions>();
services.AddSingleton<ISchedulingStrategy, PriorityFirstStrategy>();
services.AddSingleton<IJobSplitter, EvenJobSplitter>();
services.AddSingleton<Scheduler>();
services.AddHostedService<SchedulerHostedService>();

// --- Logika aplikacji ---
services.AddSingleton<AuthService>();
services.AddSingleton<UserService>();
services.AddSingleton<JobService>();
services.AddSingleton<AdminService>();
services.AddSingleton<StatsService>();
services.AddSingleton<RecoveryService>();

// --- HTTP: logowanie ciasteczkiem, JSON z enumami jako tekst ---
services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = "renderfarm.auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Strict; //podstawowa ochrona przed CSRF
        o.ExpireTimeSpan = TimeSpan.FromHours(8);
        o.SlidingExpiration = true;
    });
services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

// --- Jednolita obsluga bledow: wyjatki logiki -> kody HTTP + { "error": "..." } ---
app.UseExceptionHandler(errorApp => errorApp.Run(async ctx =>
{
    var ex = ctx.Features.Get<IExceptionHandlerFeature>()?.Error;
    var (status, message) = ex switch
    {
        KeyNotFoundException => (404, ex.Message),
        UnauthorizedAccessException => (403, ex.Message),
        ArgumentException => (400, ex.Message),
        InvalidOperationException => (409, ex.Message),
        BadHttpRequestException bad => (bad.StatusCode, "Nieprawidłowe żądanie (sprawdź format danych)."),
        _ => (500, "Wewnętrzny błąd serwera.")
    };
    if (status == 500)
    {
        app.Logger.LogError(ex, "Nieobsluzony wyjatek w {Path}", ctx.Request.Path);
    }
    ctx.Response.StatusCode = status;
    await ctx.Response.WriteAsJsonAsync(new ErrorBody(message));
}));

// --- Inicjalizacja danych ---
if (!inMemory)
{
    app.Services.InitializeSqliteDatabase(); // [sqlite]
}

var users = app.Services.GetRequiredService<IUserRepository>();
if (users.GetAll().Count == 0)
{
    //Konta startowe - tylko do rozwoju/prezentacji, na prawdziwym wdrozeniu trzeba zmienic haslo admina.
    users.Add(new User { Username = "admin", PasswordHash = PasswordHasher.Hash("admin"), Role = UserRole.Admin });
    users.Add(new User { Username = "user", PasswordHash = PasswordHasher.Hash("user"), Role = UserRole.User });
    app.Logger.LogWarning("Baza byla pusta - utworzono konta testowe admin/admin oraz user/user.");
}

var (nodesRemoved, requeued) = app.Services.GetRequiredService<RecoveryService>().Run();
app.Logger.LogInformation("Odtworzenie stanu: usunieto {Nodes} starych wezlow, {Tasks} podzadan wrocilo do kolejki.",
    nodesRemoved, requeued);

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.MapApi();

app.Run();
