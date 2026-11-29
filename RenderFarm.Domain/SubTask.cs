namespace RenderFarm.Domain;

//eDefinicja podzadania
public class SubTask : IEntity
{
    public int Id { get; set; }
    public int JobId { get; set; }
    public int FirstFrame { get; set; }
    public int LastFrame { get; set; }
    public SubTaskStatus Status { get; set; } = SubTaskStatus.Pending;
    public int Attempts { get; set; }
    public int? AssignedNodeId { get; set; }
    public DateTime? AssignedAt { get; set; }
    public bool Acknowledged { get; set; }
    //Czemu progress jako double? - Bo z przedzialu 0-1
    public double Progress { get; set; }
    public string? Result { get; set; }

    public void ResetToPending()
    {
        Status = SubTaskStatus.Pending;
        AssignedNodeId = null;
        AssignedAt = null;
        Acknowledged = false;
        Progress = 0;
    }
}
