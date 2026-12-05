using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using UnderEkat.Api.Application;
using UnderEkat.Api.Configuration;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Domain.Entities;
using UnderEkat.Api.Domain.Enums;
using UnderEkat.Api.Infrastructure;

namespace UnderEkat.Api.Controllers;

[ApiController]
[Route("api/v1/collections")]
public class CollectionController(PublicReadService readService, UnderEkatDbContext db) : ControllerBase
{
    private Guid ActorId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    [EndpointSummary("Получить подборки с главной")]
    [ProducesResponseType<CollectionSummaryResponse[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CollectionSummaryResponse[]>> GetHomeCollections()
    {
        return Ok(await readService.GetHomeCollectionsAsync());
    }

    [Authorize(Roles = nameof(UserRole.Editor))]
    [HttpGet("official")]
    [EndpointSummary("Получить подборки UnderEkat с доступом по ссылке для новой метки")]
    public async Task<CollectionSummaryResponse[]> GetOfficial(CancellationToken cancellationToken)
    {
        return await db.Collections
            .Where(c => c.OwnerId == SystemUsers.UnderEkatId && c.IsPublic && !c.IsDeleted)
            .OrderBy(c => c.Name)
            .Select(c => new CollectionSummaryResponse
            {
                Id = c.Id, Name = c.Name, IsPublic = c.IsPublic,
                Description = c.Description, Icon = c.Icon, Tint = c.Tint
            })
            .ToArrayAsync(cancellationToken);
    }

    [Authorize]
    [HttpGet("mine")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [EndpointSummary("Получить свои подборки")]
    [ProducesResponseType<CollectionSummaryResponse[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CollectionSummaryResponse[]>> GetPersonal(CancellationToken cancellationToken)
    {
        var ownerId = ActorId;
        var collections = await db.Collections
            .Where(c => c.OwnerId == ownerId && !c.IsDeleted)
            .OrderBy(c => c.Name)
            .ThenBy(c => c.Id)
            .Select(c => new CollectionSummaryResponse
            {
                Id = c.Id, Name = c.Name, IsPublic = c.IsPublic,
                Description = c.Description, Icon = c.Icon, Tint = c.Tint
            })
            .ToArrayAsync(cancellationToken);

        return Ok(collections);
    }

    [Authorize]
    [HttpGet("mine/{id:guid}", Name = nameof(GetPersonalCollection))]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [EndpointSummary("Получить свою подборку с местами по id")]
    [ProducesResponseType<CollectionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CollectionResponse>> GetPersonalCollection(Guid id, CancellationToken cancellationToken)
    {
        var ownerId = ActorId;
        var collection = await db.Collections.AsNoTracking().FirstOrDefaultAsync(
            c => c.Id == id && c.OwnerId == ownerId && !c.IsDeleted, cancellationToken);

        if (collection is null)
            return NotFound();

        return Ok(await readService.ToCollectionResponseAsync(collection, ownerId));
    }

    [Authorize]
    [HttpPost("mine")]
    [EndpointSummary("Создать подборку, доступную только владельцу")]
    [ProducesResponseType<CollectionResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CollectionResponse>> CreatePersonal(
        CreateCollectionRequest request, CancellationToken cancellationToken)
    {
        Collection collection;
        try
        {
            collection = new Collection(ActorId, request.Name);
        }
        catch (ArgumentException exception)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: exception.Message);
        }

        db.Collections.Add(collection);
        await db.SaveChangesAsync(cancellationToken);

        var response = new CollectionResponse { Id = collection.Id, Name = collection.Name };
        return CreatedAtRoute(nameof(GetPersonalCollection), new { id = collection.Id }, response);
    }

    [Authorize]
    [HttpPatch("mine/{id:guid}")]
    [EndpointSummary("Изменить название, оформление, состав и доступ к своей подборке")]
    [ProducesResponseType<CollectionSummaryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> UpdatePersonal(
        Guid id, UpdateCollectionRequest request, CancellationToken cancellationToken)
    {
        return SavePersonalCollectionAsync(id, request, request.IsPublic, cancellationToken);
    }

    [Authorize]
    [HttpPatch("mine/{id:guid}/visibility")]
    [EndpointSummary("Изменить доступ к своей подборке по ссылке")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> ChangePersonalLinkAccess(
        Guid id, ChangeCollectionVisibilityRequest request, CancellationToken cancellationToken)
    {
        return SavePersonalCollectionAsync(id, null, request.IsPublic!.Value, cancellationToken);
    }

    [Authorize]
    [HttpDelete("mine/{id:guid}")]
    [EndpointSummary("Удалить свою подборку, сохранив ее метки")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeletePersonal(Guid id, CancellationToken cancellationToken)
    {
        var ownerId = ActorId;
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken);
        await db.LockCollectionAsync(id, ownerId, cancellationToken);
        var collection = await db.Collections.FirstOrDefaultAsync(
            c => c.Id == id && c.OwnerId == ownerId, cancellationToken);

        if (collection is null)
            return NotFound();

        collection.Delete(ownerId);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// Сохраняет состав и доступ к подборке и публикует метки владельца, если подборка доступна по ссылке
    /// </summary>
    private async Task<IActionResult> SavePersonalCollectionAsync(
        Guid id, UpdateCollectionRequest? request, bool? isPublic, CancellationToken cancellationToken)
    {
        var ownerId = ActorId;

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted, cancellationToken);
            await db.LockCollectionAsync(id, ownerId, cancellationToken);
            var collection = await db.Collections.FirstOrDefaultAsync(
                c => c.Id == id && c.OwnerId == ownerId && !c.IsDeleted, cancellationToken);

            if (collection is null)
                return NotFound();

            var placeIds = request?.PlaceIds?.Distinct().ToArray();
            var addedIds = placeIds?.Except(collection.PlaceIds).ToArray() ?? [];
            if (addedIds.Length > 0 && !await CanAddPlacesAsync(ownerId, addedIds, cancellationToken))
                return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Некоторые метки недоступны для добавления");

            var wasPublic = collection.IsPublic;
            var trackLink = (isPublic ?? wasPublic) && (!wasPublic || addedIds.Length > 0)
                && ProductAnalytics.TryReadVisit(HttpContext, out _, out _);
            var previousIds = collection.PlaceIds.ToArray();
            var linkHadPlaces = trackLink && wasPublic
                && await db.PublishedPlaces().AnyAsync(p => previousIds.Contains(p.Id), cancellationToken);

            if (request is not null)
            {
                collection.Rename(ownerId, request.Name);
                collection.ChangeAppearance(ownerId, request.Description, request.Icon, request.Tint);
            }

            if (placeIds is not null)
            {
                foreach (var removedId in collection.PlaceIds.Except(placeIds))
                    collection.RemovePlace(ownerId, removedId);
                foreach (var addedId in addedIds)
                {
                    collection.AddPlace(ownerId, addedId);
                    ProductAnalytics.Record(db, HttpContext, ownerId, "place_added_to_collection",
                        new { collectionId = id, placeId = addedId });
                }
            }

            if (isPublic.HasValue)
                collection.ChangeVisibility(ownerId, isPublic.Value);

            if (collection.IsPublic && (placeIds is not null || isPublic == true))
            {
                var finalIds = collection.PlaceIds.ToArray();
                await db.Places.Where(p => finalIds.Contains(p.Id) && p.AuthorId == ownerId && !p.IsDeleted && !p.IsPublished)
                    .ExecuteUpdateAsync(update => update.SetProperty(p => p.IsPublished, true), cancellationToken);

                if (trackLink && !linkHadPlaces
                    && await db.PublishedPlaces().AnyAsync(p => finalIds.Contains(p.Id), cancellationToken))
                {
                    ProductAnalytics.Record(db, HttpContext, ownerId, "collection_link_available", new { collectionId = id });
                }
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return request is null ? NoContent() : Ok(PublicReadService.ToCollectionSummary(collection));
        }
        catch (ArgumentException exception)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: exception.Message);
        }
        catch (Exception exception) when (
            exception is PostgresException { SqlState: PostgresErrorCodes.SerializationFailure } ||
            exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.SerializationFailure })
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: "Подборка изменилась. Откройте ее снова");
        }
    }

    /// <summary>
    /// Проверяет, что новые метки принадлежат владельцу подборки или уже опубликованы
    /// </summary>
    private async Task<bool> CanAddPlacesAsync(Guid ownerId, Guid[] placeIds, CancellationToken cancellationToken)
    {
        var count = await db.Places.CountAsync(place => placeIds.Contains(place.Id) && !place.IsDeleted
            && (place.AuthorId == ownerId || place.IsPublished), cancellationToken);
        return count == placeIds.Length;
    }

    [HttpGet("{id:guid}", Name = nameof(GetCollection))]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [EndpointSummary("Открыть подборку с местами по ссылке")]
    [ProducesResponseType<CollectionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CollectionResponse>> GetCollection(Guid id)
    {
        var collection = await readService.GetCollectionAsync(id);

        if (collection == null)
            return NotFound();

        return Ok(collection);
    }
}
