using UnderEkat.Api.Contracts;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Application;

/// <summary>
/// Читает и изменяет свои и официальные подборки, публикует метки владельца при открытии доступа по ссылке
/// </summary>
public class CollectionService(
    PublicReadService readService,
    ICollectionRepository collections,
    IPlaceRepository places,
    IUnitOfWork unitOfWork,
    IProductEventRecorder events)
{
    public Task<CollectionSummaryResponse[]> GetHomeAsync() => readService.GetHomeCollectionsAsync();

    /// <summary>
    /// Возвращает подборки UnderEkat с доступом по ссылке
    /// </summary>
    public async Task<CollectionSummaryResponse[]> GetOfficialAsync(CancellationToken cancellationToken)
    {
        var official = await collections.GetOfficialAsync(null, cancellationToken);
        return official.Select(PublicReadService.ToCollectionSummary).ToArray();
    }

    /// <summary>
    /// Возвращает неудаленные подборки владельца
    /// </summary>
    public async Task<CollectionSummaryResponse[]> GetPersonalAsync(
        Guid ownerId, CancellationToken cancellationToken)
    {
        var personal = await collections.GetPersonalAsync(ownerId, cancellationToken);
        return personal.Select(PublicReadService.ToCollectionSummary).ToArray();
    }

    /// <summary>
    /// Возвращает свою подборку с местами или null, если подборка не найдена
    /// </summary>
    public async Task<CollectionResponse?> GetPersonalAsync(
        Guid collectionId, Guid ownerId, CancellationToken cancellationToken)
    {
        var collection = await collections.FindOwnAsync(collectionId, ownerId, cancellationToken);
        return collection is null ? null : await readService.ToCollectionResponseAsync(collection, ownerId);
    }

    /// <summary>
    /// Создает подборку, доступную только владельцу
    /// </summary>
    public async Task<CollectionResponse> CreatePersonalAsync(
        Guid ownerId, CreateCollectionRequest request, CancellationToken cancellationToken)
    {
        var collection = new PlaceCollection(ownerId, request.Name);
        collections.Add(collection);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new CollectionResponse { Id = collection.Id, Name = collection.Name };
    }

    /// <summary>
    /// Сохраняет название, оформление, состав и доступ к своей подборке
    /// </summary>
    public async Task<CollectionSummaryResponse?> UpdatePersonalAsync(
        Guid collectionId, Guid ownerId, UpdateCollectionRequest request, VisitInfo? visit,
        CancellationToken cancellationToken)
    {
        var collection = await SavePersonalAsync(
            collectionId, ownerId, request, request.IsPublic, visit, cancellationToken);
        return collection is null ? null : PublicReadService.ToCollectionSummary(collection);
    }

    /// <summary>
    /// Изменяет доступ к своей подборке по ссылке
    /// </summary>
    public async Task<bool> ChangeVisibilityAsync(
        Guid collectionId, Guid ownerId, bool isPublic, VisitInfo? visit, CancellationToken cancellationToken)
    {
        return await SavePersonalAsync(collectionId, ownerId, null, isPublic, visit, cancellationToken) is not null;
    }

    /// <summary>
    /// Помечает свою подборку удаленной, сохраняя места
    /// </summary>
    public async Task<bool> DeletePersonalAsync(
        Guid collectionId, Guid ownerId, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        await collections.LockOwnAsync(collectionId, ownerId, cancellationToken);
        var collection = await collections.FindOwnIncludingDeletedAsync(collectionId, ownerId, cancellationToken);

        if (collection is null)
            return false;

        collection.Delete(ownerId);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// Возвращает доступную по ссылке подборку с местами или null
    /// </summary>
    public Task<CollectionResponse?> GetPublicAsync(Guid collectionId) => readService.GetCollectionAsync(collectionId);

    /// <summary>
    /// Сохраняет состав и доступ к подборке и публикует метки владельца, если подборка доступна по ссылке
    /// </summary>
    private async Task<PlaceCollection?> SavePersonalAsync(
        Guid collectionId, Guid ownerId, UpdateCollectionRequest? request, bool? isPublic, VisitInfo? visit,
        CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        await collections.LockOwnAsync(collectionId, ownerId, cancellationToken);
        var collection = await collections.FindOwnAsync(collectionId, ownerId, cancellationToken);

        if (collection is null)
            return null;

        var placeIds = request?.PlaceIds?.Distinct().ToArray();
        var addedIds = placeIds?.Except(collection.PlaceIds).ToArray() ?? [];
        if (addedIds.Length > 0 && !await places.AllAvailableToAsync(ownerId, addedIds, cancellationToken))
            throw new ArgumentException("Некоторые метки недоступны для добавления");

        var wasPublic = collection.IsPublic;
        var trackLink = (isPublic ?? wasPublic) && (!wasPublic || addedIds.Length > 0) && visit is not null;
        var previousIds = collection.PlaceIds.ToArray();
        var linkHadPlaces = trackLink && wasPublic
            && await places.AnyPublishedAsync(previousIds, cancellationToken);

        if (request is not null)
        {
            collection.Rename(ownerId, request.Name);
            collection.ChangeAppearance(ownerId, request.Description, request.Icon, request.Tint);
        }

        if (placeIds is not null)
        {
            foreach (var removedId in collection.PlaceIds.Except(placeIds))
                collection.RemovePlace(ownerId, removedId);
            foreach (var addedId in addedIds)
            {
                collection.AddPlace(ownerId, addedId);
                events.Record(visit, ownerId, "place_added_to_collection", new { collectionId, placeId = addedId });
            }
        }

        if (isPublic.HasValue)
            collection.ChangeVisibility(ownerId, isPublic.Value);

        if (collection.IsPublic && (placeIds is not null || isPublic == true))
        {
            var finalIds = collection.PlaceIds.ToArray();
            var ownerPlaces = await places.GetTrackedAsync(finalIds, cancellationToken);
            collection.PublishOwnerPlaces(ownerPlaces);

            if (trackLink && !linkHadPlaces
                && await places.AnyPublishedAsync(finalIds, cancellationToken))
            {
                events.Record(visit, ownerId, "collection_link_available", new { collectionId });
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return collection;
    }
}
