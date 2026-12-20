
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using RenderFarm.Domain;
using RenderFarm.Logic;

namespace RenderFarm.Web;

public static class Endpoints
{
    private const string Scheme = CookieAuthenticationDefaults.AuthenticationScheme;
    private const string UserKey = "rf.user";

    // The currently authenticated user, freshly loaded from the database by the filter.
    // This ensures that role changes or account deletion take effect immediately,
    // rather than only after the authentication cookie expires.
    private static User Me(this HttpContext http) => (User)http.Items[UserKey]!;

    public static void MapApi(this WebApplication app)
    {
        var api = app.MapGroup("/api");

        // --- Authentication ---
        api.MapPost("/auth/login", async (LoginRequest req, AuthService auth, HttpContext http) =>
        {
            var user = auth.Login(req.Username ?? "", req.Password ?? "");
            if (user == null)
                return Results.Json(new ErrorBody("Invalid username or password."), statusCode: 401);

            var identity = new ClaimsIdentity(
                new[] { new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()) }, Scheme);
            await http.SignInAsync(Scheme, new ClaimsPrincipal(identity));
            return Results.Ok(Mapping.ToDto(user));
        });

        api.MapPost("/auth/logout", async (HttpContext http) =>
        {
            await http.SignOutAsync(Scheme);
            return Results.NoContent();
        });

        var authed = api.MapGroup("").AddEndpointFilter((c, n) => Guard(c, n, admin: false));

        authed.MapGet("/auth/me", (HttpContext http) => Results.Ok(Mapping.ToDto(http.Me())));

        authed.MapPost("/auth/password", (ChangePasswordRequest req, HttpContext http, UserService users) =>
        {
            users.ChangeOwnPassword(http.Me(), req.CurrentPassword ?? "", req.NewPassword ?? "");
            return Results.NoContent();
        });

        // --- Jobs (users can see their own jobs, administrators can see all jobs) ---
        var jobs = authed.MapGroup("/jobs");

        jobs.MapGet("", (HttpContext http, JobService svc, IUserRepository users, bool? all) =>
        {
            var me = http.Me();
            if (all == true && me.Role != UserRole.Admin)
                throw new UnauthorizedAccessException("Viewing all jobs requires administrator privileges.");

            var list = all == true ? svc.GetAllJobs() : svc.GetJobsOf(me.Id);
            var names = OwnerNames(users);
            return Results.Ok(list.OrderByDescending(i => i.Job.Id).Select(i => Mapping.ToDto(i, names)));
        });

        jobs.MapPost("", (CreateJobRequest req, HttpContext http, JobService svc, IUserRepository users) =>
        {
            var info = svc.CreateJob(http.Me().Id, req.FrameCount, req.FrameTime, req.Priority, req.RequestedNodes);
            return Results.Created($"/api/jobs/{info.Job.Id}", Mapping.ToDto(info, OwnerNames(users)));
        });

        jobs.MapGet("/{id:int}", (int id, HttpContext http, JobService svc, IUserRepository users) =>
        {
            var details = svc.GetJob(http.Me(), id);
            return Results.Ok(new JobDetailsDto(
                Mapping.ToDto(details.Info, OwnerNames(users)),
                details.SubTasks.Select(Mapping.ToDto).ToList()));
        });

        jobs.MapPost("/{id:int}/cancel", (int id, HttpContext http, JobService svc) =>
        {
            svc.CancelJob(http.Me(), id);
            return Results.NoContent();
        });

        jobs.MapDelete("/{id:int}", (int id, HttpContext http, JobService svc) =>
        {
            svc.DeleteJob(http.Me(), id);
            return Results.NoContent();
        });

        // --- Administration ---
        var admin = api.MapGroup("/admin").AddEndpointFilter((c, n) => Guard(c, n, admin: true));

        admin.MapGet("/stats", (StatsService stats) => Results.Ok(stats.Get()));

        admin.MapGet("/nodes", (AdminService svc)
            => Results.Ok(svc.GetNodeInfo().Select(Mapping.ToDto)));

        admin.MapPost("/nodes", (SpawnNodesRequest req, AdminService svc) =>
        {
            svc.SpawnNodes(req.Count, new NodeSpec(req.Power));
            return Results.Accepted(); // Nodes register asynchronously (HI/WELCOME).
        });

        admin.MapPost("/nodes/{id:int}/close", (int id, AdminService svc) =>
        {
            svc.CloseNode(id);
            return Results.Accepted();
        });

        admin.MapPost("/nodes/{id:int}/unfreeze", (int id, AdminService svc) =>
        {
            svc.UnfreezeNode(id);
            return Results.Accepted();
        });

        admin.MapPost("/nodes/{id:int}/freeze", (int id, DelayRequest? req, AdminService svc) =>
        {
            svc.FreezeNode(id, Delay(req));
            return Results.Accepted();
        });

        admin.MapPost("/nodes/{id:int}/kill", (int id, DelayRequest? req, AdminService svc) =>
        {
            svc.KillNode(id, Delay(req));
            return Results.Accepted();
        });

        admin.MapDelete("/nodes/{id:int}", (int id, AdminService svc) =>
        {
            svc.RemoveNode(id);
            return Results.NoContent();
        });

        admin.MapGet("/users", (HttpContext http, UserService svc)
            => Results.Ok(svc.List(http.Me()).Select(u => new UserListItemDto(u.Id, u.Username, u.Role, u.JobCount))));

        admin.MapPost("/users", (CreateUserRequest req, HttpContext http, AuthService auth) =>
        {
            var user = auth.CreateUser(http.Me(), req.Username ?? "", req.Password ?? "", req.Role);
            return Results.Created($"/api/admin/users/{user.Id}", Mapping.ToDto(user));
        });

        admin.MapPut("/users/{id:int}", (int id, UpdateUserRequest req, HttpContext http, UserService svc) =>
        {
            var u = svc.Update(http.Me(), id, req.Password, req.Role);
            return Results.Ok(new UserListItemDto(u.Id, u.Username, u.Role, u.JobCount));
        });

        admin.MapDelete("/users/{id:int}", (int id, HttpContext http, UserService svc) =>
        {
            svc.Delete(http.Me(), id);
            return Results.NoContent();
        });
    }

    private static TimeSpan Delay(DelayRequest? req)
    {
        var seconds = req?.DelaySeconds ?? 0;
        if (double.IsNaN(seconds) || double.IsInfinity(seconds))
            throw new ArgumentException("Delay must be a valid number.");
        return TimeSpan.FromSeconds(Math.Clamp(seconds, -1, AdminService.MaxDelaySeconds + 1));
    }

    private static Dictionary<int, string> OwnerNames(IUserRepository users)
        => users.GetAll().ToDictionary(u => u.Id, u => u.Username);

    // Authentication filter: requires the user to be logged in
    // and optionally requires administrator privileges.
    private static async ValueTask<object?> Guard(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next, bool admin)
    {
        var http = ctx.HttpContext;
        var claim = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
        User? user = null;
        if (int.TryParse(claim, out var id))
        {
            user = http.RequestServices.GetRequiredService<IUserRepository>().GetById(id);
        }

        if (user == null)
        {
            if (claim != null) await http.SignOutAsync(Scheme); // Account deleted - clear the authentication cookie.
            return Results.Json(new ErrorBody("Authentication required."), statusCode: 401);
        }
        if (admin && user.Role != UserRole.Admin)
        {
            return Results.Json(new ErrorBody("This operation requires administrator privileges."), statusCode: 403);
        }

        http.Items[UserKey] = user;
        return await next(ctx);
    }
}
