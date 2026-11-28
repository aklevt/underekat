using Microsoft.AspNetCore.Identity;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Application;

/// <summary>
/// Регистрирует пользователя без создания сессии
/// </summary>
public class RegistrationService
{
    private readonly IUserRepository users;
    private readonly IPasswordHasher<string> passwordHasher;

    public RegistrationService(IUserRepository users, IPasswordHasher<string> passwordHasher)
    {
        this.users = users;
        this.passwordHasher = passwordHasher;
    }

    /// <summary>
    /// Проверяет данные, хеширует пароль и сохраняет нового пользователя
    /// </summary>
    public async Task<User> RegisterAsync(string login, string password)
    {
        User.ValidateLogin(login);

        if (string.IsNullOrWhiteSpace(password))
            throw new ArgumentException("Пароль не может быть пустым", nameof(password));

        if (password.Length < 12 || password.Length > 128)
            throw new ArgumentException("Пароль должен содержать от 12 до 128 символов", nameof(password));

        if (await users.ExistsAsync(login.ToLowerInvariant()))
            throw new LoginAlreadyTakenException();

        var passwordHash = passwordHasher.HashPassword(login, password);
        var user = new User(login, passwordHash);
        await users.AddAsync(user);

        return user;
    }
}
