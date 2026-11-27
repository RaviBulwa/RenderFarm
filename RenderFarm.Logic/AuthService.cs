using System.Security.Cryptography;
using System.Text;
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
        var user = _users.GetByUsername(username);
        return user != null && user.PasswordHash == Hash(password) ? user : null;
    }

    //Administrator tworzy kata dla uzytkownikow. - Co w przypadku jak nie ma zadnego konta administratora?
    public User CreateUser(User actor, string username, string password, UserRole role = UserRole.User)
    {
        if (actor.Role != UserRole.Admin)
            throw new UnauthorizedAccessException("Only an administrator can create accounts.");
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
            throw new ArgumentException("Username and password are required.");
        if (_users.GetByUsername(username) != null)
            throw new InvalidOperationException("User already exists.");

        return _users.Add(new User { Username = username, PasswordHash = Hash(password), Role = role });
    }

    //Prowadzacy na wykladzie z TAB bardzo prosil aby nigdy nie przechowywac hasel jako Plain Text.
    public static string Hash(string password)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(password)));
}
