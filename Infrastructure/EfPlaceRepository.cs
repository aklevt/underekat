using Microsoft.EntityFrameworkCore;
using UnderEkat.Api.Application;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Infrastructure;

/// <summary>
/// Хранит места в PostgreSQL через EF Core
/// </summary>
public class EfPlaceRepository : IPlaceRepository
{
    private readonly UnderEkatDbContext db;

    public EfPlaceRepository(UnderEkatDbContext db)
    {
        this.db = db;
    }

    public async Task<IReadOnlyList<Place>> GetOwnAsync(Guid authorId, CancellationToken cancellationToken)
    {
        return await db.Places.AsNoTracking()
            .Where(place => place.AuthorId == authorId && !place.IsDeleted)
            .OrderBy(place => place.Name)
            .ThenBy(place => place.Id)
            .ToArrayAsync(cancellationToken);
    }

    public Task<Place?> FindByAuthorAsync(Guid placeId, Guid authorId, CancellationToken cancellationToken)
    {
        return db.Places.FirstOrDefaultAsync(
            place => place.Id == placeId && place.AuthorId == authorId, cancellationToken);
    }

    public Task<Place?> FindAsync(Guid placeId, CancellationToken cancellationToken)
    {
        return db.Places.FirstOrDefaultAsync(place => place.Id == placeId, cancellationToken);
    }

    public void Add(Place place, PlaceCheck check)
    {
        db.Places.Add(place);
        db.PlaceChecks.Add(check);
    }

    public Task<bool> AnyPublishedAsync(IReadOnlyCollection<Guid> placeIds, CancellationToken cancellationToken)
    {
        return db.Places.AnyAsync(
            place => placeIds.Contains(place.Id) && place.IsPublished && !place.IsDeleted,
            cancellationToken);
    }

    public async Task<bool> AllAvailableToAsync(
        Guid userId, IReadOnlyCollection<Guid> placeIds, CancellationToken cancellationToken)
    {
        if (placeIds.Count == 0)
            return true;

        var count = await db.Places.CountAsync(
            place => placeIds.Contains(place.Id) && !place.IsDeleted
                && (place.AuthorId == userId || place.IsPublished),
            cancellationToken);
        return count == placeIds.Count;
    }

    public async Task<IReadOnlyList<Place>> GetTrackedAsync(
        IReadOnlyCollection<Guid> placeIds, CancellationToken cancellationToken)
    {
        return await db.Places
            .Where(place => placeIds.Contains(place.Id))
            .ToArrayAsync(cancellationToken);
    }
}
