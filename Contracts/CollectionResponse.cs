namespace UnderEkat.Api.Contracts;

/// <summary>
/// Карточка подборки с местами и заглушками
/// </summary>
public class CollectionResponse : CollectionSummaryResponse
{
    public CollectionPlaceResponse[] Places { get; set; } = [];
}
