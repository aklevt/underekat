namespace UnderEkat.Api.Contracts;

/// <summary>
/// Токен для заголовка X-CSRF-TOKEN
/// </summary>
public class CsrfTokenResponse
{
    public string Token { get; init; } = "";
}
