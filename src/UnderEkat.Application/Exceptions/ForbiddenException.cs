namespace UnderEkat.Api.Application.Exceptions;

/// <summary>
/// Действие запрещено для текущего пользователя
/// </summary>
public class ForbiddenException : Exception
{
    public ForbiddenException(string message) : base(message)
    {
    }
}
