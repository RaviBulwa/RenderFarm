using System.Collections.Concurrent;
using System.Threading.Channels;

namespace RenderFarm.Protocol;

//Wiadomosc od wezla
public sealed record Envelope(Guid ConnectionId, NodeMessage Message);

//Strona Planisty
public interface IPlannerTransport
{
    ChannelReader<Envelope> Incoming { get; }
    ValueTask SendAsync(Guid connectionId, PlannerMessage message, CancellationToken ct = default);
}

//Strona węzła.
public interface INodeTransport
{
    ChannelReader<PlannerMessage> Incoming { get; }
    ValueTask SendAsync(NodeMessage message, CancellationToken ct = default);
}

public interface INodeConnector
{
    INodeTransport Connect();
}

//Transport na razie jest w pamieci. Jesli bedziemy chcieli zrobic gRPC/TCP to tutaj zmiany.
public sealed class InMemoryNetwork : IPlannerTransport, INodeConnector
{
    private readonly Channel<Envelope> _toPlanner = Channel.CreateUnbounded<Envelope>();
    private readonly ConcurrentDictionary<Guid, Channel<PlannerMessage>> _toNodes = new();

    public ChannelReader<Envelope> Incoming => _toPlanner.Reader;

    public INodeTransport Connect()
    {
        var id = Guid.NewGuid();
        var inbox = Channel.CreateUnbounded<PlannerMessage>();
        _toNodes[id] = inbox;
        return new NodeSide(id, inbox, _toPlanner.Writer);
    }

    public ValueTask SendAsync(Guid connectionId, PlannerMessage message, CancellationToken ct = default)
    {
        if (_toNodes.TryGetValue(connectionId, out var inbox))
        {
            return inbox.Writer.WriteAsync(message, ct);
        }
        return ValueTask.CompletedTask;
    }

    private sealed class NodeSide : INodeTransport
    {
        private readonly Guid _id;
        private readonly Channel<PlannerMessage> _inbox;
        private readonly ChannelWriter<Envelope> _outbox;

        public NodeSide(Guid id, Channel<PlannerMessage> inbox, ChannelWriter<Envelope> outbox)
        {
            _id = id;
            _inbox = inbox;
            _outbox = outbox;
        }

        public ChannelReader<PlannerMessage> Incoming => _inbox.Reader;

        public ValueTask SendAsync(NodeMessage message, CancellationToken ct = default)
            => _outbox.WriteAsync(new Envelope(_id, message), ct);
    }
}
