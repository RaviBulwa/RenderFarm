using RenderFarm.Domain;

namespace RenderFarm.Protocol;

//Protokol

// Komunikacja węzeł -> planista
public abstract record NodeMessage;
public sealed record HiMessage(NodeSpec Spec) : NodeMessage;
public sealed record ByeMessage(int NodeId) : NodeMessage;
public sealed record PingMessage(int NodeId, NodeState State, int? SubTaskId, double Progress) : NodeMessage;
public sealed record DoneMessage(int NodeId, int SubTaskId, string Result) : NodeMessage;
public sealed record AckMessage(int NodeId, int SubTaskId) : NodeMessage;
public sealed record ErrorMessage(int NodeId, int SubTaskId, string Description) : NodeMessage;

// Komunikacja planista -> węzeł
public abstract record PlannerMessage;
public sealed record WelcomeMessage(int NodeId, TimeSpan PingInterval) : PlannerMessage;
public sealed record DoMessage(int JobId, int SubTaskId, int FirstFrame, int LastFrame, double FrameTime) : PlannerMessage;
public sealed record CancelMessage(int JobId) : PlannerMessage;
