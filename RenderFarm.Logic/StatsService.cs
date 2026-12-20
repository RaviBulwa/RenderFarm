using RenderFarm.Domain;

namespace RenderFarm.Logic;

public sealed record FarmStats(
    int NodesIdle, int NodesBusy, int NodesDead,
    int JobsQueued, int JobsRunning, int JobsCompleted, int JobsAborted, int JobsCancelled,
    int SubTasksPending, int SubTasksAssigned, int SubTasksCompleted);

//Podsumowanie stanu farmy do panelu administratora.
public sealed class StatsService
{
    private readonly INodeRepository _nodes;
    private readonly IJobRepository _jobs;
    private readonly ISubTaskRepository _subTasks;

    public StatsService(INodeRepository nodes, IJobRepository jobs, ISubTaskRepository subTasks)
    {
        _nodes = nodes;
        _jobs = jobs;
        _subTasks = subTasks;
    }

    public FarmStats Get()
    {
        var nodes = _nodes.GetAll();
        var jobs = _jobs.GetAll();
        return new FarmStats(
            nodes.Count(n => n.State == NodeState.Idle),
            nodes.Count(n => n.State == NodeState.Busy),
            nodes.Count(n => n.State == NodeState.Dead),
            jobs.Count(j => j.Status == JobStatus.Queued),
            jobs.Count(j => j.Status == JobStatus.Running),
            jobs.Count(j => j.Status == JobStatus.Completed),
            jobs.Count(j => j.Status == JobStatus.Aborted),
            jobs.Count(j => j.Status == JobStatus.Cancelled),
            _subTasks.GetByStatus(SubTaskStatus.Pending).Count,
            _subTasks.GetByStatus(SubTaskStatus.Assigned).Count,
            _subTasks.GetByStatus(SubTaskStatus.Completed).Count);
    }
}
