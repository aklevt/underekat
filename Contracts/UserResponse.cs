using UnderEkat.Api.Domain.Enums;

namespace UnderEkat.Api.Contracts;

/// <summary>
/// Данные пользователя для ответа API
/// </summary>
public class UserResponse
{
    public Guid Id { get; init; }
    public string Login { get; init; } = "";
}

public class CurrentUserResponse : UserResponse
{
    public UserRole Role { get; init; }
}
