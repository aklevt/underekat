using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Application;

/// <summary>
/// Оценки актуальности мест пользователями
/// </summary>
public interface IPlaceCheckRepository
{
    Task<PlaceCheck[]> GetMineAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// Проверяет, что место доступно пользователю как автору или как опубликованное
    /// </summary>
    Task<bool> IsAvailableAsync(Guid placeId, Guid userId, CancellationToken cancellationToken);

    Task<PlaceCheck?> FindAsync(Guid placeId, Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// Сохраняет новую оценку места
    /// </summary>
    Task AddAsync(PlaceCheck check, CancellationToken cancellationToken);

    Task UpdateAsync(PlaceCheck check, CancellationToken cancellationToken);

    Task RemoveAsync(Guid placeId, Guid userId, CancellationToken cancellationToken);
}
