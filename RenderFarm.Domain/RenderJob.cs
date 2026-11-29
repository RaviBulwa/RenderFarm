namespace RenderFarm.Domain;

//Definicja zadan zglaszanych przez uzytkownika
//(Nazwa Task kolidowala z wewnetrznym identyfikatorem, Kamil uwzgledni na diagramie klass)
public class RenderJob : IEntity
{
    public int Id { get; set; }
    public int OwnerId { get; set; }
    public int Priority { get; set; }
    public int FrameCount { get; set; }

    //Czas jest przykladowa wartoscia, to nie sa sekundy
    public double FrameTime { get; set; }

    public int RequestedNodes { get; set; }
    public JobStatus Status { get; set; } = JobStatus.Queued;
    public DateTime CreatedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }

    /*public List<SubTask> SubTasks { get; } = new();
    
    //Trzeba sie zastanowic czy nie uwzgledniac programu pojedynczego podzadania, albo przynajmniej
    //dodac uzytkownikowi Informacje ze cos sie dzieje. Bo ta metoda powoduje ze dlugo wyswietla sie "0%"
    public double Progress => SubTasks.Count == 0 ? 0 : SubTasks.Average(s => s.Progress) * 100;*/

    public bool IsFinished()
    {
        return Status is JobStatus.Completed or JobStatus.Cancelled or JobStatus.Aborted;
    }
}
