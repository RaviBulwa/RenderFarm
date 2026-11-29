using RenderFarm.Data;
using RenderFarm.Domain;
using RenderFarm.Logic;
using RenderFarm.Orchestration;
using RenderFarm.Protocol;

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

// Konta do testow. Kolejne mozna tworzyc z konta admina.
users.Add(new User { Username = "admin", PasswordHash = AuthService.Hash("admin"), Role = UserRole.Admin });
users.Add(new User { Username = "user", PasswordHash = AuthService.Hash("user"), Role = UserRole.User });

using var cts = new CancellationTokenSource();
var schedulerTask = Task.Run(() => scheduler.RunAsync(cts.Token));

new ConsoleUi(auth, jobService, adminService).Run();

cts.Cancel();
try
{
    await schedulerTask;
}
catch (OperationCanceledException)
{
}