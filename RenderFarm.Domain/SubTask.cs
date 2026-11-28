namespace RenderFarm.Domain;

//eDefinicja podzadania
public class SubTask : IEntity
{
    public int Id { get; set; }
    public int JobId { get; set; }
    public RenderJob? Job { get; set; }
    public int FirstFrame { get; set; }
    public int LastFrame { get; set; }
    public SubTaskStatus Status { get; set; } = SubTaskStatus.Pending;
    public int Attempts { get; set; }
    public int? AssignedNodeId { get; set; }
    //Czemu progress jako double? - Bo z przedzialu 0-1
    public double Progress { get; set; }
    public string? Result { get; set; }

    public void ResetToPending()
    {
        Status = SubTaskStatus.Pending;
        AssignedNodeId = null;
        Progress = 0;
    }
}
