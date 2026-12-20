using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using RenderFarm.Domain;

namespace RenderFarm.Data.Sqlite;

//Kontekst bazy danych (Code First). Encje z RenderFarm.Domain pozostaja czyste (bez atrybutow EF) -
//cala konfiguracja mapowania jest tutaj.
public sealed class RenderFarmDbContext : DbContext
{
    public RenderFarmDbContext(DbContextOptions<RenderFarmDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<RenderJob> Jobs => Set<RenderJob>();
    public DbSet<SubTask> SubTasks => Set<SubTask>();
    public DbSet<Node> Nodes => Set<Node>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(e =>
        {
            e.Property(u => u.Username).IsRequired().HasMaxLength(64).UseCollation("NOCASE");
            e.HasIndex(u => u.Username).IsUnique();
            e.Property(u => u.PasswordHash).IsRequired();
            e.Property(u => u.Role).HasConversion<string>().HasMaxLength(16);
        });

        modelBuilder.Entity<RenderJob>(e =>
        {
            e.ToTable("Jobs");
            e.Property(j => j.Status).HasConversion<string>().HasMaxLength(16);
            //SQLite nie zapamietuje DateTimeKind - wszystkie daty w systemie sa UTC, wiec przy odczycie to przywracamy.
            e.Property(j => j.CreatedAt).HasConversion(new UtcDateTimeConverter());
            e.Property(j => j.StartedAt).HasConversion(new NullableUtcDateTimeConverter());
            e.Property(j => j.FinishedAt).HasConversion(new NullableUtcDateTimeConverter());
            e.HasIndex(j => j.OwnerId);
            //Nie da sie usunac uzytkownika, ktory ma zadania (UserService i tak sprawdza to wczesniej).
            e.HasOne<User>().WithMany().HasForeignKey(j => j.OwnerId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SubTask>(e =>
        {
            e.Property(s => s.Status).HasConversion<string>().HasMaxLength(16);
            e.Property(s => s.AssignedAt).HasConversion(new NullableUtcDateTimeConverter());
            e.HasIndex(s => s.JobId);
            e.HasIndex(s => s.Status);
            e.HasOne<RenderJob>().WithMany().HasForeignKey(s => s.JobId).OnDelete(DeleteBehavior.Cascade);
            //AssignedNodeId celowo bez klucza obcego: wezly znikaja (Bye, sprzatanie), a historia podzadan zostaje.
        });

        modelBuilder.Entity<Node>(e =>
        {
            e.Property(n => n.State).HasConversion<string>().HasMaxLength(16);
            e.Property(n => n.LastSeen).HasConversion(new UtcDateTimeConverter());
            //NodeSpec to rekord z jednym polem - zapisujemy go jako zwykla kolumne Power.
            e.Property(n => n.Spec).HasColumnName("Power").HasConversion(s => s.Power, p => new NodeSpec(p));
        });
    }
}

internal sealed class UtcDateTimeConverter : ValueConverter<DateTime, DateTime>
{
    public UtcDateTimeConverter()
        : base(v => DateTime.SpecifyKind(v, DateTimeKind.Utc), v => DateTime.SpecifyKind(v, DateTimeKind.Utc))
    {
    }
}

internal sealed class NullableUtcDateTimeConverter : ValueConverter<DateTime?, DateTime?>
{
    public NullableUtcDateTimeConverter()
        : base(
            v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v,
            v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v)
    {
    }
}
