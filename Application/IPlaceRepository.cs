using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Application;

/// <summary>
/// Читает и изменяет места автора
/// </summary>
public interface IPlaceRepository
{
    /// <summary>
    /// Возвращает неудаленные места автора
    /// </summary>
    Task<IReadOnlyList<Place>> GetOwnAsync(Guid authorId, CancellationToken cancellationToken);

    /// <summary>
    /// Возвращает место автора с учетом мягкого удаления
    /// </summary>
    Task<Place?> FindByAuthorAsync(Guid placeId, Guid authorId, CancellationToken cancellationToken);

    /// <summary>
    /// Возвращает место с учетом мягкого удаления
    /// </summary>
    Task<Place?> FindAsync(Guid placeId, CancellationToken cancellationToken);

    /// <summary>
    /// Добавляет место и его первую проверку к текущим изменениям
    /// </summary>
    void Add(Place place, PlaceCheck check);

    Task<bool> AnyPublishedAsync(IReadOnlyCollection<Guid> placeIds, CancellationToken cancellationToken);

    /// <summary>
    /// Проверяет, что все места не удалены и доступны пользователю как автору или как опубликованные
    /// </summary>
    Task<bool> AllAvailableToAsync(
        Guid userId, IReadOnlyCollection<Guid> placeIds, CancellationToken cancellationToken);

    /// <summary>
    /// Возвращает места по id с отслеживанием изменений
    /// </summary>
    Task<IReadOnlyList<Place>> GetTrackedAsync(
        IReadOnlyCollection<Guid> placeIds, CancellationToken cancellationToken);
}
