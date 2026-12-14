using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Application;

/// <summary>
/// Избранные метки пользователя
/// </summary>
public interface IFavoritePlaceRepository
{
    /// <summary>
    /// Возвращает избранные метки доступные пользователю
    /// </summary>
    Task<IReadOnlyList<Place>> GetFavoritesAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// Добавляет метку в избранное
    /// </summary>
    Task<(bool IsAvailable, bool Added)> TrySaveAsync(
        Guid userId, Guid placeId, CancellationToken cancellationToken);

    Task RemoveAsync(Guid userId, Guid placeId, CancellationToken cancellationToken);
}
