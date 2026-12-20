using RenderFarm.Domain;
using RenderFarm.Protocol;

namespace RenderFarm.Logic;
//Definicje akcji dla administratora. W tym zlecanie akcji do orkiestratora
public sealed record NodeInfo(Node Node, int? JobId);

public sealed class AdminService
{
    public const int MaxSpawnCount = 50;
    public const double MaxNodePower = 100;
    public const double MaxDelaySeconds = 3600;

    private readonly IOrchestratorControl _orchestrator;
    private readonly INodeRepository _nodes;
    private readonly ISubTaskRepository _subTasks;

    public AdminService(IOrchestratorControl orchestrator, INodeRepository nodes, ISubTaskRepository subTasks)
    {
        _orchestrator = orchestrator;
        _nodes = nodes;
        _subTasks = subTasks;
    }

    public void AddNode(NodeSpec spec)
    {
        ValidateSpec(spec);
        _orchestrator.Execute(new NewNodeCommand(spec));
    }

    public void SpawnNodes(int count, NodeSpec spec)
    {
        if (count is < 1 or > MaxSpawnCount)
            throw new ArgumentException($"Number of nodes must be between 1 and {MaxSpawnCount}.");
        ValidateSpec(spec);
        _orchestrator.Execute(new SpawnBatchCommand(count, spec));
    }

    public void CloseNode(int nodeId)
    {
        RequireNode(nodeId);
        _orchestrator.Execute(new CloseNodeCommand(nodeId));
    }

    public void KillNode(int nodeId, TimeSpan delay)
    {
        RequireNode(nodeId);
        ValidateDelay(delay);
        _orchestrator.Execute(new KillNodeCommand(nodeId, delay));
    }

    public void FreezeNode(int nodeId, TimeSpan delay)
    {
        RequireNode(nodeId);
        ValidateDelay(delay);
        _orchestrator.Execute(new FreezeNodeCommand(nodeId, delay));
    }

    public void UnfreezeNode(int nodeId)
    {
        RequireNode(nodeId);
        _orchestrator.Execute(new UnfreezeNodeCommand(nodeId));
    }

    public void RemoveNode(int nodeId)
    {
        var node = RequireNode(nodeId);
        if (node.State != NodeState.Dead)
            throw new InvalidOperationException("Only a dead node can be removed.");
        _nodes.Remove(nodeId);
    }

    public IReadOnlyList<NodeInfo> GetNodeInfo() =>
        _nodes.GetAll()
              .OrderBy(n => n.Id)
              .Select(n => new NodeInfo(
                  n,
                  n.CurrentSubTaskId is int id ? _subTasks.GetById(id)?.JobId : null))
              .ToList();

    private Node RequireNode(int nodeId)
        => _nodes.GetById(nodeId) ?? throw new KeyNotFoundException("Node not found.");

    private static void ValidateSpec(NodeSpec spec)
    {
        if (!(spec.Power > 0) || spec.Power > MaxNodePower)
            throw new ArgumentException($"Node power must be greater than 0 and at most {MaxNodePower}.");
    }

    private static void ValidateDelay(TimeSpan delay)
    {
        if (delay < TimeSpan.Zero || delay.TotalSeconds > MaxDelaySeconds)
            throw new ArgumentException($"Delay must be between 0 and {MaxDelaySeconds} seconds.");
    }
}
