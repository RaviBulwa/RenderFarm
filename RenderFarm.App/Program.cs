using System.Globalization;
using RenderFarm.Data;
using RenderFarm.Domain;
using RenderFarm.Logic;
using RenderFarm.Orchestration;
using RenderFarm.Protocol;

//Skladanie warstw aplikacji
var users = new InMemoryUserRepository();
var jobs = new InMemoryJobRepository();
var subTasks = new InMemorySubTaskRepository();
var nodes = new InMemoryNodeRepository();

var network = new InMemoryNetwork();
var scheduler = new Scheduler(network, nodes, jobs, subTasks, new PriorityFirstStrategy(), new SchedulerOptions());
var orchestrator = new Orchestrator(network, new SimulationOptions());

var auth = new AuthService(users);
var jobService = new JobService(jobs, subTasks, new EvenJobSplitter());
var adminService = new AdminService(orchestrator, nodes, subTasks);

// konta do testow. kolejne mozna tworzyc z konta admina
users.Add(new User { Username = "admin", PasswordHash = AuthService.Hash("admin"), Role = UserRole.Admin });
users.Add(new User { Username = "user", PasswordHash = AuthService.Hash("user"), Role = UserRole.User });

using var cts = new CancellationTokenSource();
var schedulerTask = Task.Run(() => scheduler.RunAsync(cts.Token));

Console.WriteLine("Render Farm (accounts: admin/admin, user/user)");

//glowna petla programu
while (true)
{
    Console.WriteLine();
    Console.Write("Username (empty = exit): ");
    var name = Console.ReadLine();
    if (string.IsNullOrWhiteSpace(name))
    {
        break;
    }
    Console.Write("Password: ");
    var password = Console.ReadLine() ?? "";

    var user = auth.Login(name, password);
    if (user == null)
    {
        Console.WriteLine("Invalid credentials.");
        continue;
    }

    if (user.Role == UserRole.Admin)
    {
        AdminMenu(user);
    }
    else
    {
        UserMenu(user);
    }
}

//??
cts.Cancel();
try 
{ 
    await schedulerTask;
} catch (OperationCanceledException)
{ 

}

// Warstwa widoku w konsoli
void UserMenu(User user)
{
    while (true)
    {
        Console.WriteLine();
        Console.WriteLine($"--- User: {user.Username} ---");
        Console.WriteLine("1) Create job   2) My jobs   3) Cancel job   0) Logout");
        var choice = Console.ReadLine();
        if (choice == null)
        {
            return;
        }
        switch (choice)
        {
            case "1":
                try
                {
                    var created = jobService.CreateJob(
                        user.Id,
                        ReadInt("Frame count", 100),
                        ReadDouble("Frame time (time units)", 2),
                        ReadInt("Priority (higher = more important)", 1),
                        ReadInt("Requested nodes", 2));
                    Console.WriteLine($"Created job #{created.Job.Id} split into {created.SubTaskCount} subtask(s).");
                }
                catch (ArgumentOutOfRangeException ex)
                {
                    Console.WriteLine($"Invalid input: {ex.Message}");
                }
                break;

            case "2":
                foreach (var info in jobService.GetJobsOf(user.Id))
                {
                    var job = info.Job;
                    Console.WriteLine($"#{job.Id} {job.Status,-9} prio={job.Priority} frames={job.FrameCount} nodes={job.RequestedNodes} progress={info.Progress:F0}%");
                }
                break;

            case "3":
                var cancelled = jobService.CancelJob(user.Id, ReadInt("Job id", 0));
                Console.WriteLine(cancelled ? "Job cancelled." : "Cannot cancel this job.");
                break;

            case "0":
                return;
        }
    }
}

void AdminMenu(User admin)
{
    while (true)
    {
        Console.WriteLine();
        Console.WriteLine($"--- Admin: {admin.Username} ---");
        Console.WriteLine("1) Create user   2) Add node   3) Spawn nodes   4) List nodes   5) Freeze node");
        Console.WriteLine("6) Unfreeze node   7) Kill node   8) Close node   0) Logout");
        var choice = Console.ReadLine();
        if (choice == null)
        {
            return;
        }

        switch (choice)
        {
            case "1":
                try
                {
                    Console.Write("New username: ");
                    var newName = Console.ReadLine() ?? "";
                    Console.Write("Password: ");
                    var newPassword = Console.ReadLine() ?? "";
                    auth.CreateUser(admin, newName, newPassword);
                    Console.WriteLine("User created.");
                }
                catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
                {
                    Console.WriteLine($"Cannot create user: {ex.Message}");
                }
                break;

            case "2":
                adminService.AddNode(ReadSpec());
                break;

            case "3":
                adminService.SpawnNodes(ReadInt("How many nodes", 3), ReadSpec());
                break;

            case "4":
                foreach (var info in adminService.GetNodeInfo())
                {
                    var n = info.Node;
                    Console.WriteLine($"#{n.Id} {n.State,-5} power={n.Spec.Power} " +
                                      $"job={(info.JobId?.ToString() ?? "-")} " +
                                      $"subtask={(n.CurrentSubTaskId?.ToString() ?? "-")}");
                }
                break;

            case "5":
                adminService.FreezeNode(ReadInt("Node id", 0), TimeSpan.FromSeconds(ReadDouble("Delay (seconds, 0 = now)", 0)));
                break;

            case "6":
                adminService.UnfreezeNode(ReadInt("Node id", 0));
                break;

            case "7":
                adminService.KillNode(ReadInt("Node id", 0), TimeSpan.FromSeconds(ReadDouble("Delay (seconds, 0 = now)", 0)));
                break;

            case "8":
                adminService.CloseNode(ReadInt("Node id", 0));
                break;

            case "0":
                return;
        }
    }
}

NodeSpec ReadSpec() => new NodeSpec(ReadDouble("Power (1 = normal)", 1));

int ReadInt(string prompt, int defaultValue)
{
    Console.Write($"{prompt} [{defaultValue}]: ");
    return int.TryParse(Console.ReadLine(), out var value) ? value : defaultValue;
}

double ReadDouble(string prompt, double defaultValue)
{
    Console.Write($"{prompt} [{defaultValue}]: ");
    var text = Console.ReadLine();
    return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : defaultValue;
}
