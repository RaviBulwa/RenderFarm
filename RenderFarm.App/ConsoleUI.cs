using System.Globalization;
using RenderFarm.Domain;
using RenderFarm.Logic;

public sealed class ConsoleUi
{
    private readonly AuthService _auth;
    private readonly JobService _jobService;
    private readonly AdminService _adminService;

    public ConsoleUi(AuthService auth, JobService jobService, AdminService adminService)
    {
        _auth = auth;
        _jobService = jobService;
        _adminService = adminService;
    }

    public void Run()
    {
        Console.WriteLine("Render Farm (accounts: admin/admin, user/user)");

        while (true)
        {
            Console.WriteLine();
            Console.Write("Username (empty = exit): ");
            var name = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(name))
            {
                return;
            }
            Console.Write("Password: ");
            var password = Console.ReadLine() ?? "";

            var user = _auth.Login(name, password);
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
    }

    // Menu uzytkownika

    private void UserMenu(User user)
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
                case "1": CreateJob(user); break;
                case "2": ShowJobs(user); break;
                case "3": CancelJob(user); break;
                case "0": return;
            }
        }
    }

    private void CreateJob(User user)
    {
        try
        {
            var created = _jobService.CreateJob(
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
    }

    private void ShowJobs(User user)
    {
        foreach (var info in _jobService.GetJobsOf(user.Id))
        {
            var job = info.Job;
            Console.WriteLine($"#{job.Id} {job.Status,-9} prio={job.Priority} frames={job.FrameCount} " +
                              $"nodes={job.RequestedNodes} progress={info.Progress:F0}%");
        }
    }

    private void CancelJob(User user)
    {
        var cancelled = _jobService.CancelJob(user.Id, ReadInt("Job id", 0));
        Console.WriteLine(cancelled ? "Job cancelled." : "Cannot cancel this job.");
    }

    // Menu administratora

    private void AdminMenu(User admin)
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
                case "1": CreateUser(admin); break;
                case "2": _adminService.AddNode(ReadSpec()); break;
                case "3": _adminService.SpawnNodes(ReadInt("How many nodes", 3), ReadSpec()); break;
                case "4": ListNodes(); break;
                case "5": _adminService.FreezeNode(ReadInt("Node id", 0), ReadDelay()); break;
                case "6": _adminService.UnfreezeNode(ReadInt("Node id", 0)); break;
                case "7": _adminService.KillNode(ReadInt("Node id", 0), ReadDelay()); break;
                case "8": _adminService.CloseNode(ReadInt("Node id", 0)); break;
                case "0": return;
            }
        }
    }

    private void CreateUser(User admin)
    {
        try
        {
            Console.Write("New username: ");
            var newName = Console.ReadLine() ?? "";
            Console.Write("Password: ");
            var newPassword = Console.ReadLine() ?? "";
            _auth.CreateUser(admin, newName, newPassword);
            Console.WriteLine("User created.");
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            Console.WriteLine($"Cannot create user: {ex.Message}");
        }
    }

    private void ListNodes()
    {
        foreach (var info in _adminService.GetNodeInfo())
        {
            var n = info.Node;
            Console.WriteLine($"#{n.Id} {n.State,-5} power={n.Spec.Power} " +
                              $"job={(info.JobId?.ToString() ?? "-")} " +
                              $"subtask={(n.CurrentSubTaskId?.ToString() ?? "-")}");
        }
    }

    // Wczytywanie danych

    private static NodeSpec ReadSpec() => new NodeSpec(ReadDouble("Power (1 = normal)", 1));

    private static TimeSpan ReadDelay() => TimeSpan.FromSeconds(ReadDouble("Delay (seconds, 0 = now)", 0));

    private static int ReadInt(string prompt, int defaultValue)
    {
        Console.Write($"{prompt} [{defaultValue}]: ");
        return int.TryParse(Console.ReadLine(), out var value) ? value : defaultValue;
    }

    private static double ReadDouble(string prompt, double defaultValue)
    {
        Console.Write($"{prompt} [{defaultValue}]: ");
        var text = Console.ReadLine();
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : defaultValue;
    }
}