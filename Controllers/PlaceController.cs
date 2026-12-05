using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UnderEkat.Api.Application;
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
    [HttpGet("{id}", Name = nameof(GetPlace))]
    [EndpointSummary("Получить публичное место по id")]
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
    [EndpointSummary("Получить публичные места с поиском по названию")]
    [ProducesResponseType<PlaceResponse[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PlaceResponse[]>> GetAll([FromQuery] string? search)
    {
        return Ok(await readService.GetPlacesAsync(search));
    }

    [Authorize(Roles = nameof(UserRole.Editor))]
    [HttpPost]
    [EndpointSummary("Создать официальное место и добавить его в публичные подборки UnderEkat")]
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
            var location = new Coordinates(request.Latitude!.Value, request.Longitude!.Value);
            place = new Place(authorId, request.Name, request.Description, location, request.Access, request.Guard, request.Address);
            if (request.Tags is not null)
                place.ChangeTags(authorId, request.Tags);
        }
        catch (ArgumentException exception)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: exception.Message);
        }

        place.Publish(authorId);
        foreach (var collection in collections)
            collection.AddPlace(authorId, place.Id);

        db.Places.Add(place);
        await db.SaveChangesAsync(cancellationToken);
        return CreatedAtRoute(nameof(GetPlace), new { id = place.Id }, PublicReadService.ToResponse(place));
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
        return Ok(PublicReadService.ToResponse(place));
    }
}
