using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Infrastructure;

/// <summary>
/// Загружает места и подборки из JSON от имени служебного пользователя
/// </summary>
public class PlaceImporter
{
    private static readonly Guid authorId = SystemUsers.UnderEkatId;
    private readonly UnderEkatDbContext db;

    public PlaceImporter(UnderEkatDbContext db)
    {
        this.db = db;
    }

    public record ImportResult(int AddedPlaces, int SkippedPlaces, int AddedCollections, IReadOnlyList<string> UpdatedPlaces);

    /// <summary>
    /// Добавляет новые места и подборки из JSON
    /// С --upsert также обновляет места UnderEkat с тем же id и их связи с подборками UnderEkat
    /// </summary>
    public async Task<ImportResult> ImportAsync(string path, bool dryRun, bool upsert)
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false));

        await using var file = File.OpenRead(path);
        var data = await JsonSerializer.DeserializeAsync<PlaceImportData>(file, options);

        if (data?.Collections is null || data.Places is null)
            throw new InvalidOperationException("Не указаны места или подборки для импорта");

        if (data.Collections.Any(c => c is null) || data.Places.Any(p => p is null || p.CollectionIds is null))
            throw new InvalidOperationException("Не заполнены данные импорта");

        if (data.Collections.Select(c => c.Id).Distinct().Count() != data.Collections.Length
            || data.Places.Select(p => p.Id).Distinct().Count() != data.Places.Length)
            throw new InvalidOperationException("В файле есть повторы id у мест или подборок");

        IQueryable<Collection> collectionQuery = db.Collections;
        IQueryable<Place> placeQuery = db.Places;
        if (dryRun)
        {
            collectionQuery = collectionQuery.AsNoTracking();
            placeQuery = placeQuery.AsNoTracking();
        }

        var collections = await collectionQuery.ToDictionaryAsync(c => c.Id);
        var placeIds = data.Places.Select(p => p.Id).ToArray();
        var existingPlaces = await placeQuery.Where(p => placeIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id);

        var addedCollections = 0;
        foreach (var item in data.Collections)
        {
            if (collections.TryGetValue(item.Id, out var existingCollection))
            {
                EnsureImportableCollection(existingCollection);
                continue;
            }

            var collection = new Collection(item.Id, authorId, item.Name);
            collection.ChangeVisibility(authorId, item.IsPublic);
            collections.Add(collection.Id, collection);
            if (!dryRun)
                db.Collections.Add(collection);

            addedCollections++;
        }

        var addedPlaces = 0;
        var updatedPlaces = new List<string>();
        var teamCollections = collections.Values.Where(c => c.OwnerId == authorId && !c.IsDeleted).ToArray();
        foreach (var item in data.Places)
        {
            existingPlaces.TryGetValue(item.Id, out var existingPlace);
            if (existingPlace is not null)
            {
                if (existingPlace.AuthorId != authorId)
                    throw new InvalidOperationException($"Место {item.Id} принадлежит другому автору");

                if (existingPlace.IsDeleted)
                    throw new InvalidOperationException($"Место {item.Id} уже удалено");

                if (!upsert)
                    continue;
            }

            var place = new Place(item.Id, authorId, item.Name, item.Description, item.Location,
                item.Access, item.Guard, item.Address);
            if (item.Tags is not null)
                place.ChangeTags(authorId, item.Tags);

            var collectionIds = item.CollectionIds.ToHashSet();
            var linksChanged = false;
            foreach (var collectionId in collectionIds)
            {
                if (!collections.TryGetValue(collectionId, out var collection))
                    throw new InvalidOperationException($"Для места {item.Id} не найдена подборка {collectionId}");

                EnsureImportableCollection(collection);
                var importedPlace = existingPlace ?? place;
                if (collection.IsPublic && !importedPlace.IsPublished)
                {
                    importedPlace.Publish(authorId);
                    linksChanged = true;
                }

                if (!collection.PlaceIds.Contains(place.Id))
                {
                    collection.AddPlace(authorId, place.Id);
                    linksChanged = true;
                }
            }

            if (existingPlace is null)
            {
                if (!dryRun)
                    db.Places.Add(place);

                addedPlaces++;
                continue;
            }

            foreach (var collection in teamCollections)
            {
                if (!collectionIds.Contains(collection.Id) && collection.PlaceIds.Contains(place.Id))
                {
                    collection.RemovePlace(authorId, place.Id);
                    linksChanged = true;
                }
            }

            var detailsChanged = UpdatePlace(existingPlace, place, updateTags: item.Tags is not null);
            if (detailsChanged || linksChanged)
                updatedPlaces.Add($"{place.Name} ({place.Id})");
        }

        if (!dryRun)
            await db.SaveChangesAsync();

        return new ImportResult(addedPlaces, data.Places.Length - addedPlaces - updatedPlaces.Count,
            addedCollections, updatedPlaces);
    }

    /// <summary>
    /// Переносит проверенные поля импорта в существующую метку и сообщает об изменениях
    /// </summary>
    private static bool UpdatePlace(Place existing, Place imported, bool updateTags)
    {
        var detailsChanged = existing.Name != imported.Name || existing.Description != imported.Description
            || existing.Address != imported.Address || existing.Location != imported.Location;

        if (detailsChanged)
            existing.Update(authorId, imported.Name, imported.Description, imported.Location, imported.Address);

        var accessChanged = existing.Access != imported.Access || existing.Guard != imported.Guard;
        if (accessChanged)
            existing.ChangeAccess(authorId, imported.Access, imported.Guard);

        var tagsChanged = updateTags && !existing.Tags.SequenceEqual(imported.Tags);
        if (tagsChanged)
            existing.ChangeTags(authorId, imported.Tags);

        return detailsChanged || accessChanged || tagsChanged;
    }

    /// <summary>
    /// Проверяет, что подборка доступна для импорта от имени UnderEkat
    /// </summary>
    private static void EnsureImportableCollection(Collection collection)
    {
        if (collection.OwnerId != authorId)
            throw new InvalidOperationException($"Подборка {collection.Id} принадлежит другому владельцу");

        if (collection.IsDeleted)
            throw new InvalidOperationException($"Подборка {collection.Id} уже удалена");
    }
}
