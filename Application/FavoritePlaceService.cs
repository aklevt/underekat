using UnderEkat.Api.Contracts;

namespace UnderEkat.Api.Application;

/// <summary>
/// Возвращает избранные метки и управляет ими
/// </summary>
public class FavoritePlaceService(
    IFavoritePlaceRepository favorites,
    IPlaceReadSource places,
    IUnitOfWork unitOfWork,
    IProductEventRecorder events)
{
    /// <summary>
    /// Возвращает карточки доступных мест из избранного пользователя
    /// </summary>
    public async Task<PlaceResponse[]> GetFavoritesAsync(Guid userId, CancellationToken cancellationToken)
    {
        var favoritePlaces = await favorites.GetFavoritesAsync(userId, cancellationToken);
        var freshness = await places.GetFreshnessAsync(favoritePlaces.Select(place => place.Id).ToArray());

        return favoritePlaces
            .Select(place => PublicReadService.ToResponse(place, freshness.GetValueOrDefault(place.Id)))
            .ToArray();
    }

    /// <summary>
    /// Добавляет доступную метку в избранное
    /// Возвращает false, если метка недоступна
    /// </summary>
    public async Task<bool> SaveAsync(
        Guid userId, Guid placeId, VisitInfo? visit, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        var saved = await favorites.TrySaveAsync(userId, placeId, cancellationToken);
        if (!saved.IsAvailable)
            return false;

        if (saved.Added)
        {
            events.Record(visit, userId, "favorite_added", new { placeId });
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public Task RemoveAsync(Guid userId, Guid placeId, CancellationToken cancellationToken)
        => favorites.RemoveAsync(userId, placeId, cancellationToken);
}
