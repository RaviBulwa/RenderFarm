using RenderFarm.Domain;
using RenderFarm.Protocol;

namespace RenderFarm.Logic;
//Definicje akcji dla administratora. W tym zlecanie akcji do orkiestratora
public sealed record NodeInfo(Node Node, int? JobId);

public sealed class AdminService
{
    private readonly IOrchestratorControl _orchestrator;
    private readonly INodeRepository _nodes;
    private readonly ISubTaskRepository _subTasks;

    public AdminService(IOrchestratorControl orchestrator, INodeRepository nodes, ISubTaskRepository subTasks)
    {
        _orchestrator = orchestrator;
        _nodes = nodes;
        _subTasks = subTasks;
    }

    public void AddNode(NodeSpec spec) => _orchestrator.Execute(new NewNodeCommand(spec));
    public void SpawnNodes(int count, NodeSpec spec) => _orchestrator.Execute(new SpawnBatchCommand(count, spec));
    public void CloseNode(int nodeId) => _orchestrator.Execute(new CloseNodeCommand(nodeId));
    public void KillNode(int nodeId, TimeSpan delay) => _orchestrator.Execute(new KillNodeCommand(nodeId, delay));
    public void FreezeNode(int nodeId, TimeSpan delay) => _orchestrator.Execute(new FreezeNodeCommand(nodeId, delay));
    public void UnfreezeNode(int nodeId) => _orchestrator.Execute(new UnfreezeNodeCommand(nodeId));

    public IReadOnlyList<NodeInfo> GetNodeInfo() =>
        _nodes.GetAll()
              .Select(n => new NodeInfo(
                  n,
                  n.CurrentSubTaskId is int id ? _subTasks.GetById(id)?.JobId : null))
              .ToList();
}
