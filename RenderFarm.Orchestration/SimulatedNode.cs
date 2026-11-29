using RenderFarm.Domain;
using RenderFarm.Protocol;

namespace RenderFarm.Orchestration;

// Definicja symulowanych wezlow
public sealed class SimulatedNode
{
    private readonly INodeTransport _transport;
    private readonly SimulationOptions _options;
    private readonly CancellationTokenSource _lifetime = new();

    private CancellationTokenSource? _workCts;
    private volatile bool _frozen;
    private int _nodeId;// to nadaje planista w WELCOME
    private TimeSpan _pingInterval = TimeSpan.FromSeconds(1);
    private int? _jobId;
    private int? _subTaskId;
    private double _progress;

    public SimulatedNode(NodeSpec spec, INodeTransport transport, SimulationOptions options)
    {
        if (spec.Power <= 0) throw new ArgumentOutOfRangeException(nameof(spec), "Node power must be positive.");
        Spec = spec;
        _transport = transport;
        _options = options;
    }

    public NodeSpec Spec { get; }
    public int? NodeId => _nodeId == 0 ? null : _nodeId;
    public bool IsFrozen => _frozen;
    public bool IsStopped => _lifetime.IsCancellationRequested;

    public Task Start() => Task.Run(() => RunAsync(_lifetime.Token));

    public void Freeze() => _frozen = true; // Za pomoca tj metody orkiestrator moze symulowac zawieszenie
    public void Unfreeze() => _frozen = false;
    public void Kill() => _lifetime.Cancel(); // Umiera > znika bez komunikatu BYE

    public async Task CloseAsync() // kulturalne zamkniecie
    {
        if (IsStopped) return;
        await _transport.SendAsync(new ByeMessage(_nodeId));
        _lifetime.Cancel();
    }

    //Glowna petla wezla
    private async Task RunAsync(CancellationToken ct)
    {
        try
        {
            await _transport.SendAsync(new HiMessage(Spec), ct);

            var reader = _transport.Incoming;
            while (await reader.WaitToReadAsync(ct))
            {
                while (!_frozen && reader.TryRead(out var message))
                {
                    Handle(message, ct);
                }

                if (_frozen)
                {
                    await Task.Delay(50, ct);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void Handle(PlannerMessage message, CancellationToken ct)
    {
        switch (message)
        {
            case WelcomeMessage welcome:
                _nodeId = welcome.NodeId;
                _pingInterval = welcome.PingInterval;
                _ = Task.Run(() => PingLoopAsync(ct));
                break;

            case DoMessage work:
                if (_subTaskId != null)
                {
                    return;
                }
                _workCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                _jobId = work.JobId;
                _subTaskId = work.SubTaskId;
                _progress = 0;
                var token = _workCts.Token;
                _ = Task.Run(() => WorkAsync(work, token));
                break;

            case CancelMessage cancel:
                if (_jobId == cancel.JobId)
                {
                    _workCts?.Cancel();
                }
                break;
        }
    }

    private async Task PingLoopAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(_pingInterval, ct);
                if (_frozen)
                {
                    continue;
                }
                var state = _subTaskId == null ? NodeState.Idle : NodeState.Busy;
                await _transport.SendAsync(new PingMessage(_nodeId, state, _subTaskId, _progress), ct);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task WorkAsync(DoMessage work, CancellationToken token)
    {
        try
        {
            await _transport.SendAsync(new AckMessage(_nodeId, work.SubTaskId), token); 
            
            var totalFrames = work.LastFrame - work.FirstFrame + 1;
            var perFrame = TimeSpan.FromTicks((long)(work.FrameTime * _options.TimeUnit.Ticks / Spec.Power));

            for (var frame = 1; frame <= totalFrames; frame++)
            {
                await Task.Delay(perFrame, token);
                while (_frozen)
                {
                    await Task.Delay(50, token);
                }
                _progress = (double)frame / totalFrames;
            }

            while (_frozen)
            {
                await Task.Delay(50, token);
            }
            await _transport.SendAsync(
                new DoneMessage(_nodeId, work.SubTaskId, $"Rendered frames {work.FirstFrame}-{work.LastFrame}"),
                token);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            _jobId = null;
            _subTaskId = null;
            _progress = 0;
        }
    }
}
