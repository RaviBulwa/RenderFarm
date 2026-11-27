using RenderFarm.Domain;

namespace RenderFarm.Data;

//Repozytorium jest w pamieci na razie. Pozniej bedzie implementacja bazy danych typu Code First.
public class InMemoryRepository<T> : IRepository<T> where T : class, IEntity
{
    private readonly Dictionary<int, T> _items = new();
    private readonly object _lock = new();
    private int _nextId = 1;

    public T Add(T entity)
    {
        lock (_lock)
        {
            entity.Id = _nextId++;
            _items[entity.Id] = entity;
            return entity;
        }
    }

    public T? GetById(int id)
    {
        lock (_lock)
        {
            return _items.TryGetValue(id, out var entity) ? entity : null;
        }
    }

    public IReadOnlyList<T> GetAll()
    {
        lock (_lock)
        {
            return _items.Values.ToList();
        }
    }

    public void Update(T entity)
    {
        lock (_lock)
        {
            _items[entity.Id] = entity;
        }
    }

    public void Remove(int id)
    {
        lock (_lock)
        {
            _items.Remove(id);
        }
    }

    protected IReadOnlyList<T> Where(Func<T, bool> predicate)
    {
        lock (_lock)
        {
            return _items.Values.Where(predicate).ToList();
        }
    }
}

public sealed class InMemoryUserRepository : InMemoryRepository<User>, IUserRepository
{
    public User? GetByUsername(string username)
        => Where(u => string.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase)).FirstOrDefault();
}

public sealed class InMemoryJobRepository : InMemoryRepository<RenderJob>, IJobRepository
{
    public IReadOnlyList<RenderJob> GetByOwner(int ownerId) => Where(j => j.OwnerId == ownerId);
}

public sealed class InMemorySubTaskRepository : InMemoryRepository<SubTask>, ISubTaskRepository
{
    public IReadOnlyList<SubTask> GetByJob(int jobId) => Where(s => s.JobId == jobId);
    public IReadOnlyList<SubTask> GetByStatus(SubTaskStatus status) => Where(s => s.Status == status);
}

public sealed class InMemoryNodeRepository : InMemoryRepository<Node>, INodeRepository
{
}
