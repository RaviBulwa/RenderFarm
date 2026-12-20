
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Diagnostics;
using RenderFarm.Data;
using RenderFarm.Data.Sqlite;
using RenderFarm.Domain;
using RenderFarm.Logic;
using RenderFarm.Orchestration;
using RenderFarm.Protocol;
using RenderFarm.Web;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;
var services = builder.Services;

var inMemory = string.Equals(config["Persistence:Provider"], "InMemory", StringComparison.OrdinalIgnoreCase);
string? dbPath = null;
if (inMemory)
{
    services.AddSingleton<IUserRepository, InMemoryUserRepository>();
    services.AddSingleton<IJobRepository, InMemoryJobRepository>();
    services.AddSingleton<ISubTaskRepository, InMemorySubTaskRepository>();
    services.AddSingleton<INodeRepository, InMemoryNodeRepository>();
}
else
{
    var configured = config["Persistence:DatabasePath"];
    dbPath = Path.GetFullPath(string.IsNullOrWhiteSpace(configured)
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RenderFarm", "renderfarm.db")
        : configured);
    if (Directory.Exists(dbPath) || dbPath.EndsWith(Path.DirectorySeparatorChar))
        dbPath = Path.Combine(dbPath, "renderfarm.db");
    Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);
    services.AddSqlitePersistence($"Data Source={dbPath}");
}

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

services.AddSingleton<AuthService>();
services.AddSingleton<UserService>();
services.AddSingleton<JobService>();
services.AddSingleton<AdminService>();
services.AddSingleton<StatsService>();
services.AddSingleton<RecoveryService>();

services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = "renderfarm.auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Strict;
        o.ExpireTimeSpan = TimeSpan.FromHours(8);
        o.SlidingExpiration = true;
    });
services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();
if (dbPath != null)
    app.Logger.LogInformation("Database: {Path}", dbPath);

app.UseExceptionHandler(errorApp => errorApp.Run(async ctx =>
{
    var ex = ctx.Features.Get<IExceptionHandlerFeature>()?.Error;
    var (status, message) = ex switch
    {
        KeyNotFoundException => (404, ex.Message),
        UnauthorizedAccessException => (403, ex.Message),
        ArgumentException => (400, ex.Message),
        InvalidOperationException => (409, ex.Message),
        BadHttpRequestException bad => (bad.StatusCode, "Invalid request (check the data format)."),
        _ => (500, "Internal server error.")
    };
    if (status == 500)
    {
        app.Logger.LogError(ex, "Unhandled exception at {Path}", ctx.Request.Path);
    }
    ctx.Response.StatusCode = status;
    await ctx.Response.WriteAsJsonAsync(new ErrorBody(message));
}));

if (!inMemory)
{
    app.Services.InitializeSqliteDatabase();
}

var users = app.Services.GetRequiredService<IUserRepository>();
if (users.GetAll().Count == 0)
{
    users.Add(new User { Username = "admin", PasswordHash = PasswordHasher.Hash("admin"), Role = UserRole.Admin });
    users.Add(new User { Username = "user", PasswordHash = PasswordHasher.Hash("user"), Role = UserRole.User });
    app.Logger.LogWarning("The database was empty - default test accounts admin/admin and user/user have been created.");
}

var (nodesRemoved, requeued) = app.Services.GetRequiredService<RecoveryService>().Run();
app.Logger.LogInformation("State recovery: removed {Nodes} stale nodes, {Tasks} subtasks returned to the queue.",
    nodesRemoved, requeued);

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.MapApi();

app.Run();
