using System.Security.Claims;

namespace UnderEkat.Api.Controllers;

/// <summary>
/// Возвращает id пользователя из данных токена (claims) текущего запроса
/// </summary>
public static class ClaimsPrincipalExtensions
{
    public static Guid? FindUserId(this ClaimsPrincipal user)
        => Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public static Guid GetUserId(this ClaimsPrincipal user)
        => user.FindUserId() ?? throw new InvalidOperationException("Не указан id пользователя");
}
