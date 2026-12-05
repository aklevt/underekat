using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UnderEkat.Api.Configuration;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Infrastructure;

namespace UnderEkat.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/collections/saved")]
public class SavedCollectionController(UnderEkatDbContext db) : ControllerBase
{
    private Guid ActorId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [EndpointSummary("Получить сохраненные подборки")]
    [ProducesResponseType<SavedCollectionResponse[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SavedCollectionResponse[]>> GetSaved(CancellationToken cancellationToken)
    {
        var userId = ActorId;
        var available = db.Collections.Where(c => c.IsPublic && !c.IsDeleted);
        var savedCollections =
            from saved in db.SavedCollections
            where saved.UserId == userId
            join collection in available on saved.CollectionId equals collection.Id into matches
            from collection in matches.DefaultIfEmpty()
            orderby collection.Name, saved.CollectionId
            select new SavedCollectionResponse(saved.CollectionId, collection == null
                ? null
                : new CollectionSummaryResponse
                {
                    Id = collection.Id,
                    Name = collection.Name,
                    Description = collection.Description,
                    Icon = collection.Icon,
                    Tint = collection.Tint,
                    IsPublic = collection.IsPublic
                });

        return Ok(await savedCollections.ToArrayAsync(cancellationToken));
    }

    [HttpPut("{id:guid}")]
    [EndpointSummary("Сохранить чужую подборку с доступом по ссылке")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Save(Guid id, CancellationToken cancellationToken)
    {
        var userId = ActorId;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var saved = await db.TrySaveCollectionAsync(userId, id, cancellationToken);
        if (!saved.IsAvailable)
            return NotFound();

        if (saved.SavedNonempty)
        {
            ProductAnalytics.Record(db, HttpContext, userId, "collection_saved", new { collectionId = id });
            await db.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    [EndpointSummary("Убрать подборку из сохраненных")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Remove(Guid id, CancellationToken cancellationToken)
    {
        var userId = ActorId;
        await db.SavedCollections.Where(saved => saved.UserId == userId && saved.CollectionId == id)
            .ExecuteDeleteAsync(cancellationToken);

        return NoContent();
    }
}
