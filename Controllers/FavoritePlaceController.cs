using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UnderEkat.Api.Application;
using UnderEkat.Api.Configuration;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Infrastructure;

namespace UnderEkat.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/places/favorites")]
public class FavoritePlaceController(UnderEkatDbContext db) : ControllerBase
{
    private Guid ActorId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [EndpointSummary("Получить метки из избранного")]
    public async Task<PlaceResponse[]> GetFavorites(CancellationToken cancellationToken)
    {
        var userId = ActorId;
        var places = await (
            from favorite in db.FavoritePlaces
            join place in db.Places.AsNoTracking() on favorite.PlaceId equals place.Id
            where favorite.UserId == userId && !place.IsDeleted && (place.AuthorId == userId || place.IsPublished)
            orderby place.Name, place.Id
            select place).ToArrayAsync(cancellationToken);

        var freshness = await db.GetFreshnessAsync(places.Select(place => place.Id).ToArray(), cancellationToken);
        return places.Select(place => PublicReadService.ToResponse(place, freshness.GetValueOrDefault(place.Id))).ToArray();
    }

    [HttpPut("{id:guid}")]
    [EndpointSummary("Добавить метку в избранное")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Save(Guid id, CancellationToken cancellationToken)
    {
        var userId = ActorId;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var results = await db.Database.SqlQuery<int>($"""
            WITH available_place AS (
                SELECT id FROM places
                WHERE id = {id} AND NOT is_deleted AND (author_id = {userId} OR is_published)
                FOR SHARE
            ),
            saved AS (
                INSERT INTO favorite_places (user_id, place_id)
                SELECT {userId}, id FROM available_place
                ON CONFLICT (user_id, place_id) DO NOTHING
                RETURNING 1
            )
            SELECT CASE WHEN EXISTS (SELECT 1 FROM saved) THEN 2
                        WHEN EXISTS (SELECT 1 FROM available_place) THEN 1 ELSE 0 END AS "Value"
            """).ToListAsync(cancellationToken);

        var result = results.Single();
        if (result == 0)
            return NotFound();

        if (result == 2)
        {
            ProductAnalytics.Record(db, HttpContext, userId, "favorite_added", new { placeId = id });
            await db.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    [EndpointSummary("Убрать метку из избранного")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Remove(Guid id, CancellationToken cancellationToken)
    {
        var userId = ActorId;
        await db.FavoritePlaces.Where(favorite => favorite.UserId == userId && favorite.PlaceId == id)
            .ExecuteDeleteAsync(cancellationToken);

        return NoContent();
    }
}
