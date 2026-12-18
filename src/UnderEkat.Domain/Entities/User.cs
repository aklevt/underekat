using UnderEkat.Api.Domain.Enums;

namespace UnderEkat.Api.Domain.Entities;

public class User
{
    public Guid Id { get; }
    public string Login { get; }

    /// <summary>
    /// Логин в нижнем регистре для поиска и проверки уникальности
    /// </summary>
    public string NormalizedLogin { get; }

    public string PasswordHash { get; }
    public UserRole Role { get; private set; }
    public DateTime CreatedAt { get; }

    /// <summary>
    /// Создает пользователя
    /// </summary>
    public User(string login, string passwordHash)
    {
        ValidateLogin(login);

        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException("Не указан хеш пароля", nameof(passwordHash));

        Id = Guid.NewGuid();
        Login = login;
        NormalizedLogin = login.ToLowerInvariant();
        PasswordHash = passwordHash;
        CreatedAt = DateTime.UtcNow;
    }

    public static void ValidateLogin(string login)
    {
        if (string.IsNullOrWhiteSpace(login))
            throw new ArgumentException("Логин не может быть пустым", nameof(login));

        if (login.Length < 3 || login.Length > 30)
            throw new ArgumentException("Логин должен содержать от 3 до 30 символов", nameof(login));

        foreach (var character in login)
        {
            if (character >= 'a' && character <= 'z'
                || character >= 'A' && character <= 'Z'
                || character >= '0' && character <= '9'
                || character == '_' || character == '-')
                continue;

            var symbol = char.IsWhiteSpace(character) ? "пробел" : $"символ {character}";
            throw new ArgumentException(
                $"Логин не может содержать {symbol}. Подходят латинские буквы, цифры, дефис и подчеркивание",
                nameof(login));
        }
    }

    private User()
    {
        Login = null!;
        NormalizedLogin = null!;
        PasswordHash = null!;
    }
}
