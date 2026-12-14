using NUnit.Framework;
using UnderEkat.Api.Application;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Domain.Entities;
using UnderEkat.Api.Domain.ValueObjects;
using UnderEkat.Api.Tests.TestSupport;

namespace UnderEkat.Api.Tests.Places;

public class PlaceServiceTests
{
    private static readonly VisitInfo Visit = new(Guid.NewGuid(), Guid.NewGuid());

    [Test]
    public async Task test_CreatePersonal_CollectionNotFound()
    {
        var unitOfWork = new FakeUnitOfWork();
        var events = new FakeProductEventRecorder();
        var service = CreateService(new FakePlaceRepository(), new FakeCollectionRepository(), unitOfWork, events);
        var request = CreateRequest(Guid.NewGuid());

        var place = await service.CreatePersonalAsync(Guid.NewGuid(), request, Visit, CancellationToken.None);

        Assert.That(place, Is.Null);
        Assert.That(events.DirectEvents, Is.Empty);
        Assert.That(unitOfWork.SaveCount, Is.EqualTo(0));
        Assert.That(unitOfWork.CommitCount, Is.EqualTo(0));
    }

    [Test]
    public async Task test_CreatePersonal_PublicCollection()
    {
        var authorId = Guid.NewGuid();
        var collection = new PlaceCollection(authorId, "Collection");
        collection.ChangeVisibility(authorId, true);
        var places = new FakePlaceRepository { HasPublished = false };
        var unitOfWork = new FakeUnitOfWork();
        var events = new FakeProductEventRecorder();
        var service = CreateService(
            places, new FakeCollectionRepository { Own = collection }, unitOfWork, events);

        var place = await service.CreatePersonalAsync(
            authorId, CreateRequest(collection.Id), Visit, CancellationToken.None);

        Assert.That(place, Is.Not.Null);
        Assert.That(place!.IsPublished, Is.True);
        Assert.That(events.DirectEvents.Select(recorded => recorded.Name),
            Is.EqualTo(new[] { "collection_link_available", "place_added_to_collection" }));
        Assert.That(places.Added, Has.Count.EqualTo(1));
        Assert.That(unitOfWork.SaveCount, Is.EqualTo(1));
        Assert.That(unitOfWork.CommitCount, Is.EqualTo(1));
    }

    /// <summary>
    /// Место в закрытой подборке не публикуется и не открывает ссылку
    /// </summary>
    [Test]
    public async Task test_CreatePersonal_PrivateCollection()
    {
        var authorId = Guid.NewGuid();
        var collection = new PlaceCollection(authorId, "Collection");
        var unitOfWork = new FakeUnitOfWork();
        var events = new FakeProductEventRecorder();
        var service = CreateService(
            new FakePlaceRepository(), new FakeCollectionRepository { Own = collection }, unitOfWork, events);

        var place = await service.CreatePersonalAsync(
            authorId, CreateRequest(collection.Id), Visit, CancellationToken.None);

        Assert.That(place, Is.Not.Null);
        Assert.That(place!.IsPublished, Is.False);
        Assert.That(events.DirectEvents.Select(recorded => recorded.Name),
            Is.EqualTo(new[] { "place_added_to_collection" }));
    }

    [Test]
    public void test_CreatePersonal_EmptyName()
    {
        var authorId = Guid.NewGuid();
        var collection = new PlaceCollection(authorId, "Collection");
        var service = CreateService(
            new FakePlaceRepository(), new FakeCollectionRepository { Own = collection },
            new FakeUnitOfWork(), new FakeProductEventRecorder());
        var request = CreateRequest(collection.Id);
        request = new CreatePersonalPlaceRequest
        {
            Name = "",
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            CollectionId = request.CollectionId
        };

        Assert.ThrowsAsync<ArgumentException>(
            () => service.CreatePersonalAsync(authorId, request, Visit, CancellationToken.None));
    }

    [Test]
    public void test_UpdatePersonal_OneCoordinate()
    {
        var authorId = Guid.NewGuid();
        var place = NewPlace(authorId);
        var service = CreateService(
            new FakePlaceRepository { Own = place }, new FakeCollectionRepository(),
            new FakeUnitOfWork(), new FakeProductEventRecorder());
        var request = new UpdatePlaceRequest(null, null, null, 56.8, null, null, null, null);

        Assert.ThrowsAsync<ArgumentException>(
            () => service.UpdatePersonalAsync(place.Id, authorId, request, CancellationToken.None));
    }

    [Test]
    public async Task test_UpdatePersonal_NotFound()
    {
        var service = CreateService(
            new FakePlaceRepository(), new FakeCollectionRepository(),
            new FakeUnitOfWork(), new FakeProductEventRecorder());
        var request = new UpdatePlaceRequest(null, null, null, null, null, null, null, null);

        var place = await service.UpdatePersonalAsync(
            Guid.NewGuid(), Guid.NewGuid(), request, CancellationToken.None);

        Assert.That(place, Is.Null);
    }

    [Test]
    public async Task test_DeletePersonal_NotFound()
    {
        var service = CreateService(
            new FakePlaceRepository(), new FakeCollectionRepository(),
            new FakeUnitOfWork(), new FakeProductEventRecorder());

        var deleted = await service.DeletePersonalAsync(
            Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None);

        Assert.That(deleted, Is.False);
    }

    /// <summary>
    /// Официальное место может изменять только редактор от имени UnderEkat
    /// </summary>
    [Test]
    public void test_UpdateOfficial_NotOfficialAuthor()
    {
        var place = NewPlace(Guid.NewGuid());
        var service = CreateService(
            new FakePlaceRepository { Any = place }, new FakeCollectionRepository(),
            new FakeUnitOfWork(), new FakeProductEventRecorder());
        var request = new UpdateOfficialPlaceRequest(null, null, null, null, null, null, null, null);

        Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => service.UpdateOfficialAsync(place.Id, request, CancellationToken.None));
    }

    [Test]
    public void test_CreateOfficial_CollectionsUnavailable()
    {
        var service = CreateService(
            new FakePlaceRepository(), new FakeCollectionRepository(),
            new FakeUnitOfWork(), new FakeProductEventRecorder());
        var request = new CreateOfficialPlaceRequest
        {
            Name = "Official",
            Latitude = 56.8,
            Longitude = 60.6,
            CollectionIds = [Guid.NewGuid()]
        };

        Assert.ThrowsAsync<ArgumentException>(
            () => service.CreateOfficialAsync(Guid.NewGuid(), request, CancellationToken.None));
    }

    private static PlaceService CreateService(
        FakePlaceRepository places,
        FakeCollectionRepository collections,
        FakeUnitOfWork unitOfWork,
        FakeProductEventRecorder events)
    {
        return new PlaceService(places, collections, new FakePlaceReadSource(), unitOfWork, events);
    }

    private static CreatePersonalPlaceRequest CreateRequest(Guid collectionId)
    {
        return new CreatePersonalPlaceRequest
        {
            Name = "Place",
            Latitude = 56.8277,
            Longitude = 60.6102,
            CollectionId = collectionId
        };
    }

    private static Place NewPlace(Guid authorId)
    {
        return new Place(authorId, "Place", "", new Coordinates(56.8277, 60.6102));
    }
}
