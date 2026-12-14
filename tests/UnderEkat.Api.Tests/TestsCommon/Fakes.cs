using UnderEkat.Api.Application;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Tests.TestSupport;

public class FakeUnitOfWork : IUnitOfWork
{
    public int BeginCount { get; private set; }
    public int SaveCount { get; private set; }
    public int CommitCount { get; private set; }

    public Task<IUnitOfWorkTransaction> BeginAsync(CancellationToken ct = default)
    {
        BeginCount++;
        return Task.FromResult<IUnitOfWorkTransaction>(new FakeTransaction(this));
    }

    public Task SaveChangesAsync(CancellationToken ct = default)
    {
        SaveCount++;
        return Task.CompletedTask;
    }

    private sealed class FakeTransaction(FakeUnitOfWork owner) : IUnitOfWorkTransaction
    {
        public Task CommitAsync(CancellationToken ct = default)
        {
            owner.CommitCount++;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

public class FakeProductEventRecorder : IProductEventRecorder
{
    public List<RecordedEvent> DirectEvents { get; } = [];
    public List<ProductEvent> QueuedEvents { get; } = [];

    public void Record(VisitInfo? visit, Guid? userId, string name, object payload)
    {
        DirectEvents.Add(new RecordedEvent(visit, userId, name, payload));
    }

    public Task RecordAsync(ProductEvent productEvent, CancellationToken cancellationToken)
    {
        QueuedEvents.Add(productEvent);
        return Task.CompletedTask;
    }
}

public record RecordedEvent(VisitInfo? Visit, Guid? UserId, string Name, object Payload);

public class FakeCollectionRepository : ICollectionRepository
{
    public bool IsAvailable { get; init; }
    public bool SavedNonempty { get; init; }
    public PlaceCollection? Own { get; init; }
    public IReadOnlyList<PlaceCollection> Official { get; init; } = [];

    public Task<(bool IsAvailable, bool SavedNonempty)> TrySaveAsync(
        Guid userId, Guid collectionId, CancellationToken cancellationToken)
    {
        return Task.FromResult((IsAvailable, SavedNonempty));
    }

    public Task RemoveSavedAsync(Guid userId, Guid collectionId, CancellationToken cancellationToken)
        => Task.CompletedTask;

    public Task<IReadOnlyList<SavedCollectionEntry>> GetSavedAsync(
        Guid userId, CancellationToken cancellationToken)
    {
        return Task.FromResult<IReadOnlyList<SavedCollectionEntry>>([]);
    }

    public Task LockOwnAsync(Guid collectionId, Guid ownerId, CancellationToken cancellationToken)
        => Task.CompletedTask;

    public Task<PlaceCollection?> FindOwnAsync(
        Guid collectionId, Guid ownerId, CancellationToken cancellationToken)
    {
        return Task.FromResult(Own);
    }

    public Task<PlaceCollection?> FindOwnIncludingDeletedAsync(
        Guid collectionId, Guid ownerId, CancellationToken cancellationToken)
    {
        return Task.FromResult(Own);
    }

    public Task<IReadOnlyList<PlaceCollection>> GetPersonalAsync(
        Guid ownerId, CancellationToken cancellationToken)
    {
        return Task.FromResult<IReadOnlyList<PlaceCollection>>([]);
    }

    public void Add(PlaceCollection collection)
    {
    }

    public Task<IReadOnlyList<PlaceCollection>> GetOfficialAsync(
        IReadOnlyCollection<Guid>? collectionIds, CancellationToken cancellationToken)
    {
        return Task.FromResult(Official);
    }
}

public class FakePlaceRepository : IPlaceRepository
{
    public Place? Own { get; init; }
    public Place? Any { get; init; }
    public IReadOnlyList<Place> OwnPlaces { get; init; } = [];
    public bool HasPublished { get; init; }
    public List<(Place Place, PlaceCheck Check)> Added { get; } = [];

    public Task<IReadOnlyList<Place>> GetOwnAsync(Guid authorId, CancellationToken cancellationToken)
        => Task.FromResult(OwnPlaces);

    public Task<Place?> FindByAuthorAsync(
        Guid placeId, Guid authorId, CancellationToken cancellationToken)
    {
        return Task.FromResult(Own);
    }

    public Task<Place?> FindAsync(Guid placeId, CancellationToken cancellationToken)
        => Task.FromResult(Any);

    public void Add(Place place, PlaceCheck check)
    {
        Added.Add((place, check));
    }

    public Task<bool> AnyPublishedAsync(
        IReadOnlyCollection<Guid> placeIds, CancellationToken cancellationToken)
    {
        return Task.FromResult(HasPublished);
    }

    public Task<bool> AllAvailableToAsync(
        Guid userId, IReadOnlyCollection<Guid> placeIds, CancellationToken cancellationToken)
    {
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<Place>> GetTrackedAsync(
        IReadOnlyCollection<Guid> placeIds, CancellationToken cancellationToken)
    {
        return Task.FromResult<IReadOnlyList<Place>>([]);
    }
}

/// <summary>
/// Отдает пустые списки мест, подборок и актуальности
/// </summary>
public class FakePlaceReadSource : IPlaceReadSource
{
    public Task<IReadOnlyList<Place>> GetPlacesAsync(IReadOnlyCollection<Guid>? ids = null)
        => Task.FromResult<IReadOnlyList<Place>>([]);

    public Task<IReadOnlyList<PlaceCollection>> GetCollectionsAsync()
        => Task.FromResult<IReadOnlyList<PlaceCollection>>([]);

    public Task<IReadOnlyDictionary<Guid, PlaceFreshness>> GetFreshnessAsync(Guid[] placeIds)
    {
        return Task.FromResult<IReadOnlyDictionary<Guid, PlaceFreshness>>(
            new Dictionary<Guid, PlaceFreshness>());
    }
}
