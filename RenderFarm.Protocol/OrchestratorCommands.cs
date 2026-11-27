using RenderFarm.Domain;

namespace RenderFarm.Protocol;

// Polecenia sterujące orkiestratorem (wysyła je administrator).
public abstract record OrchestratorCommand;
public sealed record NewNodeCommand(NodeSpec Spec) : OrchestratorCommand;
public sealed record SpawnBatchCommand(int Count, NodeSpec Spec) : OrchestratorCommand;
public sealed record CloseNodeCommand(int NodeId) : OrchestratorCommand;
public sealed record KillNodeCommand(int NodeId, TimeSpan Delay) : OrchestratorCommand;
public sealed record FreezeNodeCommand(int NodeId, TimeSpan Delay) : OrchestratorCommand;
public sealed record UnfreezeNodeCommand(int NodeId) : OrchestratorCommand;

public interface IOrchestratorControl
{
    void Execute(OrchestratorCommand command);
}
