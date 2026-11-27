using RenderFarm.Domain;
using RenderFarm.Protocol;

namespace RenderFarm.Orchestration;

//Definicja Orkiestratora
public sealed class Orchestrator : IOrchestratorControl
{
    private readonly INodeConnector _connector;
    private readonly NodeFactory _factory;
    private readonly List<SimulatedNode> _nodes = new();
    private readonly object _lock = new();

    public Orchestrator(INodeConnector connector, SimulationOptions options)
    {
        _connector = connector;
        _factory = new NodeFactory(options);
    }

    public IReadOnlyList<SimulatedNode> Nodes
    {
        get
        {
            lock (_lock)
            {
                return _nodes.ToList();
            }
        }
    }

    public void Execute(OrchestratorCommand command)
    {
        switch (command)
        {
            case NewNodeCommand c:
                Spawn(c.Spec);
                break;

            case SpawnBatchCommand c:
                for (var i = 0; i < c.Count; i++)
                {
                    Spawn(c.Spec);
                }
                break;

            case CloseNodeCommand c:
                _ = Find(c.NodeId)?.CloseAsync();
                break;

            case KillNodeCommand c:
                After(c.Delay, () => Find(c.NodeId)?.Kill());
                break;

            case FreezeNodeCommand c:
                After(c.Delay, () => Find(c.NodeId)?.Freeze());
                break;

            case UnfreezeNodeCommand c:
                Find(c.NodeId)?.Unfreeze();
                break;
        }
    }

    private void Spawn(NodeSpec spec)
    {
        var node = _factory.Create(spec, _connector.Connect());
        lock (_lock)
        {
            _nodes.Add(node);
        }
        node.Start();
    }

    private static void After(TimeSpan delay, Action action)
    {
        //Freeze stopuje wezel dopoki administrator nie zrobi unfreeze.
        //Delay to po jakim czasie zaczyna sie freeze
        if (delay <= TimeSpan.Zero)
        {
            action();
            return;
        }

        _ = Task.Run(async () =>
        {
            await Task.Delay(delay);
            action();
        });
    }

    private SimulatedNode? Find(int nodeId)
    {
        lock (_lock)
        {
            return _nodes.FirstOrDefault(n => n.NodeId == nodeId);
        }
    }
}
