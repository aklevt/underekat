using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Application;

/// <summary>
/// Доступ к сессиям пользователей в хранилище
/// </summary>
public interface IUserSessionRepository
{
    Task AddAsync(UserSession session);
    Task<UserSession?> FindByTokenHashAsync(string tokenHash);
    Task SaveChangesAsync();
}
