using UnderEkat.Api.Application.Exceptions;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Application;

/// <summary>
/// Возвращает оценки актуальности пользователя и изменяет их
/// </summary>
public class PlaceCheckService(IPlaceCheckRepository checks, IPlaceReadSource places)
{
    public async Task<PlaceCheckItemResponse[]> GetMineAsync(
        Guid userId, CancellationToken cancellationToken)
    {
        var mine = await checks.GetMineAsync(userId, cancellationToken);
        return mine
            .Select(check => new PlaceCheckItemResponse(check.PlaceId, check.Ok, check.CheckedAt))
            .ToArray();
    }

    /// <summary>
    /// Сохраняет или обновляет оценку места, если оно доступно пользователю
    /// </summary>
    public async Task<PlaceFreshnessResponse?> VoteAsync(
        Guid placeId, Guid userId, bool ok, DateTime now, CancellationToken cancellationToken)
    {
        if (!await checks.IsAvailableAsync(placeId, userId, cancellationToken))
            return null;

        var check = await checks.FindAsync(placeId, userId, cancellationToken);
        if (check is null)
            await checks.AddAsync(new PlaceCheck(placeId, userId, ok, now), cancellationToken);
        else
        {
            if (!check.CanBeRepeated(now))
                throw new PlaceCheckAlreadyExistsException(check.RepeatAvailableAt);

            check.Change(ok, now);
            await checks.UpdateAsync(check, cancellationToken);
        }

        return await ReadFreshnessAsync(placeId, userId, cancellationToken);
    }

    /// <summary>
    /// Удаляет оценку пользователя, если место ему доступно
    /// </summary>
    public async Task<PlaceFreshnessResponse?> UndoAsync(
        Guid placeId, Guid userId, CancellationToken cancellationToken)
    {
        if (!await checks.IsAvailableAsync(placeId, userId, cancellationToken))
            return null;

        await checks.RemoveAsync(placeId, userId, cancellationToken);
        return await ReadFreshnessAsync(placeId, userId, cancellationToken);
    }

    /// <summary>
    /// Возвращает обновленную статистику актуальности места вместе с оценкой пользователя
    /// </summary>
    private async Task<PlaceFreshnessResponse> ReadFreshnessAsync(
        Guid placeId, Guid userId, CancellationToken cancellationToken)
    {
        var all = await places.GetFreshnessAsync([placeId]);
        var freshness = all.GetValueOrDefault(placeId) ?? PlaceFreshness.None;
        var mine = await checks.FindAsync(placeId, userId, cancellationToken);

        return new PlaceFreshnessResponse
        {
            LastCheckedAt = freshness.LastCheckedAt,
            LastCheckOk = freshness.LastCheckOk,
            ConfirmationCount = freshness.ConfirmationCount,
            MyVote = mine is null ? null : new MyPlaceCheckResponse(mine.Ok, mine.CheckedAt)
        };
    }
}
