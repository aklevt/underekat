using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UnderEkat.Api.Application;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Domain.Entities;
using UnderEkat.Api.Domain.Enums;
using UnderEkat.Api.Infrastructure;

namespace UnderEkat.Api.Controllers;

[ApiController]
[Route("api/v1/collections")]
public class CollectionController(PublicReadService readService, UnderEkatDbContext db) : ControllerBase
{
    [HttpGet]
    [EndpointSummary("Получить подборки UnderEkat")]
    [ProducesResponseType<CollectionSummaryResponse[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CollectionSummaryResponse[]>> GetAll()
    {
        return Ok(await readService.GetCollectionsAsync());
    }

    [Authorize(Roles = nameof(UserRole.Editor))]
    [HttpGet("official")]
    [EndpointSummary("Получить список публичных подборок UnderEkat для новой метки")]
    public async Task<CollectionSummaryResponse[]> GetOfficial(CancellationToken cancellationToken)
    {
        return await db.Collections
            .Where(c => c.OwnerId == SystemUsers.UnderEkatId && c.IsPublic && !c.IsDeleted)
            .OrderBy(c => c.Name)
            .Select(c => new CollectionSummaryResponse
            {
                Id = c.Id,
                Name = c.Name,
                Description = c.Description,
                Icon = c.Icon,
                Tint = c.Tint,
                IsPublic = c.IsPublic
            })
            .ToArrayAsync(cancellationToken);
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
