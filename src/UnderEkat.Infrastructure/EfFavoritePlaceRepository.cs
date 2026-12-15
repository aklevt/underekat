using Microsoft.EntityFrameworkCore;
using UnderEkat.Api.Application;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Infrastructure;

/// <summary>
/// Хранит избранные метки в PostgreSQL через EF Core
/// </summary>
public class EfFavoritePlaceRepository : IFavoritePlaceRepository
{
    private readonly UnderEkatDbContext db;

    public EfFavoritePlaceRepository(UnderEkatDbContext db)
    {
        this.db = db;
    }

    public async Task<IReadOnlyList<Place>> GetFavoritesAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await (
            from favorite in db.FavoritePlaces
            join place in db.Places.AsNoTracking() on favorite.PlaceId equals place.Id
            where favorite.UserId == userId && !place.IsDeleted && (place.AuthorId == userId || place.IsPublished)
            orderby place.Name, place.Id
            select place).ToArrayAsync(cancellationToken);
    }

    public async Task<(bool IsAvailable, bool Added)> TrySaveAsync(
        Guid userId, Guid placeId, CancellationToken cancellationToken)
    {
        var result = await db.Database.SqlQueryRaw<FavoritePlaceWriteResult>("""
            WITH available_place AS (
                SELECT id FROM places
                WHERE id = {0} AND NOT is_deleted AND (author_id = {1} OR is_published)
                FOR SHARE
            ),
            saved AS (
                INSERT INTO favorite_places (user_id, place_id)
                SELECT {1}, id FROM available_place
                ON CONFLICT (user_id, place_id) DO NOTHING
                RETURNING 1
            )
            SELECT EXISTS (SELECT 1 FROM available_place) AS "IsAvailable",
                   EXISTS (SELECT 1 FROM saved) AS "Added"
            """, placeId, userId).ToListAsync(cancellationToken);

        var write = result.Single();
        return (write.IsAvailable, write.Added);
    }

    public Task RemoveAsync(Guid userId, Guid placeId, CancellationToken cancellationToken)
    {
        return db.FavoritePlaces
            .Where(favorite => favorite.UserId == userId && favorite.PlaceId == placeId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    private sealed record FavoritePlaceWriteResult(bool IsAvailable, bool Added);
}
