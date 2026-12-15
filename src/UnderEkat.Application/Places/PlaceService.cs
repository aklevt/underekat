using UnderEkat.Api.Application.Exceptions;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Domain.Entities;
using UnderEkat.Api.Domain.ValueObjects;

namespace UnderEkat.Api.Application;

/// <summary>
/// Читает и изменяет места автора и официальные места UnderEkat
/// </summary>
public class PlaceService(
    IPlaceRepository places,
    ICollectionRepository collections,
    IPlaceReadSource readSource,
    IUnitOfWork unitOfWork,
    IProductEventRecorder events)
{
    /// <summary>
    /// Возвращает все неудаленные места автора
    /// </summary>
    public async Task<PlaceResponse[]> GetPersonalAsync(Guid authorId, CancellationToken cancellationToken)
    {
        var ownPlaces = await places.GetOwnAsync(authorId, cancellationToken);
        var freshness = await readSource.GetFreshnessAsync(ownPlaces.Select(place => place.Id).ToArray());

        return ownPlaces
            .Select(place => PublicReadService.ToResponse(place, freshness.GetValueOrDefault(place.Id)))
            .ToArray();
    }

    /// <summary>
    /// Возвращает неудаленное место автора или null
    /// </summary>
    public async Task<PlaceResponse?> GetPersonalAsync(
        Guid placeId, Guid authorId, CancellationToken cancellationToken)
    {
        var place = await places.FindByAuthorAsync(placeId, authorId, cancellationToken);
        if (place is null || place.IsDeleted)
            return null;

        var freshness = await readSource.GetFreshnessAsync([placeId]);
        return PublicReadService.ToResponse(place, freshness.GetValueOrDefault(placeId));
    }

    /// <summary>
    /// Создает место автора в его подборке и публикует его, если подборка открыта по ссылке
    /// null, если подборка не найдена
    /// </summary>
    public async Task<PlaceResponse?> CreatePersonalAsync(
        Guid authorId, CreatePersonalPlaceRequest request, VisitInfo? visit, CancellationToken cancellationToken)
    {
        var collectionId = request.CollectionId.GetValueOrDefault();
        await using var transaction = await unitOfWork.BeginAsync(cancellationToken);
        await collections.LockOwnAsync(collectionId, authorId, cancellationToken);
        var collection = await collections.FindOwnAsync(collectionId, authorId, cancellationToken);

        if (collection is null)
            return null;

        var place = CreatePlace(authorId, request);
        if (collection.IsPublic)
        {
            place.Publish(authorId);
            var existingIds = collection.PlaceIds.ToArray();
            if (visit is not null && !await places.AnyPublishedAsync(existingIds, cancellationToken))
                events.Record(visit, authorId, "collection_link_available", new { collectionId });
        }

        collection.AddPlace(authorId, place.Id);
        events.Record(visit, authorId, "place_added_to_collection", new { collectionId, placeId = place.Id });
        var check = new PlaceCheck(place.Id, authorId, true, DateTime.UtcNow);
        places.Add(place, check);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return PublicReadService.ToResponse(place, new PlaceFreshness(check.CheckedAt, true, 1));
    }

    /// <summary>
    /// Изменяет переданные поля своего неудаленного места
    /// Возвращает null, если место не найдено
    /// </summary>
    public async Task<PlaceResponse?> UpdatePersonalAsync(
        Guid placeId, Guid authorId, UpdatePlaceRequest request, CancellationToken cancellationToken)
    {
        var place = await places.FindByAuthorAsync(placeId, authorId, cancellationToken);
        if (place is null || place.IsDeleted)
            return null;

        return await UpdatePlaceAsync(place, authorId, request, cancellationToken);
    }

    /// <summary>
    /// Помечает место автора удаленным
    /// Возвращает false, если место не найдено
    /// </summary>
    public async Task<bool> DeletePersonalAsync(
        Guid placeId, Guid authorId, CancellationToken cancellationToken)
    {
        var place = await places.FindByAuthorAsync(placeId, authorId, cancellationToken);
        if (place is null)
            return false;

        place.Delete(authorId);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// Создает официальную метку и добавляет ее в подборки UnderEkat с доступом по ссылке
    /// </summary>
    public async Task<PlaceResponse> CreateOfficialAsync(
        Guid actorId, CreateOfficialPlaceRequest request, CancellationToken cancellationToken)
    {
        var authorId = SystemUsers.UnderEkatId;
        var collectionIds = request.CollectionIds.Distinct().ToArray();
        var officialCollections = await collections.GetOfficialAsync(collectionIds, cancellationToken);

        if (officialCollections.Count != collectionIds.Length)
            throw new ArgumentException("Некоторые подборки недоступны для публикации места");

        var place = CreatePlace(authorId, request);
        place.Publish(authorId);
        foreach (var collection in officialCollections)
            collection.AddPlace(authorId, place.Id);

        var check = new PlaceCheck(place.Id, actorId, true, DateTime.UtcNow);
        places.Add(place, check);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return PublicReadService.ToResponse(place, new PlaceFreshness(check.CheckedAt, true, 1));
    }

    /// <summary>
    /// Изменяет переданные поля официального места (не может быть чужим)
    /// Возвращает null, если место не найдено
    /// </summary>
    public async Task<PlaceResponse?> UpdateOfficialAsync(
        Guid placeId, UpdateOfficialPlaceRequest request, CancellationToken cancellationToken)
    {
        var place = await places.FindAsync(placeId, cancellationToken);
        if (place is null || place.IsDeleted)
            return null;

        var authorId = SystemUsers.UnderEkatId;
        if (place.AuthorId != authorId)
            throw new ForbiddenException("Изменять официальное место может только UnderEkat");

        return await UpdatePlaceAsync(place, authorId, request, cancellationToken);
    }

    /// <summary>
    /// Проверяет и сохраняет переданные поля места
    /// </summary>
    private async Task<PlaceResponse> UpdatePlaceAsync(
        Place place, Guid authorId, UpdatePlaceRequest request, CancellationToken cancellationToken)
    {
        if (request.Latitude.HasValue != request.Longitude.HasValue)
            throw new ArgumentException("Широту и долготу нужно передавать вместе");

        var location = place.Location;
        if (request.Latitude.HasValue && request.Longitude.HasValue)
            location = new Coordinates(request.Latitude.Value, request.Longitude.Value);
        place.Update(authorId, request.Name ?? place.Name, request.Description ?? place.Description,
            location, request.Address ?? place.Address);
        place.ChangeAccess(authorId, request.Access ?? place.Access, request.Guard ?? place.Guard);
        if (request.Tags is not null)
            place.ChangeTags(authorId, request.Tags);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        var freshness = await readSource.GetFreshnessAsync([place.Id]);
        return PublicReadService.ToResponse(place, freshness.GetValueOrDefault(place.Id));
    }

    /// <summary>
    /// Создает место из общих полей запроса от имени выбранного автора
    /// </summary>
    private static Place CreatePlace(Guid authorId, CreatePlaceRequest request)
    {
        var location = new Coordinates(request.Latitude!.Value, request.Longitude!.Value);
        var place = new Place(authorId, request.Name, request.Description, location,
            request.Access, request.Guard, request.Address);

        if (request.Tags is not null)
            place.ChangeTags(authorId, request.Tags);

        return place;
    }
}
