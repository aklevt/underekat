using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UnderEkat.Api.Application;
using UnderEkat.Api.Configuration;
using UnderEkat.Api.Contracts;

namespace UnderEkat.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/collections/saved")]
public class SavedCollectionController(SavedCollectionService savedCollections) : ControllerBase
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [EndpointSummary("Получить сохраненные подборки")]
    [ProducesResponseType<SavedCollectionResponse[]>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SavedCollectionResponse[]>> GetSaved(CancellationToken cancellationToken)
    {
        return Ok(await savedCollections.GetSavedAsync(User.GetUserId(), cancellationToken));
    }

    [HttpPut("{id:guid}")]
    [EndpointSummary("Сохранить чужую подборку с доступом по ссылке")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Save(Guid id, CancellationToken cancellationToken)
    {
        var saved = await savedCollections.SaveAsync(
            User.GetUserId(), id, ProductAnalytics.ReadVisit(HttpContext), cancellationToken);
        return saved ? NoContent() : NotFound();
    }

    [HttpDelete("{id:guid}")]
    [EndpointSummary("Убрать подборку из сохраненных")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Remove(Guid id, CancellationToken cancellationToken)
    {
        await savedCollections.RemoveAsync(User.GetUserId(), id, cancellationToken);
        return NoContent();
    }
}
