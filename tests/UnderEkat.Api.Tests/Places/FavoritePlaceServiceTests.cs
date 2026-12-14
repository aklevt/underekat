using NUnit.Framework;
using UnderEkat.Api.Application;
using UnderEkat.Api.Domain.Entities;
using UnderEkat.Api.Tests.TestSupport;

namespace UnderEkat.Api.Tests.Places;

public class FavoritePlaceServiceTests
{
    private static readonly VisitInfo Visit = new(Guid.NewGuid(), Guid.NewGuid());

    [Test]
    public async Task test_Save_Unavailable()
    {
        var favorites = new FakeFavoritePlaceRepository { IsAvailable = false, Added = false };
        var unitOfWork = new FakeUnitOfWork();
        var events = new FakeProductEventRecorder();
        var service = new FavoritePlaceService(favorites, new FakePlaceReadSource(), unitOfWork, events);

        var saved = await service.SaveAsync(Guid.NewGuid(), Guid.NewGuid(), Visit, CancellationToken.None);

        Assert.That(saved, Is.False);
        Assert.That(events.DirectEvents, Is.Empty);
        Assert.That(unitOfWork.SaveCount, Is.EqualTo(0));
        Assert.That(unitOfWork.CommitCount, Is.EqualTo(0));
    }

    [Test]
    public async Task test_Save_FirstAdded()
    {
        var favorites = new FakeFavoritePlaceRepository { IsAvailable = true, Added = true };
        var unitOfWork = new FakeUnitOfWork();
        var events = new FakeProductEventRecorder();
        var service = new FavoritePlaceService(favorites, new FakePlaceReadSource(), unitOfWork, events);

        var saved = await service.SaveAsync(Guid.NewGuid(), Guid.NewGuid(), Visit, CancellationToken.None);

        Assert.That(saved, Is.True);
        Assert.That(events.DirectEvents.Select(recorded => recorded.Name), Is.EqualTo(new[] { "favorite_added" }));
        Assert.That(unitOfWork.SaveCount, Is.EqualTo(1));
        Assert.That(unitOfWork.CommitCount, Is.EqualTo(1));
    }

    /// <summary>
    /// Проверяет, что повторное добавление метки не создает второе событие favorite_added
    /// </summary>
    [Test]
    public async Task test_Save_AlreadyAdded()
    {
        var favorites = new FakeFavoritePlaceRepository { IsAvailable = true, Added = false };
        var unitOfWork = new FakeUnitOfWork();
        var events = new FakeProductEventRecorder();
        var service = new FavoritePlaceService(favorites, new FakePlaceReadSource(), unitOfWork, events);

        var saved = await service.SaveAsync(Guid.NewGuid(), Guid.NewGuid(), Visit, CancellationToken.None);

        Assert.That(saved, Is.True);
        Assert.That(events.DirectEvents, Is.Empty);
        Assert.That(unitOfWork.SaveCount, Is.EqualTo(0));
        Assert.That(unitOfWork.CommitCount, Is.EqualTo(1));
    }

    private class FakeFavoritePlaceRepository : IFavoritePlaceRepository
    {
        public bool IsAvailable { get; init; }
        public bool Added { get; init; }

        public Task<IReadOnlyList<Place>> GetFavoritesAsync(Guid userId, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<Place>>([]);

        public Task<(bool IsAvailable, bool Added)> TrySaveAsync(
            Guid userId, Guid placeId, CancellationToken cancellationToken)
        {
            return Task.FromResult((IsAvailable, Added));
        }

        public Task RemoveAsync(Guid userId, Guid placeId, CancellationToken cancellationToken)
            => Task.CompletedTask;
    }
}
