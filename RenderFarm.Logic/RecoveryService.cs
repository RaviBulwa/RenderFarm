using RenderFarm.Domain;

namespace RenderFarm.Logic;

//Przy trwalej bazie stan z poprzedniego uruchomienia przezywa restart, a symulowane wezly - nie.
//Wiec na starcie: usuwamy stare wezly i oddajemy do kolejki podzadania, ktore wisialy na tych wezlach.
public sealed class RecoveryService
{
    private readonly INodeRepository _nodes;
    private readonly ISubTaskRepository _subTasks;

    public RecoveryService(INodeRepository nodes, ISubTaskRepository subTasks)
    {
        _nodes = nodes;
        _subTasks = subTasks;
    }

    public (int NodesRemoved, int SubTasksRequeued) Run()
    {
        var requeued = 0;
        foreach (var subTask in _subTasks.GetByStatus(SubTaskStatus.Assigned))
        {
            subTask.ResetToPending();
            _subTasks.Update(subTask);
            requeued++;
        }

        var nodes = _nodes.GetAll();
        foreach (var node in nodes)
        {
            _nodes.Remove(node.Id);
        }
        return (nodes.Count, requeued);
    }
}
