using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UnderEkat.Api.Application;
using UnderEkat.Api.Configuration;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Domain.Enums;

namespace UnderEkat.Api.Controllers;

[ApiController]
[Route("api/v1/collections")]
public class CollectionController(CollectionService collections) : ControllerBase
{
    [HttpGet]
    [EndpointSummary("Получить подборки с главной")]
    [ProducesResponseType<CollectionSummaryResponse[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CollectionSummaryResponse[]>> GetHomeCollections()
    {
        return Ok(await collections.GetHomeAsync());
    }

    [Authorize(Roles = nameof(UserRole.Editor))]
    [HttpGet("official")]
    [EndpointSummary("Получить подборки UnderEkat с доступом по ссылке для новой метки")]
    public async Task<CollectionSummaryResponse[]> GetOfficial(CancellationToken cancellationToken)
    {
        return await collections.GetOfficialAsync(cancellationToken);
    }

    [Authorize]
    [HttpGet("mine")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [EndpointSummary("Получить свои подборки")]
    [ProducesResponseType<CollectionSummaryResponse[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CollectionSummaryResponse[]>> GetPersonal(CancellationToken cancellationToken)
    {
        return Ok(await collections.GetPersonalAsync(User.GetUserId(), cancellationToken));
    }

    [Authorize]
    [HttpGet("mine/{id:guid}", Name = nameof(GetPersonalCollection))]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [EndpointSummary("Получить свою подборку с местами по id")]
    [ProducesResponseType<CollectionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CollectionResponse>> GetPersonalCollection(Guid id, CancellationToken cancellationToken)
    {
        var collection = await collections.GetPersonalAsync(id, User.GetUserId(), cancellationToken);
        return collection is null ? NotFound() : Ok(collection);
    }

    [Authorize]
    [HttpPost("mine")]
    [EndpointSummary("Создать подборку, доступную только владельцу")]
    [ProducesResponseType<CollectionResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CollectionResponse>> CreatePersonal(
        CreateCollectionRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var collection = await collections.CreatePersonalAsync(
                User.GetUserId(), request, cancellationToken);

            return CreatedAtRoute(nameof(GetPersonalCollection), new { id = collection.Id }, collection);
        }
        catch (ArgumentException exception)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: exception.Message);
        }
    }

    [Authorize]
    [HttpPatch("mine/{id:guid}")]
    [EndpointSummary("Изменить название, оформление, состав и доступ к своей подборке")]
    [ProducesResponseType<CollectionSummaryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdatePersonal(
        Guid id, UpdateCollectionRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var collection = await collections.UpdatePersonalAsync(
                id, User.GetUserId(), request, ProductAnalytics.ReadVisit(HttpContext), cancellationToken);

            return collection is null ? NotFound() : Ok(collection);
        }
        catch (ArgumentException exception)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: exception.Message);
        }
    }

    [Authorize]
    [HttpPatch("mine/{id:guid}/visibility")]
    [EndpointSummary("Изменить доступ к своей подборке по ссылке")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ChangePersonalLinkAccess(
        Guid id, ChangeCollectionVisibilityRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var changed = await collections.ChangeVisibilityAsync(
                id, User.GetUserId(), request.IsPublic!.Value,
                ProductAnalytics.ReadVisit(HttpContext), cancellationToken);

            return changed ? NoContent() : NotFound();
        }
        catch (ArgumentException exception)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: exception.Message);
        }
    }

    [Authorize]
    [HttpDelete("mine/{id:guid}")]
    [EndpointSummary("Удалить свою подборку, сохранив ее метки")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeletePersonal(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await collections.DeletePersonalAsync(id, User.GetUserId(), cancellationToken);
        return deleted ? NoContent() : NotFound();
    }

    [HttpGet("{id:guid}", Name = nameof(GetCollection))]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [EndpointSummary("Открыть подборку с местами по ссылке")]
    [ProducesResponseType<CollectionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CollectionResponse>> GetCollection(Guid id)
    {
        var collection = await collections.GetPublicAsync(id);
        return collection is null ? NotFound() : Ok(collection);
    }
}
