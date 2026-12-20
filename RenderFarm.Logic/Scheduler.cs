using RenderFarm.Domain;
using RenderFarm.Protocol;

namespace RenderFarm.Logic;

public sealed class Scheduler
{
    private readonly IPlannerTransport _transport;
    private readonly INodeRepository _nodes;
    private readonly IJobRepository _jobs;
    private readonly ISubTaskRepository _subTasks;
    private readonly ISchedulingStrategy _strategy;
    private readonly SchedulerOptions _options;

    private readonly Dictionary<int, Guid> _nodeToConnection = new();

    public Scheduler(IPlannerTransport transport, INodeRepository nodes, IJobRepository jobs,
        ISubTaskRepository subTasks, ISchedulingStrategy strategy, SchedulerOptions options)
    {
        _transport = transport;
        _nodes = nodes;
        _jobs = jobs;
        _subTasks = subTasks;
        _strategy = strategy;
        _options = options;
    }

    public async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            while (_transport.Incoming.TryRead(out var envelope))
            {
                await HandleAsync(envelope, ct);
            }

            DetectDeadNodes();
            await DetectUnacknowledgedAsync(ct); 
            await HandleStoppedJobsAsync(ct);
            await DispatchAsync(ct);

            try
            {
                await Task.Delay(_options.Tick, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
   
    private async Task HandleAsync(Envelope envelope, CancellationToken ct)
    {
        switch (envelope.Message)
        {
            case HiMessage hi:
                await OnHiAsync(envelope.ConnectionId, hi, ct);
                break;
            case PingMessage ping:
                await OnPingAsync(envelope.ConnectionId, ping, ct);
                break;
            case AckMessage ack:
                OnAck(ack);
                break;
            case DoneMessage done:
                OnDone(done);
                break;
            case ErrorMessage error:
                OnError(error);
                break;
            case ByeMessage bye:
                OnBye(bye);
                break;
        }
    }

    private async Task OnHiAsync(Guid connectionId, HiMessage hi, CancellationToken ct)
    {
        var node = _nodes.Add(new Node
        {
            Spec = hi.Spec,
            State = NodeState.Idle,
            LastSeen = DateTime.UtcNow
        });
        _nodeToConnection[node.Id] = connectionId;
        await _transport.SendAsync(connectionId, new WelcomeMessage(node.Id, _options.PingInterval), ct);
    }

    private async Task OnPingAsync(Guid connectionId, PingMessage ping, CancellationToken ct)
    {
        var node = _nodes.GetById(ping.NodeId);
        if (node == null)
        {
            return;
        }

        if (node.State == NodeState.Dead)
        {
            _nodeToConnection[node.Id] = connectionId;

            if (ping.SubTaskId is int staleId)
            {
                var stale = _subTasks.GetById(staleId);
                if (stale != null)
                {
                    await _transport.SendAsync(connectionId, new CancelMessage(stale.JobId), ct);
                }
            }

            node.State = NodeState.Idle;
            node.CurrentSubTaskId = null;
        }

        node.LastSeen = DateTime.UtcNow;
        _nodes.Update(node);

        if (ping.SubTaskId is int subTaskId)
        {
            var subTask = _subTasks.GetById(subTaskId);
            if (subTask != null && subTask.Status == SubTaskStatus.Assigned && subTask.AssignedNodeId == node.Id)
            {
                subTask.Progress = Math.Clamp(ping.Progress, 0, 1);
                _subTasks.Update(subTask);
            }
        }
    }
    
    private void OnDone(DoneMessage done)
    {
        var subTask = _subTasks.GetById(done.SubTaskId);
        var node = _nodes.GetById(done.NodeId);
        if (subTask == null || node == null)
        {
            return;
        }

        if (subTask.Status != SubTaskStatus.Assigned || subTask.AssignedNodeId != node.Id)
        {
            return;
        }

        subTask.Status = SubTaskStatus.Completed;
        subTask.Progress = 1;
        subTask.Result = done.Result;
        _subTasks.Update(subTask);

        Release(node);
        CompleteJobIfFinished(subTask.JobId);
    }

    private void OnError(ErrorMessage error)
    {
        var subTask = _subTasks.GetById(error.SubTaskId);
        var node = _nodes.GetById(error.NodeId);
        if (subTask == null || node == null)
        {
            return;
        }
        if (subTask.Status != SubTaskStatus.Assigned || subTask.AssignedNodeId != node.Id)
        {
            return;
        }

        Release(node);
        FailSubTask(subTask);
    }

    private void OnBye(ByeMessage bye)
    {
        var node = _nodes.GetById(bye.NodeId);
        if (node == null)
        {
            return;
        }

        if (node.CurrentSubTaskId is int subTaskId)
        {
            var subTask = _subTasks.GetById(subTaskId);
            if (subTask != null && subTask.Status == SubTaskStatus.Assigned)
            {
                subTask.ResetToPending();
                _subTasks.Update(subTask);
            }
        }

        _nodeToConnection.Remove(node.Id);
        _nodes.Remove(node.Id);
    }

    private void OnAck(AckMessage ack)
    {
        var subTask = _subTasks.GetById(ack.SubTaskId);
        var node = _nodes.GetById(ack.NodeId);
        if (subTask == null || node == null) {
            return;
        }

        if (subTask.Status != SubTaskStatus.Assigned || subTask.AssignedNodeId != node.Id) {
            return;
        }

        subTask.Acknowledged = true;
        _subTasks.Update(subTask);

        node.LastSeen = DateTime.UtcNow;
        _nodes.Update(node);
    }

    private async Task DetectUnacknowledgedAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        foreach (var subTask in _subTasks.GetByStatus(SubTaskStatus.Assigned))
        {
            if (subTask.Acknowledged
                || subTask.AssignedAt is not DateTime assignedAt
                || now - assignedAt <= _options.AckTimeout) {
                continue;
            }

            var nodeId = subTask.AssignedNodeId;
            var jobId = subTask.JobId;
            FailSubTask(subTask);

            if (nodeId is not int id) {
                continue;
            }

            var node = _nodes.GetById(id);
            if (node == null) {
                continue;
            }

            node.State = NodeState.Dead;
            node.CurrentSubTaskId = null;
            _nodes.Update(node);

            if (_nodeToConnection.TryGetValue(id, out var connectionId)) {
                await _transport.SendAsync(connectionId, new CancelMessage(jobId), ct);
            }
        }
    }

    private void DetectDeadNodes()
    {
        var now = DateTime.UtcNow;
        foreach (var node in _nodes.GetAll())
        {
            if (node.State == NodeState.Dead)
            {
                continue;
            }
            if (now - node.LastSeen <= _options.NodeTimeout)
            {
                continue;
            }

            node.State = NodeState.Dead;
            var subTaskId = node.CurrentSubTaskId;
            node.CurrentSubTaskId = null;
            _nodes.Update(node);

            if (subTaskId is int id)
            {
                var subTask = _subTasks.GetById(id);
                if (subTask != null && subTask.Status == SubTaskStatus.Assigned)
                {
                    FailSubTask(subTask);
                }
            }
        }
    }

    private void FailSubTask(SubTask subTask)
    {
        subTask.Attempts++;
        subTask.ResetToPending();
        _subTasks.Update(subTask);

        if (subTask.Attempts >= _options.MaxAttempts)
        {
            AbortJob(subTask.JobId);
        }
    }

    private void AbortJob(int jobId)
    {
        var job = _jobs.GetById(jobId);
        if (job == null || job.IsFinished())
        {
            return;
        }
        job.Status = JobStatus.Aborted;
        job.FinishedAt = DateTime.UtcNow;
        _jobs.Update(job);
    }
    
    private async Task HandleStoppedJobsAsync(CancellationToken ct)
    {
        var candidates = _subTasks.GetByStatus(SubTaskStatus.Assigned)
            .Concat(_subTasks.GetByStatus(SubTaskStatus.Pending))
            .ToList();

        foreach (var subTask in candidates)
        {
            var job = _jobs.GetById(subTask.JobId);
            if (job == null)
            {
                continue;
            }
            if (job.Status != JobStatus.Cancelled && job.Status != JobStatus.Aborted)
            {
                continue;
            }
            if (subTask.Status == SubTaskStatus.Assigned && subTask.AssignedNodeId is int nodeId)
            {
                if (_nodeToConnection.TryGetValue(nodeId, out var connectionId))
                {
                    await _transport.SendAsync(connectionId, new CancelMessage(job.Id), ct);
                }

                var node = _nodes.GetById(nodeId);
                if (node != null && node.State != NodeState.Dead)
                {
                    Release(node);
                }
            }

            subTask.Status = SubTaskStatus.Cancelled;
            subTask.AssignedNodeId = null;
            _subTasks.Update(subTask);
        }
    }

    private List<PendingWork> GetRunnableWork()
    {
        var result = new List<PendingWork>();
        foreach (var subTask in _subTasks.GetByStatus(SubTaskStatus.Pending))
        {
            var job = _jobs.GetById(subTask.JobId);
            if (job != null && job.Status is JobStatus.Queued or JobStatus.Running)
            {
                result.Add(new PendingWork(subTask, job));
            }
        }
        return result;
    }

    private async Task DispatchAsync(CancellationToken ct)
    {
        var pending = GetRunnableWork();
        if (pending.Count == 0)
        {
            return;
        }

        var idleNodes = _nodes.GetAll().Where(n => n.State == NodeState.Idle).ToList();
        foreach (var node in idleNodes)
        {
            var next = _strategy.PickNext(pending);
            if (next == null)
            {
                break;
            }
            if (!_nodeToConnection.TryGetValue(node.Id, out var connectionId))
            {
                continue;
            }
            pending.Remove(next);
            await AssignAsync(node, next, connectionId, ct);
        }

        if (pending.Count > 0)
        {
            await PreemptAsync(pending, ct);
        }
    }

    private async Task<bool> AssignAsync(Node node, PendingWork work, Guid connectionId, CancellationToken ct)
    {
        var subTask = work.SubTask;

        var job = _jobs.GetById(subTask.JobId);
        if (job == null || job.Status is not (JobStatus.Queued or JobStatus.Running))
        {
            return false;
        }

        subTask.Status = SubTaskStatus.Assigned;
        subTask.AssignedNodeId = node.Id;
        subTask.AssignedAt = DateTime.UtcNow;
        subTask.Acknowledged = false;
        subTask.Progress = 0;
        _subTasks.Update(subTask);

        node.State = NodeState.Busy;
        node.CurrentSubTaskId = subTask.Id;
        _nodes.Update(node);

        if (job.Status == JobStatus.Queued)
        {
            job.Status = JobStatus.Running;
            job.StartedAt = DateTime.UtcNow;
            _jobs.Update(job);
        }

        await _transport.SendAsync(
            connectionId,
            new DoMessage(job.Id, subTask.Id, subTask.FirstFrame, subTask.LastFrame, job.FrameTime), ct);
        return true;
    }

    private async Task PreemptAsync(List<PendingWork> pending, CancellationToken ct)
    {
        var running = new List<(SubTask Sub, RenderJob Job)>();
        foreach (var s in _subTasks.GetByStatus(SubTaskStatus.Assigned))
        {
            var j = _jobs.GetById(s.JobId);
            if (j != null && s.AssignedNodeId != null)
            {
                running.Add((s, j));
            }
        }

        while (pending.Count > 0)
        {
            var next = _strategy.PickNext(pending);
            if (next == null)
            {
                break;
            }

            var victim = running
                .Where(r => r.Job.Priority < next.Job.Priority)
                .OrderBy(r => r.Job.Priority)
                .ThenBy(r => r.Sub.Progress)
                .Cast<(SubTask Sub, RenderJob Job)?>()
                .FirstOrDefault();

            if (victim == null)
            {
                break;
            }

            running.Remove(victim.Value);
            var (victimSub, victimJob) = victim.Value;

            if (victimSub.AssignedNodeId is not int nodeId
                || _nodes.GetById(nodeId) is not { State: not NodeState.Dead } node
                || !_nodeToConnection.TryGetValue(nodeId, out var connectionId))
            {
                continue;
            }

            pending.Remove(next);

            await _transport.SendAsync(connectionId, new CancelMessage(victimJob.Id), ct);
            victimSub.ResetToPending();
            _subTasks.Update(victimSub);

            if (!await AssignAsync(node, next, connectionId, ct))
            {
                Release(node);
            }
        }
    }

    private void Release(Node node)
    {
        node.State = NodeState.Idle;
        node.CurrentSubTaskId = null;
        node.LastSeen = DateTime.UtcNow;
        _nodes.Update(node);
    }

    private void CompleteJobIfFinished(int jobId)
    {
        var job = _jobs.GetById(jobId);
        if (job == null || job.Status != JobStatus.Running)
        {
            return;
        }

        if (_subTasks.GetByJob(jobId).All(s => s.Status == SubTaskStatus.Completed))
        {
            job.Status = JobStatus.Completed;
            job.FinishedAt = DateTime.UtcNow;
            _jobs.Update(job);
        }
    }
}
