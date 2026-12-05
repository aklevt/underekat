using UnderEkat.Api.Contracts;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Application;

/// <summary>
/// Возвращает места и подборки, доступные гостю
/// </summary>
public class PublicReadService
{
    private readonly IPlaceReadSource source;

    public PublicReadService(IPlaceReadSource source)
    {
        this.source = source;
    }

    public async Task<PlaceResponse[]> GetPlacesAsync(string? search)
    {
        var query = search?.Trim() ?? "";
        var places = await GetHomePlacesAsync();

        return places
            .Where(place => place.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Select(ToResponse)
            .ToArray();
    }

    /// <summary>
    /// Возвращает подсказки тегов и число меток с главной для каждого тега
    /// </summary>
    public async Task<TagSuggestionResponse[]> GetTagsAsync(string? prefix, int limit)
    {
        var homePlaces = await GetHomePlacesAsync();
        var query = prefix?.Trim() ?? "";

        var matchingTags = homePlaces
            .SelectMany(place => place.Tags.Distinct(StringComparer.OrdinalIgnoreCase))
            .Where(tag => tag.StartsWith(query, StringComparison.OrdinalIgnoreCase));

        var suggestions = matchingTags
            .GroupBy(tag => tag, StringComparer.OrdinalIgnoreCase)
            .Select(group => new TagSuggestionResponse(group.Key, group.Count()));

        return suggestions
            .OrderByDescending(tag => tag.Count)
            .ThenBy(tag => tag.Name, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .ToArray();
    }

    public async Task<PlaceResponse?> GetPlaceAsync(Guid id)
    {
        var places = await source.GetPlacesAsync([id]);
        var place = places.FirstOrDefault();

        if (place == null || place.IsDeleted || !place.IsPublished)
            return null;

        return ToResponse(place);
    }

    public async Task<CollectionSummaryResponse[]> GetHomeCollectionsAsync()
    {
        var collections = await source.GetCollectionsAsync();
        return collections
            .Where(collection => collection.IsFeatured
                && collection.IsPublic && !collection.IsDeleted)
            .Select(ToCollectionSummary)
            .ToArray();
    }

    internal static CollectionSummaryResponse ToCollectionSummary(Collection collection)
    {
        return new CollectionSummaryResponse
        {
            Id = collection.Id,
            Name = collection.Name,
            Description = collection.Description,
            Icon = collection.Icon,
            Tint = collection.Tint,
            IsPublic = collection.IsPublic
        };
    }

    public async Task<CollectionResponse?> GetCollectionAsync(Guid id)
    {
        var collections = await source.GetCollectionsAsync();
        var collection = collections.FirstOrDefault(collection =>
            collection.Id == id && collection.IsPublic && !collection.IsDeleted);

        if (collection == null)
            return null;

        return await ToCollectionResponseAsync(collection);
    }

    /// <summary>
    /// Собирает карточку подборки после проверки доступа
    /// </summary>
    internal async Task<CollectionResponse> ToCollectionResponseAsync(Collection collection, Guid? readerId = null)
    {
        var places = (await source.GetPlacesAsync(collection.PlaceIds)).ToDictionary(place => place.Id);

        return new CollectionResponse
        {
            Id = collection.Id,
            Name = collection.Name,
            Description = collection.Description,
            Icon = collection.Icon,
            Tint = collection.Tint,
            IsPublic = collection.IsPublic,
            Places = collection.PlaceIds.Select(placeId =>
                ToCollectionPlace(placeId, places.GetValueOrDefault(placeId), readerId)).ToArray()
        };
    }

    /// <summary>
    /// Загружает опубликованные метки подборок на главной для каталога и подсказок тегов
    /// </summary>
    private async Task<Place[]> GetHomePlacesAsync()
    {
        var collections = await source.GetCollectionsAsync();
        var ids = collections.Where(c => c.IsFeatured && c.IsPublic && !c.IsDeleted)
            .SelectMany(c => c.PlaceIds).Distinct().ToArray();
        var places = await source.GetPlacesAsync(ids);
        return places.Where(p => p.IsPublished && !p.IsDeleted).ToArray();
    }

    /// <summary>
    /// Возвращает место подборки или заглушку без подробностей
    /// </summary>
    private static CollectionPlaceResponse ToCollectionPlace(
        Guid placeId, Place? place, Guid? readerId)
    {
        if (place == null || place.IsDeleted)
        {
            return new CollectionPlaceResponse
            {
                Id = placeId,
                IsDeleted = true
            };
        }

        if (place.AuthorId != readerId && !place.IsPublished)
        {
            return new CollectionPlaceResponse
            {
                Id = placeId,
                IsUnavailable = true
            };
        }

        return new CollectionPlaceResponse
        {
            Id = placeId,
            Place = ToResponse(place)
        };
    }

    internal static PlaceResponse ToResponse(Place place)
    {
        return new PlaceResponse
        {
            Id = place.Id,
            Name = place.Name,
            Description = place.Description,
            Address = place.Address,
            Latitude = place.Location.Latitude,
            Longitude = place.Location.Longitude,
            Access = place.Access,
            Guard = place.Guard,
            Tags = place.Tags.ToArray(),
            IsPublished = place.IsPublished,
            IsOfficial = place.AuthorId == SystemUsers.UnderEkatId,
            CreatedAt = place.CreatedAt
        };
    }
}
