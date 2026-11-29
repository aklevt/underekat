using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Application;

/// <summary>
/// Доступ к пользователям в хранилище
/// </summary>
public interface IUserRepository
{
    Task<bool> ExistsAsync(string normalizedLogin);
    Task<User?> FindByLoginAsync(string normalizedLogin);
    Task<User?> FindByIdAsync(Guid id);
    Task AddAsync(User user);
}
