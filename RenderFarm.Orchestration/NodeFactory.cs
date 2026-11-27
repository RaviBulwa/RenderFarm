using RenderFarm.Domain;
using RenderFarm.Protocol;

namespace RenderFarm.Orchestration;

// Tworzenie wezlow (Wzorzec factory)
public sealed class NodeFactory
{
    private readonly SimulationOptions _options;

    public NodeFactory(SimulationOptions options)
    {
        _options = options;
    }

    public SimulatedNode Create(NodeSpec spec, INodeTransport transport)
        => new SimulatedNode(spec, transport, _options);
}
