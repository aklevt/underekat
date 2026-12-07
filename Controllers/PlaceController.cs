using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UnderEkat.Api.Application;
using UnderEkat.Api.Configuration;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Domain.Entities;
using UnderEkat.Api.Domain.Enums;
using UnderEkat.Api.Domain.ValueObjects;
using UnderEkat.Api.Infrastructure;

namespace UnderEkat.Api.Controllers;

[ApiController]
[Route("api/v1/places")]
public class PlaceController(PublicReadService readService, UnderEkatDbContext db) : ControllerBase
{
    private Guid ActorId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("{id}", Name = nameof(GetPlace))]
    [EndpointSummary("Получить опубликованную метку по id")]
    [ProducesResponseType<PlaceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlaceResponse>> GetPlace(Guid id)
    {
        var place = await readService.GetPlaceAsync(id);

        if (place == null)
            return NotFound();

        return Ok(place);
    }

    [HttpGet]
    [EndpointSummary("Получить метки с главной с поиском по названию")]
    [ProducesResponseType<PlaceResponse[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlaceResponse[]>> GetAll([FromQuery] string? search)
    {
        return Ok(await readService.GetPlacesAsync(search));
    }

    [Authorize]
    [HttpGet("mine")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [EndpointSummary("Получить все свои места, в том числе без подборок")]
    public async Task<PlaceResponse[]> GetPersonalPlaces(CancellationToken cancellationToken)
    {
        var ownerId = ActorId;
        var places = await db.Places.AsNoTracking()
            .Where(p => p.AuthorId == ownerId && !p.IsDeleted)
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id)
            .ToArrayAsync(cancellationToken);
        var freshness = await db.GetFreshnessAsync(places.Select(place => place.Id).ToArray(), cancellationToken);
        return places.Select(place => PublicReadService.ToResponse(place, freshness.GetValueOrDefault(place.Id))).ToArray();
    }

    [Authorize]
    [HttpGet("mine/{id:guid}", Name = nameof(GetPersonalPlace))]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [EndpointSummary("Получить свое место по id")]
    [ProducesResponseType<PlaceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlaceResponse>> GetPersonalPlace(Guid id, CancellationToken cancellationToken)
    {
        var authorId = ActorId;
        var place = await db.Places.AsNoTracking().FirstOrDefaultAsync(
            p => p.Id == id && p.AuthorId == authorId && !p.IsDeleted, cancellationToken);

        if (place is null)
            return NotFound();

        var freshness = await db.GetFreshnessAsync([id], cancellationToken);
        return Ok(PublicReadService.ToResponse(place, freshness.GetValueOrDefault(id)));
    }

    [Authorize]
    [HttpPost("mine")]
    [EndpointSummary("Создать свое место в своей подборке")]
    [ProducesResponseType<PlaceResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlaceResponse>> CreatePersonal(
        CreatePersonalPlaceRequest request, CancellationToken cancellationToken)
    {
        var authorId = ActorId;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.LockCollectionAsync(request.CollectionId.GetValueOrDefault(), authorId, cancellationToken);
        var collection = await db.Collections.FirstOrDefaultAsync(
            c => c.Id == request.CollectionId && c.OwnerId == authorId && !c.IsDeleted, cancellationToken);

        if (collection is null)
            return NotFound();

        Place place;
        try
        {
            place = CreatePlace(authorId, request);
        }
        catch (ArgumentException exception)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: exception.Message);
        }

        if (collection.IsPublic)
        {
            place.Publish(authorId);
            var existingIds = collection.PlaceIds.ToArray();
            if (ProductAnalytics.TryReadVisit(HttpContext, out _, out _)
                && !await db.PublishedPlaces().AnyAsync(p => existingIds.Contains(p.Id), cancellationToken))
            {
                ProductAnalytics.Record(db, HttpContext, authorId, "collection_link_available",
                    new { collectionId = collection.Id });
            }
        }

        collection.AddPlace(authorId, place.Id);
        ProductAnalytics.Record(db, HttpContext, authorId, "place_added_to_collection",
            new { collectionId = collection.Id, placeId = place.Id });
        db.Places.Add(place);
        var check = new PlaceCheck(place.Id, authorId, true, DateTime.UtcNow);
        db.PlaceChecks.Add(check);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return CreatedAtRoute(nameof(GetPersonalPlace), new { id = place.Id },
            PublicReadService.ToResponse(place, new PlaceFreshness(check.CheckedAt, true, 1)));
    }

    [Authorize]
    [HttpPatch("mine/{id:guid}")]
    [EndpointSummary("Изменить указанные поля своего места")]
    [ProducesResponseType<PlaceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlaceResponse>> UpdatePersonal(
        Guid id, UpdatePlaceRequest request, CancellationToken cancellationToken)
    {
        var authorId = ActorId;
        var place = await db.Places.FirstOrDefaultAsync(
            p => p.Id == id && p.AuthorId == authorId && !p.IsDeleted, cancellationToken);

        if (place is null)
            return NotFound();

        return await UpdatePlaceAsync(place, authorId, request, cancellationToken);
    }

    [Authorize]
    [HttpDelete("mine/{id:guid}")]
    [EndpointSummary("Удалить свое место, сохранив заглушки в подборках")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeletePersonal(Guid id, CancellationToken cancellationToken)
    {
        var authorId = ActorId;
        var place = await db.Places.FirstOrDefaultAsync(
            p => p.Id == id && p.AuthorId == authorId, cancellationToken);

        if (place is null)
            return NotFound();

        place.Delete(authorId);
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [Authorize(Roles = nameof(UserRole.Editor))]
    [HttpPost]
    [EndpointSummary("Создать официальную метку и добавить ее в подборки UnderEkat с доступом по ссылке")]
    [ProducesResponseType<PlaceResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PlaceResponse>> CreateOfficial(
        CreateOfficialPlaceRequest request, CancellationToken cancellationToken)
    {
        var authorId = SystemUsers.UnderEkatId;
        var collectionIds = request.CollectionIds.Distinct().ToArray();
        var collections = await db.Collections
            .Where(c => collectionIds.Contains(c.Id) && c.OwnerId == authorId && c.IsPublic && !c.IsDeleted)
            .ToListAsync(cancellationToken);

        if (collections.Count != collectionIds.Length)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Некоторые подборки недоступны для публикации места");

        Place place;
        try
        {
            place = CreatePlace(authorId, request);
        }
        catch (ArgumentException exception)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: exception.Message);
        }

        place.Publish(authorId);
        foreach (var collection in collections)
            collection.AddPlace(authorId, place.Id);

        db.Places.Add(place);
        var check = new PlaceCheck(place.Id, ActorId, true, DateTime.UtcNow);
        db.PlaceChecks.Add(check);
        await db.SaveChangesAsync(cancellationToken);
        return CreatedAtRoute(nameof(GetPlace), new { id = place.Id },
            PublicReadService.ToResponse(place, new PlaceFreshness(check.CheckedAt, true, 1)));
    }

    [Authorize(Roles = nameof(UserRole.Editor))]
    [HttpPatch("{id:guid}")]
    [EndpointSummary("Изменить указанные поля официального места")]
    [ProducesResponseType<PlaceResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlaceResponse>> UpdateOfficial(
        Guid id, UpdateOfficialPlaceRequest request, CancellationToken cancellationToken)
    {
        var place = await db.Places.FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted, cancellationToken);
        if (place is null)
            return NotFound();
        var authorId = SystemUsers.UnderEkatId;
        if (place.AuthorId != authorId)
            return Forbid();

        return await UpdatePlaceAsync(place, authorId, request, cancellationToken);
    }

    /// <summary>
    /// Проверяет и сохраняет переданные поля места после проверки доступа
    /// </summary>
    private async Task<ActionResult<PlaceResponse>> UpdatePlaceAsync(
        Place place, Guid authorId, UpdatePlaceRequest request, CancellationToken cancellationToken)
    {
        if (request.Latitude.HasValue != request.Longitude.HasValue)
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Широту и долготу нужно передавать вместе");

        try
        {
            var location = place.Location;
            if (request.Latitude is double latitude && request.Longitude is double longitude)
                location = new Coordinates(latitude, longitude);
            place.Update(authorId, request.Name ?? place.Name, request.Description ?? place.Description,
                location, request.Address ?? place.Address);
            place.ChangeAccess(authorId, request.Access ?? place.Access, request.Guard ?? place.Guard);
            if (request.Tags is not null)
                place.ChangeTags(authorId, request.Tags);
        }
        catch (ArgumentException exception)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: exception.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        var freshness = await db.GetFreshnessAsync([place.Id], cancellationToken);
        return Ok(PublicReadService.ToResponse(place, freshness.GetValueOrDefault(place.Id)));
    }

    /// <summary>
    /// Создает место из общих полей запроса от имени выбранного автора
    /// </summary>
    private static Place CreatePlace(Guid authorId, CreatePlaceRequest request)
    {
        var location = new Coordinates(request.Latitude!.Value, request.Longitude!.Value);
        var place = new Place(authorId, request.Name, request.Description, location,
            request.Access, request.Guard, request.Address);

        if (request.Tags is not null)
            place.ChangeTags(authorId, request.Tags);

        return place;
    }
}
