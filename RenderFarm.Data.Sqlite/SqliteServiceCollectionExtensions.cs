using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RenderFarm.Domain;

namespace RenderFarm.Data.Sqlite;

public static class SqliteServiceCollectionExtensions
{
    public static IServiceCollection AddSqlitePersistence(this IServiceCollection services, string connectionString)
    {
        services.AddDbContextFactory<RenderFarmDbContext>(o => o.UseSqlite(connectionString));
        services.AddSingleton<IUserRepository, EfUserRepository>();
        services.AddSingleton<IJobRepository, EfJobRepository>();
        services.AddSingleton<ISubTaskRepository, EfSubTaskRepository>();
        services.AddSingleton<INodeRepository, EfNodeRepository>();
        return services;
    }

    //Tworzy baze i tabele jesli ich nie ma. (Na etapie prototypu zamiast migracji EF - patrz README.)
    public static void InitializeSqliteDatabase(this IServiceProvider services)
    {
        var factory = services.GetRequiredService<IDbContextFactory<RenderFarmDbContext>>();
        using var db = factory.CreateDbContext();
        db.Database.EnsureCreated();
        //WAL: planista (zapisy co 100 ms) nie blokuje odczytow z zapytan HTTP.
        db.Database.ExecuteSqlRaw("PRAGMA journal_mode=WAL;");
    }
}
