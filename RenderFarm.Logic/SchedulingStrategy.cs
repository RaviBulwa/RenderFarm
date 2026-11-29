using RenderFarm.Domain;

namespace RenderFarm.Logic;

public sealed record PendingWork(SubTask SubTask, RenderJob Job);

//Strategie wybierania kolejnego podzadania do przydzielenia
//(Nie chodzi o dzielenie zadania na podzadania, tylko ktore podzadania z kolejki maja trafic
//do ktorego wezla)
public interface ISchedulingStrategy
{
    PendingWork? PickNext(IReadOnlyList<PendingWork> pending);
}

//Strategia bioraca pod uwage priorytet podany przez uzytkownika.
//(W przypadku remisu ten starszy)
public sealed class PriorityFirstStrategy : ISchedulingStrategy
{
    public PendingWork? PickNext(IReadOnlyList<PendingWork> pending)
        => pending
            .OrderByDescending(w => w.Job.Priority)
            .ThenBy(w => w.Job.Id)
            .ThenBy(w => w.SubTask.Id)
            .FirstOrDefault();
}