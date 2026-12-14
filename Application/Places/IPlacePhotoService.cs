using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Application;

/// <summary>
/// Читает и сохраняет фото мест, файлы хранятся вне БД
/// </summary>
public interface IPlacePhotoService
{
    const int MaxPhotoBytes = 10 * 1024 * 1024;

    Task<Place?> FindPlaceAsync(Guid placeId, CancellationToken cancellationToken);

    Task<bool> IsPlacePublishedAsync(Guid placeId, CancellationToken cancellationToken);

    Task<PlacePhoto[]> ListAsync(Guid placeId, CancellationToken cancellationToken);

    Task<PlacePhoto?> FindAsync(Guid placeId, Guid photoId, CancellationToken cancellationToken);

    /// <summary>
    /// Проверяет монтирование хранилища и открывает файл фото для чтения
    /// </summary>
    Stream OpenRead(PlacePhoto photo);

    /// <summary>
    /// Проверяет фото и дубликаты, при сохранении записывает файл на диск
    /// </summary>
    Task<(PlacePhoto Photo, bool Added)> SaveAsync(
        Place place, Stream source, Guid? uploadedById, bool dryRun, CancellationToken cancellationToken);

    Task DeleteAsync(PlacePhoto photo, CancellationToken cancellationToken);
}
