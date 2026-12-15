namespace UnderEkat.Api.Domain.Entities;

/// <summary>
/// Сессия пользователя, управляющая сроком действия токена
/// Может быть завершена досрочно
/// </summary>
public class UserSession
{
    public Guid Id { get; }
    public Guid UserId { get; }

    public string TokenHash { get; }

    public DateTime CreatedAt { get; }
    public DateTime ExpiresAt { get; }
    public DateTime? TerminatedAt { get; private set; }

    public UserSession(Guid userId, string tokenHash, DateTime expiresAt)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("Не указан пользователь сессии", nameof(userId));

        if (string.IsNullOrWhiteSpace(tokenHash))
            throw new ArgumentException("Не указан хеш токена сессии", nameof(tokenHash));

        if (expiresAt.Kind != DateTimeKind.Utc)
            throw new ArgumentException("Дата окончания сессии должна быть в UTC", nameof(expiresAt));

        var now = DateTime.UtcNow;
        if (expiresAt <= now)
            throw new ArgumentException("Дата окончания сессии должна быть позже даты создания", nameof(expiresAt));

        Id = Guid.NewGuid();
        UserId = userId;
        TokenHash = tokenHash;
        CreatedAt = now;
        ExpiresAt = expiresAt;
    }

    /// <summary>
    /// Проверяет, что сессия не завершена и не истекла на указанный момент времени
    /// </summary>
    public bool IsActive(DateTime now)
    {
        return TerminatedAt == null && now < ExpiresAt;
    }

    /// <summary>
    /// Завершает сессию досрочно, при повторном вызове сохраняет дату первого завершения
    /// </summary>
    public void Terminate()
    {
        if (TerminatedAt == null)
            TerminatedAt = DateTime.UtcNow;
    }

    private UserSession()
    {
        TokenHash = null!;
    }
}