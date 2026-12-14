using NUnit.Framework;
using UnderEkat.Api.Application;
using UnderEkat.Api.Domain.Entities;
using UnderEkat.Api.Domain.ValueObjects;

namespace UnderEkat.Api.Tests.Analytics;

public class PublicReadServiceTests
{
    [Test]
    public async Task test_GetPlaces_OfficialAuthor()
    {
        var editorId = Guid.NewGuid();
        var officialPlace = new Place(SystemUsers.UnderEkatId, "House", "", new Coordinates(56, 60));
        var userPlace = new Place(editorId, "Tower", "", new Coordinates(56, 60));
        var collection = new PlaceCollection(editorId, "Walk");
        officialPlace.Publish(SystemUsers.UnderEkatId);
        userPlace.Publish(editorId);
        collection.IsFeatured = true;
        collection.AddPlace(editorId, officialPlace.Id);
        collection.AddPlace(editorId, userPlace.Id);
        collection.ChangeVisibility(editorId, true);
        var source = new TestReadSource { Places = [officialPlace, userPlace], Collections = [collection] };
        var service = new PublicReadService(source);

        var places = await service.GetPlacesAsync(null);

        Assert.That(places.Where(place => place.IsOfficial).Select(place => place.Id), Is.EqualTo(new[] { officialPlace.Id }));
    }

    /// <summary>
    /// Проверяет, что подборки без доступа по ссылке и удаленные подборки скрыты
    /// Опубликованная метка доступна по id после отключения доступа по ссылке или удаления подборки
    /// </summary>
    [Test]
    public async Task test_GetPlace_CollectionVisibility()
    {
        var ownerId = Guid.NewGuid();
        var place = new Place(ownerId, "House", "", new Coordinates(56, 60), address: "Main street, 1");
        var first = new PlaceCollection(ownerId, "Architecture");
        var second = new PlaceCollection(ownerId, "Walk");
        first.AddPlace(ownerId, place.Id);
        second.AddPlace(ownerId, place.Id);
        var source = new TestReadSource { Places = [place], Collections = [first, second] };
        var service = new PublicReadService(source);

        Assert.That(await service.GetHomeCollectionsAsync(), Is.Empty);
        Assert.That(await service.GetCollectionAsync(first.Id), Is.Null);
        Assert.That(await service.GetPlaceAsync(place.Id), Is.Null);
        Assert.That(await service.GetPlacesAsync(null), Is.Empty);

        place.Publish(ownerId);
        first.IsFeatured = true;
        second.IsFeatured = true;
        first.ChangeVisibility(ownerId, true);
        second.ChangeVisibility(ownerId, true);

        Assert.That(await service.GetHomeCollectionsAsync(), Has.Length.EqualTo(2));
        Assert.That(await service.GetCollectionAsync(first.Id), Is.Not.Null);
        var response = await service.GetPlaceAsync(place.Id);
        Assert.That(response?.Address, Is.EqualTo("Main street, 1"));

        first.Delete(ownerId);

        var collections = await service.GetHomeCollectionsAsync();
        Assert.That(collections.Select(collection => collection.Id), Is.EqualTo(new[] { second.Id }));
        Assert.That(await service.GetCollectionAsync(first.Id), Is.Null);
        Assert.That(await service.GetPlaceAsync(place.Id), Is.Not.Null);
        Assert.That(await service.GetPlacesAsync(null), Has.Length.EqualTo(1));

        second.ChangeVisibility(ownerId, false);
        // видимость переключается для проверки сброса IsFeatured = false
        second.ChangeVisibility(ownerId, true);

        Assert.That(await service.GetHomeCollectionsAsync(), Is.Empty);
        Assert.That(await service.GetPlaceAsync(place.Id), Is.Not.Null);
        Assert.That(await service.GetPlacesAsync(null), Is.Empty);
        Assert.That(await service.GetPlacesAsync("House"), Is.Empty);
        Assert.That(place.IsDeleted, Is.False);
    }

    [Test]
    public async Task test_GetCollection_DeletedPlace()
    {
        var authorId = Guid.NewGuid();
        var place = new Place(authorId, "House", "Description", new Coordinates(56, 60));
        var collection = new PlaceCollection(authorId, "Architecture");
        collection.AddPlace(authorId, place.Id);
        collection.ChangeVisibility(authorId, true);
        var source = new TestReadSource { Places = [place], Collections = [collection] };
        var service = new PublicReadService(source);

        place.Delete(authorId);

        Assert.That(await service.GetPlaceAsync(place.Id), Is.Null);
        Assert.That(await service.GetPlacesAsync(null), Is.Empty);
        Assert.That(await service.GetPlacesAsync("House"), Is.Empty);

        var response = (await service.GetCollectionAsync(collection.Id))!;
        Assert.That(response.Places, Has.Length.EqualTo(1));
        var placeholder = response.Places[0];
        Assert.That(placeholder.Id, Is.EqualTo(place.Id));
        Assert.That(placeholder.IsDeleted, Is.True);
        Assert.That(placeholder.Place, Is.Null);
    }

    private class TestReadSource : IPlaceReadSource
    {
        public IReadOnlyList<Place> Places { get; set; } = [];
        public IReadOnlyList<PlaceCollection> Collections { get; set; } = [];

        public Task<IReadOnlyList<Place>> GetPlacesAsync(IReadOnlyCollection<Guid>? ids = null)
        {
            var places = ids == null ? Places : Places.Where(p => ids.Contains(p.Id)).ToArray();
            return Task.FromResult(places);
        }

        public Task<IReadOnlyList<PlaceCollection>> GetCollectionsAsync()
        {
            return Task.FromResult(Collections);
        }

        public Task<IReadOnlyDictionary<Guid, PlaceFreshness>> GetFreshnessAsync(Guid[] placeIds)
        {
            return Task.FromResult<IReadOnlyDictionary<Guid, PlaceFreshness>>(new Dictionary<Guid, PlaceFreshness>());
        }
    }
}
