namespace UnderEkat.Api.Contracts;

/// <summary>
/// Актуальность места после изменения оценки и своя текущая оценка
/// </summary>
public class PlaceFreshnessResponse
{
    public DateTime? LastCheckedAt { get; init; }
    public bool? LastCheckOk { get; init; }
    public int ConfirmationCount { get; init; }
    public MyPlaceCheckResponse? MyVote { get; init; }
}
