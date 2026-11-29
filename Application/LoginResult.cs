namespace UnderEkat.Api.Application;

/// <summary>
/// Токен сессии и срок его действия для установки cookie
/// </summary>
public class LoginResult
{
    public string Token { get; }
    public DateTime ExpiresAt { get; }

    public LoginResult(string token, DateTime expiresAt)
    {
        Token = token;
        ExpiresAt = expiresAt;
    }
}
