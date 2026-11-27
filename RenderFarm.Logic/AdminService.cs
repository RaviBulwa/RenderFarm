using RenderFarm.Domain;
using RenderFarm.Protocol;

namespace RenderFarm.Logic;
//Definicje akcji dla administratora. W tym zlecanie akcji do orkiestratora
public sealed class AdminService
{
    private readonly IOrchestratorControl _orchestrator;
    private readonly INodeRepository _nodes;

    public AdminService(IOrchestratorControl orchestrator, INodeRepository nodes)
    {
        _orchestrator = orchestrator;
        _nodes = nodes;
    }

    public void AddNode(NodeSpec spec) => _orchestrator.Execute(new NewNodeCommand(spec));
    public void SpawnNodes(int count, NodeSpec spec) => _orchestrator.Execute(new SpawnBatchCommand(count, spec));
    public void CloseNode(int nodeId) => _orchestrator.Execute(new CloseNodeCommand(nodeId));
    public void KillNode(int nodeId, TimeSpan delay) => _orchestrator.Execute(new KillNodeCommand(nodeId, delay));
    public void FreezeNode(int nodeId, TimeSpan delay) => _orchestrator.Execute(new FreezeNodeCommand(nodeId, delay));
    public void UnfreezeNode(int nodeId) => _orchestrator.Execute(new UnfreezeNodeCommand(nodeId));

    public IReadOnlyList<Node> GetNodes() => _nodes.GetAll();
}
