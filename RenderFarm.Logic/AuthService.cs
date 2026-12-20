using RenderFarm.Domain;

namespace RenderFarm.Logic;

public sealed class AuthService
{
    private readonly IUserRepository _users;

    public AuthService(IUserRepository users)
    {
        _users = users;
    }

    public User? Login(string username, string password)
    {
        var user = _users.GetByUsername(username ?? "");
        return user != null && PasswordHasher.Verify(password ?? "", user.PasswordHash) ? user : null;
    }

    public User CreateUser(User actor, string username, string password, UserRole role = UserRole.User)
    {
        if (actor.Role != UserRole.Admin)
            throw new UnauthorizedAccessException("Tylko administrator może tworzyć konta.");

        var name = InputRules.NormalizeUsername(username);
        InputRules.ValidatePassword(password);
        if (!Enum.IsDefined(role))
            throw new ArgumentException("Nieprawidłowa rola użytkownika.");
        if (_users.GetByUsername(name) != null)
            throw new InvalidOperationException("Użytkownik o takiej nazwie już istnieje.");

        return _users.Add(new User { Username = name, PasswordHash = PasswordHasher.Hash(password), Role = role });
    }

    //Zostawione dla zgodnosci z Prototypem #1 (Program.cs konsolowy uzywa tego do kont testowych).
    public static string Hash(string password) => PasswordHasher.Hash(password);
}
