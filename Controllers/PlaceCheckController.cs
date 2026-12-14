using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UnderEkat.Api.Application;
using UnderEkat.Api.Application.Exceptions;
using UnderEkat.Api.Contracts;

namespace UnderEkat.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/places")]
public class PlaceCheckController(PlaceCheckService checks) : ControllerBase
{
    [HttpGet("votes/mine")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [EndpointSummary("Получить свои оценки актуальности")]
    public Task<PlaceCheckItemResponse[]> GetMine(CancellationToken cancellationToken)
    {
        return checks.GetMineAsync(User.GetUserId(), cancellationToken);
    }

    [HttpPut("{id:guid}/vote")]
    [EndpointSummary("Оценить актуальность метки")]
    [ProducesResponseType<PlaceFreshnessResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PlaceFreshnessResponse>> Vote(
        Guid id, PlaceCheckRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var freshness = await checks.VoteAsync(
                id, User.GetUserId(), request.Ok!.Value, DateTime.UtcNow, cancellationToken);
            if (freshness is null)
                return NotFound();

            return Ok(freshness);
        }
        catch (PlaceCheckAlreadyExistsException exception)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: exception.Message);
        }
    }

    [HttpDelete("{id:guid}/vote")]
    [EndpointSummary("Отменить свою оценку актуальности метки")]
    [ProducesResponseType<PlaceFreshnessResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlaceFreshnessResponse>> Undo(Guid id, CancellationToken cancellationToken)
    {
        var freshness = await checks.UndoAsync(id, User.GetUserId(), cancellationToken);
        if (freshness is null)
            return NotFound();

        return Ok(freshness);
    }
}
