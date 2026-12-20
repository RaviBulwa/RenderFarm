using Microsoft.EntityFrameworkCore;
using RenderFarm.Domain;

namespace RenderFarm.Data.Sqlite;

public class EfRepository<T> : IRepository<T> where T : class, IEntity
{
    protected IDbContextFactory<RenderFarmDbContext> Factory { get; }

    public EfRepository(IDbContextFactory<RenderFarmDbContext> factory)
    {
        Factory = factory;
    }

    public T Add(T entity)
    {
        using var db = Factory.CreateDbContext();
        db.Set<T>().Add(entity);
        try
        {
            db.SaveChanges();
        }
        catch (DbUpdateException ex)
        {
            throw new InvalidOperationException("The operation violates database constraints (e.g. a duplicate).", ex);
        }
        return entity;
    }

    public T? GetById(int id)
    {
        using var db = Factory.CreateDbContext();
        return db.Set<T>().Find(id);
    }

    public IReadOnlyList<T> GetAll()
    {
        using var db = Factory.CreateDbContext();
        return db.Set<T>().AsNoTracking().ToList().OrderBy(e => e.Id).ToList();
    }

    public void Update(T entity)
    {
        using var db = Factory.CreateDbContext();
        db.Set<T>().Update(entity);
        try
        {
            db.SaveChanges();
        }
        catch (DbUpdateConcurrencyException) {}
        catch (DbUpdateException ex)
        {
            throw new InvalidOperationException("The operation violates database constraints.", ex);
        }
    }

    public void Remove(int id)
    {
        using var db = Factory.CreateDbContext();
        var entity = db.Set<T>().Find(id);
        if (entity == null)
        {
            return;
        }
        db.Remove(entity);
        try
        {
            db.SaveChanges();
        }
        catch (DbUpdateConcurrencyException) {}
        catch (DbUpdateException ex)
        {
            throw new InvalidOperationException("The record cannot be deleted because other data depends on it.", ex);
        }
    }
}

public sealed class EfUserRepository : EfRepository<User>, IUserRepository
{
    public EfUserRepository(IDbContextFactory<RenderFarmDbContext> factory) : base(factory) {}

    public User? GetByUsername(string username)
    {
        using var db = Factory.CreateDbContext();
        return db.Users.AsNoTracking().FirstOrDefault(u => u.Username == username);
    }
}

public sealed class EfJobRepository : EfRepository<RenderJob>, IJobRepository
{
    public EfJobRepository(IDbContextFactory<RenderFarmDbContext> factory) : base(factory) {}

    public IReadOnlyList<RenderJob> GetByOwner(int ownerId)
    {
        using var db = Factory.CreateDbContext();
        return db.Jobs.AsNoTracking().Where(j => j.OwnerId == ownerId).OrderBy(j => j.Id).ToList();
    }
}

public sealed class EfSubTaskRepository : EfRepository<SubTask>, ISubTaskRepository
{
    public EfSubTaskRepository(IDbContextFactory<RenderFarmDbContext> factory) : base(factory) {}

    public IReadOnlyList<SubTask> GetByJob(int jobId)
    {
        using var db = Factory.CreateDbContext();
        return db.SubTasks.AsNoTracking().Where(s => s.JobId == jobId).OrderBy(s => s.Id).ToList();
    }

    public IReadOnlyList<SubTask> GetByStatus(SubTaskStatus status)
    {
        using var db = Factory.CreateDbContext();
        return db.SubTasks.AsNoTracking().Where(s => s.Status == status).OrderBy(s => s.Id).ToList();
    }
}

public sealed class EfNodeRepository : EfRepository<Node>, INodeRepository
{
    public EfNodeRepository(IDbContextFactory<RenderFarmDbContext> factory) : base(factory) {}
}
