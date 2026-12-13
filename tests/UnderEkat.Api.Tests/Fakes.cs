using UnderEkat.Api.Application;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Tests;

/// <summary>
/// Считает вызовы транзакции и сохранения, не обращаясь к БД
/// </summary>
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

/// <summary>
/// Запоминает записанные события использования
/// </summary>
public class FakeProductEventRecorder : IProductEventRecorder
{
    public List<RecordedEvent> Events { get; } = [];
    public List<ProductEvent> RecordedEvents { get; } = [];

    public void Record(VisitInfo? visit, Guid? userId, string name, object payload)
    {
        Events.Add(new RecordedEvent(visit, userId, name, payload));
    }

    public Task RecordAsync(ProductEvent productEvent, CancellationToken cancellationToken)
    {
        RecordedEvents.Add(productEvent);
        return Task.CompletedTask;
    }
}

public record RecordedEvent(VisitInfo? Visit, Guid? UserId, string Name, object Payload);

/// <summary>
/// Подменяет подборки без обращения к БД
/// </summary>
public class FakeCollectionRepository : ICollectionRepository
{
    public bool IsAvailable { get; init; }
    public bool SavedNonempty { get; init; }
    public Collection? Own { get; init; }
    public IReadOnlyList<Collection> Official { get; init; } = [];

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

    public Task<Collection?> FindOwnAsync(
        Guid collectionId, Guid ownerId, CancellationToken cancellationToken)
    {
        return Task.FromResult(Own);
    }

    public Task<IReadOnlyList<Collection>> GetOfficialAsync(
        IReadOnlyCollection<Guid>? collectionIds, CancellationToken cancellationToken)
    {
        return Task.FromResult(Official);
    }
}

/// <summary>
/// Подменяет места без обращения к БД
/// </summary>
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
}

/// <summary>
/// Отдает пустые списки мест, подборок и актуальности
/// </summary>
public class FakePlaceReadSource : IPlaceReadSource
{
    public Task<IReadOnlyList<Place>> GetPlacesAsync(IReadOnlyCollection<Guid>? ids = null)
        => Task.FromResult<IReadOnlyList<Place>>([]);

    public Task<IReadOnlyList<Collection>> GetCollectionsAsync()
        => Task.FromResult<IReadOnlyList<Collection>>([]);

    public Task<IReadOnlyDictionary<Guid, PlaceFreshness>> GetFreshnessAsync(Guid[] placeIds)
    {
        return Task.FromResult<IReadOnlyDictionary<Guid, PlaceFreshness>>(
            new Dictionary<Guid, PlaceFreshness>());
    }
}
