using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UnderEkat.Api.Application;
using UnderEkat.Api.Configuration;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Domain.Enums;

namespace UnderEkat.Api.Controllers;

[ApiController]
[Route("api/v1/places")]
public class PlaceController(PublicReadService readService, PlaceService placeService) : ControllerBase
{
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
        return await placeService.GetPersonalAsync(User.GetUserId(), cancellationToken);
    }

    [Authorize]
    [HttpGet("mine/{id:guid}", Name = nameof(GetPersonalPlace))]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [EndpointSummary("Получить свое место по id")]
    [ProducesResponseType<PlaceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlaceResponse>> GetPersonalPlace(Guid id, CancellationToken cancellationToken)
    {
        var place = await placeService.GetPersonalAsync(id, User.GetUserId(), cancellationToken);
        return place is null ? NotFound() : Ok(place);
    }

    [Authorize]
    [HttpPost("mine")]
    [EndpointSummary("Создать свое место в своей подборке")]
    [ProducesResponseType<PlaceResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlaceResponse>> CreatePersonal(
        CreatePersonalPlaceRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var place = await placeService.CreatePersonalAsync(
                User.GetUserId(), request, ProductAnalytics.ReadVisit(HttpContext), cancellationToken);

            return place is null
                ? NotFound()
                : CreatedAtRoute(nameof(GetPersonalPlace), new { id = place.Id }, place);
        }
        catch (ArgumentException exception)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: exception.Message);
        }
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
        try
        {
            var place = await placeService.UpdatePersonalAsync(
                id, User.GetUserId(), request, cancellationToken);

            return place is null ? NotFound() : Ok(place);
        }
        catch (ArgumentException exception)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: exception.Message);
        }
    }

    [Authorize]
    [HttpDelete("mine/{id:guid}")]
    [EndpointSummary("Удалить свое место, сохранив заглушки в подборках")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeletePersonal(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await placeService.DeletePersonalAsync(id, User.GetUserId(), cancellationToken);
        return deleted ? NoContent() : NotFound();
    }

    [Authorize(Roles = nameof(UserRole.Editor))]
    [HttpPost]
    [EndpointSummary("Создать официальную метку и добавить ее в подборки UnderEkat с доступом по ссылке")]
    [ProducesResponseType<PlaceResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PlaceResponse>> CreateOfficial(
        CreateOfficialPlaceRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var place = await placeService.CreateOfficialAsync(User.GetUserId(), request, cancellationToken);
            return CreatedAtRoute(nameof(GetPlace), new { id = place.Id }, place);
        }
        catch (ArgumentException exception)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: exception.Message);
        }
    }

    [Authorize(Roles = nameof(UserRole.Editor))]
    [HttpPatch("{id:guid}")]
    [EndpointSummary("Изменить указанные поля официального места")]
    [ProducesResponseType<PlaceResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlaceResponse>> UpdateOfficial(
        Guid id, UpdateOfficialPlaceRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var place = await placeService.UpdateOfficialAsync(id, request, cancellationToken);
            return place is null ? NotFound() : Ok(place);
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (ArgumentException exception)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: exception.Message);
        }
    }
}
