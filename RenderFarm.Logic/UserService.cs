using RenderFarm.Domain;

namespace RenderFarm.Logic;

public sealed record UserInfo(int Id, string Username, UserRole Role, int JobCount);

//Zarzadzanie kontami (CRUD poza tworzeniem, ktore jest w AuthService).
public sealed class UserService
{
    private readonly IUserRepository _users;
    private readonly IJobRepository _jobs;

    public UserService(IUserRepository users, IJobRepository jobs)
    {
        _users = users;
        _jobs = jobs;
    }

    public IReadOnlyList<UserInfo> List(User actor)
    {
        RequireAdmin(actor);
        return _users.GetAll()
            .OrderBy(u => u.Id)
            .Select(u => new UserInfo(u.Id, u.Username, u.Role, _jobs.GetByOwner(u.Id).Count))
            .ToList();
    }

    public UserInfo Update(User actor, int userId, string? newPassword, UserRole? newRole)
    {
        RequireAdmin(actor);
        var user = Require(userId);

        if (newPassword == null && newRole == null)
            throw new ArgumentException("Brak zmian do zapisania.");
        if (newPassword != null)
            InputRules.ValidatePassword(newPassword);
        if (newRole is UserRole r && !Enum.IsDefined(r))
            throw new ArgumentException("Nieprawidłowa rola użytkownika.");

        if (newRole is UserRole role && role != user.Role)
        {
            if (user.Role == UserRole.Admin && CountAdmins() <= 1)
                throw new InvalidOperationException("Nie można odebrać uprawnień ostatniemu administratorowi.");
            user.Role = role;
        }
        if (newPassword != null)
        {
            user.PasswordHash = PasswordHasher.Hash(newPassword);
        }

        _users.Update(user);
        return new UserInfo(user.Id, user.Username, user.Role, _jobs.GetByOwner(user.Id).Count);
    }

    public void Delete(User actor, int userId)
    {
        RequireAdmin(actor);
        var user = Require(userId);

        if (user.Id == actor.Id)
            throw new InvalidOperationException("Nie możesz usunąć własnego konta.");
        if (user.Role == UserRole.Admin && CountAdmins() <= 1)
            throw new InvalidOperationException("Nie można usunąć ostatniego administratora.");

        var jobCount = _jobs.GetByOwner(userId).Count;
        if (jobCount > 0)
            throw new InvalidOperationException(
                $"Użytkownik ma przypisane zadania (liczba: {jobCount}). Usuń je najpierw (muszą być zakończone).");

        _users.Remove(userId);
    }

    public void ChangeOwnPassword(User actor, string currentPassword, string newPassword)
    {
        var user = Require(actor.Id);
        if (!PasswordHasher.Verify(currentPassword ?? "", user.PasswordHash))
            throw new ArgumentException("Aktualne hasło jest nieprawidłowe.");
        InputRules.ValidatePassword(newPassword);

        user.PasswordHash = PasswordHasher.Hash(newPassword);
        _users.Update(user);
    }

    private User Require(int id)
        => _users.GetById(id) ?? throw new KeyNotFoundException("Nie znaleziono użytkownika.");

    private int CountAdmins() => _users.GetAll().Count(u => u.Role == UserRole.Admin);

    private static void RequireAdmin(User actor)
    {
        if (actor.Role != UserRole.Admin)
            throw new UnauthorizedAccessException("Ta operacja wymaga uprawnień administratora.");
    }
}
