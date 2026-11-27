namespace RenderFarm.Domain;

public class Node : IEntity
{
    public int Id { get; set; }
    public NodeSpec Spec { get; set; } = new(1, 1);
    public NodeState State { get; set; } = NodeState.Idle;
    public DateTime LastSeen { get; set; }
    public int? CurrentSubTaskId { get; set; }
}
