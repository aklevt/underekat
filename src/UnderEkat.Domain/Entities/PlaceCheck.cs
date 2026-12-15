namespace UnderEkat.Api.Domain.Entities;

/// <summary>
/// Оценка актуальности места от одного пользователя, хранится в таблице place_checks
/// </summary>
public class PlaceCheck
{
    public const int RepeatAfterMonths = 1;

    public Guid PlaceId { get; }
    public Guid UserId { get; }
    public bool Ok { get; private set; }
    public DateTime CheckedAt { get; private set; }

    /// <summary>
    /// Дата, после которой оценку можно повторить
    /// </summary>
    public DateTime RepeatAvailableAt => CheckedAt.AddMonths(RepeatAfterMonths);

    public PlaceCheck(Guid placeId, Guid userId, bool ok, DateTime now)
    {
        if (placeId == Guid.Empty)
            throw new ArgumentException("Не указан id места", nameof(placeId));

        if (userId == Guid.Empty)
            throw new ArgumentException("Не указан пользователь оценки", nameof(userId));

        PlaceId = placeId;
        UserId = userId;
        Ok = ok;
        CheckedAt = now;
    }

    /// <summary>
    /// Проверяет, что с прошлой оценки прошел месяц
    /// </summary>
    public bool CanBeRepeated(DateTime now)
    {
        return RepeatAvailableAt <= now;
    }

    /// <summary>
    /// Заменяет оценку новой, если месяц с прошлой оценки уже прошел
    /// </summary>
    public void Change(bool ok, DateTime now)
    {
        if (!CanBeRepeated(now))
            throw new InvalidOperationException($"Повторно оценить место можно после {RepeatAvailableAt:dd.MM.yyyy}");

        Ok = ok;
        CheckedAt = now;
    }

    private PlaceCheck()
    {
    }
}
