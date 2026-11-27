using RenderFarm.Domain;

namespace RenderFarm.Logic;

//Strategie wybierania kolejnego podzadania do przydzielenia
//(Nie chodzi o dzielenie zadania na podzadania, tylko ktore podzadania z kolejki maja trafic
//do ktorego wezla)
public interface ISchedulingStrategy
{
    SubTask? PickNext(IReadOnlyList<SubTask> pending);
}

//Strategia bioraca pod uwage priorytet podany przez uzytkownika.
//(W przypadku remisu ten starszy)
public sealed class PriorityFirstStrategy : ISchedulingStrategy
{
    public SubTask? PickNext(IReadOnlyList<SubTask> pending)
        => pending
            .OrderByDescending(s => s.Job?.Priority ?? 0)
            .ThenBy(s => s.JobId)
            .ThenBy(s => s.Id)
            .FirstOrDefault();
}
