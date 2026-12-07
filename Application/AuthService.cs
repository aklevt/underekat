using Microsoft.AspNetCore.Identity;
using UnderEkat.Api.Application.Exceptions;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Application;

/// <summary>
/// Регистрация, вход, выход и определение текущего пользователя по сессии
/// </summary>
public class AuthService
{
    private const int MinPasswordLength = 8;
    private const int MaxPasswordLength = 128;

    private readonly IUserRepository users;
    private readonly IUserSessionRepository sessions;
    private readonly IPasswordHasher<string> passwordHasher;

    public AuthService(IUserRepository users, IUserSessionRepository sessions,
        IPasswordHasher<string> passwordHasher)
    {
        this.users = users;
        this.sessions = sessions;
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

        if (password.Length < MinPasswordLength || password.Length > MaxPasswordLength)
            throw new ArgumentException(
                $"Пароль должен содержать от {MinPasswordLength} до {MaxPasswordLength} символов", nameof(password));

        if (await users.ExistsAsync(login.ToLowerInvariant()))
            throw new LoginAlreadyTakenException();

        var passwordHash = passwordHasher.HashPassword(login, password);
        var user = new User(login, passwordHash);
        await users.AddAsync(user);

        return user;
    }

    /// <summary>
    /// Проверяет логин и пароль, сохраняет сессию и возвращает токен для cookie
    /// </summary>
    public async Task<LoginResult> LoginAsync(string login, string password)
    {
        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
            throw new InvalidCredentialsException();

        var user = await users.FindByLoginAsync(login.ToLowerInvariant());
        if (user == null)
            throw new InvalidCredentialsException();

        var verification = passwordHasher.VerifyHashedPassword(user.Login, user.PasswordHash, password);
        if (verification == PasswordVerificationResult.Failed)
            throw new InvalidCredentialsException();

        var token = SessionToken.Create();
        var session = new UserSession(user.Id, SessionToken.Hash(token), DateTime.UtcNow.AddDays(7));
        await sessions.AddAsync(session);

        return new LoginResult(token, session.ExpiresAt);
    }

    /// <summary>
    /// Возвращает пользователя действующей сессии или null
    /// </summary>
    public async Task<User?> GetCurrentUserAsync(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return null;

        var session = await sessions.FindByTokenHashAsync(SessionToken.Hash(token));
        if (session == null || !session.IsActive(DateTime.UtcNow))
            return null;

        return await users.FindByIdAsync(session.UserId);
    }

    /// <summary>
    /// Завершает сессию по токену, если она еще не завершена
    /// </summary>
    public async Task LogoutAsync(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return;

        var session = await sessions.FindByTokenHashAsync(SessionToken.Hash(token));
        if (session == null || session.TerminatedAt != null)
            return;

        session.Terminate();
        await sessions.SaveChangesAsync();
    }
}
