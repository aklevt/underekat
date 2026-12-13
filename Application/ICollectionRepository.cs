using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Application;

/// <summary>
/// Читает и изменяет сохраненные подборки пользователя
/// </summary>
public interface ICollectionRepository
{
    /// <summary>
    /// Сохраняет доступную подборку и сообщает, что подборка доступна и содержит опубликованные места
    /// </summary>
    Task<(bool IsAvailable, bool SavedNonempty)> TrySaveAsync(
        Guid userId, Guid collectionId, CancellationToken cancellationToken);

    Task RemoveSavedAsync(Guid userId, Guid collectionId, CancellationToken cancellationToken);

    /// <summary>
    /// Возвращает сохраненные подборки пользователя с кратким описанием доступных оригиналов
    /// </summary>
    Task<IReadOnlyList<SavedCollectionEntry>> GetSavedAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>
    /// Блокирует запись подборки до конца транзакции
    /// </summary>
    Task LockOwnAsync(Guid collectionId, Guid ownerId, CancellationToken cancellationToken);

    /// <summary>
    /// Возвращает неудаленную подборку владельца
    /// </summary>
    Task<Collection?> FindOwnAsync(Guid collectionId, Guid ownerId, CancellationToken cancellationToken);

    /// <summary>
    /// Возвращает подборки UnderEkat с доступом по ссылке
    /// </summary>
    Task<IReadOnlyList<Collection>> GetOfficialAsync(
        IReadOnlyCollection<Guid>? collectionIds, CancellationToken cancellationToken);
}
