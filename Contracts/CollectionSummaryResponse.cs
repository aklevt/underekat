namespace UnderEkat.Api.Contracts;

/// <summary>
/// Краткие данные подборки для списка
/// </summary>
public class CollectionSummaryResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Icon { get; set; } = "📍";
    public string? Tint { get; set; }
    public bool IsPublic { get; set; }
}
