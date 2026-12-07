using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using UnderEkat.Api.Application;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Domain.Entities;
using UnderEkat.Api.Infrastructure;

namespace UnderEkat.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/places")]
public class PlaceCheckController(UnderEkatDbContext db) : ControllerBase
{
    private Guid ActorId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("votes/mine")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [EndpointSummary("Получить свои оценки актуальности")]
    public async Task<PlaceCheckItemResponse[]> GetMine(CancellationToken cancellationToken)
    {
        var userId = ActorId;
        return await db.PlaceChecks.AsNoTracking()
            .Where(check => check.UserId == userId)
            .OrderBy(check => check.PlaceId)
            .Select(check => new PlaceCheckItemResponse(check.PlaceId, check.Ok, check.CheckedAt))
            .ToArrayAsync(cancellationToken);
    }

    [HttpPut("{id:guid}/vote")]
    [EndpointSummary("Оценить актуальность метки")]
    [ProducesResponseType<PlaceFreshnessResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PlaceFreshnessResponse>> Vote(
        Guid id, PlaceCheckRequest request, CancellationToken cancellationToken)
    {
        var userId = ActorId;
        if (!await IsAvailableAsync(id, userId, cancellationToken))
            return NotFound();

        var now = DateTime.UtcNow;
        var check = await db.PlaceChecks.FirstOrDefaultAsync(
            c => c.PlaceId == id && c.UserId == userId, cancellationToken);
        try
        {
            if (check is null)
                db.PlaceChecks.Add(new PlaceCheck(id, userId, request.Ok!.Value, now));
            else
                check.Change(request.Ok!.Value, now);
        }
        catch (InvalidOperationException exception)
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: exception.Message);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            // Два одновременных первых запроса одного пользователя, вторая вставка нарушает уникальность
            if (exception.InnerException is not PostgresException postgresException
                || postgresException.SqlState != PostgresErrorCodes.UniqueViolation)
                throw;

            return Problem(statusCode: StatusCodes.Status409Conflict, title: "Оценка уже сохранена");
        }

        return Ok(await ReadFreshnessAsync(id, userId, cancellationToken));
    }

    [HttpDelete("{id:guid}/vote")]
    [EndpointSummary("Отменить свою оценку актуальности метки")]
    [ProducesResponseType<PlaceFreshnessResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlaceFreshnessResponse>> Undo(Guid id, CancellationToken cancellationToken)
    {
        var userId = ActorId;
        if (!await IsAvailableAsync(id, userId, cancellationToken))
            return NotFound();

        await db.PlaceChecks.Where(check => check.PlaceId == id && check.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);

        return Ok(await ReadFreshnessAsync(id, userId, cancellationToken));
    }

    /// <summary>
    /// Проверяет, что метка не удалена и опубликована либо принадлежит пользователю
    /// </summary>
    private Task<bool> IsAvailableAsync(Guid placeId, Guid userId, CancellationToken cancellationToken)
    {
        return db.Places.AnyAsync(
            p => p.Id == placeId && !p.IsDeleted && (p.AuthorId == userId || p.IsPublished), cancellationToken);
    }

    /// <summary>
    /// Собирает актуальность места и текущую оценку пользователя после изменения
    /// </summary>
    private async Task<PlaceFreshnessResponse> ReadFreshnessAsync(
        Guid placeId, Guid userId, CancellationToken cancellationToken)
    {
        var all = await db.GetFreshnessAsync([placeId], cancellationToken);
        var freshness = all.GetValueOrDefault(placeId) ?? PlaceFreshness.None;
        var mine = await db.PlaceChecks.AsNoTracking()
            .Where(check => check.PlaceId == placeId && check.UserId == userId)
            .Select(check => new MyPlaceCheckResponse(check.Ok, check.CheckedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return new PlaceFreshnessResponse
        {
            LastCheckedAt = freshness.LastCheckedAt,
            LastCheckOk = freshness.LastCheckOk,
            ConfirmationCount = freshness.ConfirmationCount,
            MyVote = mine
        };
    }
}
