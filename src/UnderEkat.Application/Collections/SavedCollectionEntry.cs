using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Application;

/// <summary>
/// Сохраненные подборки вместе с доступными краткими данными оригинала
/// </summary>
public record SavedCollectionEntry(Guid CollectionId, PlaceCollection? Collection);
