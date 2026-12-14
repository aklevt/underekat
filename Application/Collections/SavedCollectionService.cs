using UnderEkat.Api.Contracts;

namespace UnderEkat.Api.Application;

/// <summary>
/// Сохраняет подборки пользователя и возвращает список сохраненных
/// </summary>
public class SavedCollectionService(
    ICollectionRepository collections,
    IUnitOfWork unitOfWork,
    IProductEventRecorder events)
{
    /// <summary>
    /// Возвращает сохраненные подборки с краткими данными доступных оригиналов
    /// </summary>
    public async Task<SavedCollectionResponse[]> GetSavedAsync(Guid userId, CancellationToken cancellationToken)
    {
        var saved = await collections.GetSavedAsync(userId, cancellationToken);
        return saved.Select(entry => new SavedCollectionResponse(entry.CollectionId,
            entry.Collection is null ? null : PublicReadService.ToCollectionSummary(entry.Collection))).ToArray();
    }

    /// <summary>
    /// Сохраняет доступную подборку, повторное сохранение не создает дубль
    /// Возвращает false, если подборка недоступна
    /// </summary>
    public async Task<bool> SaveAsync(
        Guid userId, Guid collectionId, VisitInfo? visit, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        var saved = await collections.TrySaveAsync(userId, collectionId, cancellationToken);
        if (!saved.IsAvailable)
            return false;

        if (saved.SavedNonempty)
        {
            events.Record(visit, userId, "collection_saved", new { collectionId });
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public Task RemoveAsync(Guid userId, Guid collectionId, CancellationToken cancellationToken)
        => collections.RemoveSavedAsync(userId, collectionId, cancellationToken);
}
