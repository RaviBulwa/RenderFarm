using System.Text.RegularExpressions;

namespace RenderFarm.Logic;

//Wspolne reguly walidacji danych wejsciowych. Naruszenie reguly = ArgumentException z komunikatem
//czytelnym dla uzytkownika (warstwa Web zamienia to na HTTP 400, konsola po prostu wypisuje).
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
            throw new ArgumentException($"Nazwa użytkownika musi mieć od {MinUsernameLength} do {MaxUsernameLength} znaków.");
        if (!UsernamePattern.IsMatch(name))
            throw new ArgumentException("Nazwa użytkownika może zawierać tylko litery, cyfry oraz znaki _ . -");
        return name;
    }

    public static void ValidatePassword(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < MinPasswordLength)
            throw new ArgumentException($"Hasło musi mieć co najmniej {MinPasswordLength} znaki.");
        if (password.Length > MaxPasswordLength)
            throw new ArgumentException($"Hasło może mieć co najwyżej {MaxPasswordLength} znaków.");
    }
}
