using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Application;

/// <summary>
/// Актуальность места по оценкам пользователей (дата + значение последней оценки и число подтверждений)
/// </summary>
public record PlaceFreshness(DateTime? LastCheckedAt, bool? LastCheckOk, int ConfirmationCount)
{
    public static readonly PlaceFreshness None = new(null, null, 0);

    /// <summary>
    /// Считает актуальность места по его оценкам, без оценок None
    /// </summary>
    public static PlaceFreshness From(IEnumerable<PlaceCheck> checks)
    {
        var all = checks.ToArray();
        if (all.Length == 0)
            return None;

        var last = all.MaxBy(check => check.CheckedAt)!;
        return new PlaceFreshness(last.CheckedAt, last.Ok, all.Count(check => check.Ok));
    }
}