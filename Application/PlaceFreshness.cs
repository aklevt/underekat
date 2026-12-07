namespace UnderEkat.Api.Application;

/// <summary>
/// Актуальность места по оценкам пользователей (дата + значение последней оценки и число подтверждений)
/// </summary>
public record PlaceFreshness(DateTime? LastCheckedAt, bool? LastCheckOk, int ConfirmationCount)
{
    public static readonly PlaceFreshness None = new(null, null, 0);
}
