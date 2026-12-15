using System.Text.Json.Serialization;

namespace UnderEkat.Api.Contracts;

/// <summary>
/// Ссылка на место подборки или заглушка без подробностей
/// </summary>
public class CollectionPlaceResponse
{
    public Guid Id { get; set; }
    public bool IsDeleted { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsUnavailable { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PlaceResponse? Place { get; set; }
}
