namespace RenderFarm.Domain;

public interface IRepository<T> where T : class, IEntity
{
    T Add(T entity);
    T? GetById(int id);
    IReadOnlyList<T> GetAll();
    void Update(T entity);
    void Remove(int id);
}

public interface IUserRepository : IRepository<User>
{
    User? GetByUsername(string username);
}

public interface IJobRepository : IRepository<RenderJob>
{
    IReadOnlyList<RenderJob> GetByOwner(int ownerId);
}

public interface ISubTaskRepository : IRepository<SubTask>
{
    IReadOnlyList<SubTask> GetByJob(int jobId);
    IReadOnlyList<SubTask> GetByStatus(SubTaskStatus status);
}

public interface INodeRepository : IRepository<Node>
{
}
