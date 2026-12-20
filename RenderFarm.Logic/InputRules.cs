using System.Text.RegularExpressions;

namespace RenderFarm.Logic;

public static class InputRules
{
    public const int MinUsernameLength = 3;
    public const int MaxUsernameLength = 32;
    public const int MinPasswordLength = 4;
    public const int MaxPasswordLength = 128;

    private static readonly Regex UsernamePattern = new("^[A-Za-z0-9_.-]+$", RegexOptions.Compiled);

    public static string NormalizeUsername(string? username)
    {
        var name = (username ?? "").Trim();
        if (name.Length is < MinUsernameLength or > MaxUsernameLength)
            throw new ArgumentException($"Username must be between {MinUsernameLength} and {MaxUsernameLength} characters long.");
        if (!UsernamePattern.IsMatch(name))
            throw new ArgumentException("Username may only contain letters, digits and the characters _ . -");
        return name;
    }

    public static void ValidatePassword(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < MinPasswordLength)
            throw new ArgumentException($"Password must be at least {MinPasswordLength} characters long.");
        if (password.Length > MaxPasswordLength)
            throw new ArgumentException($"Password must be at most {MaxPasswordLength} characters long.");
    }
}
