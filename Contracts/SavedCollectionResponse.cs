namespace UnderEkat.Api.Contracts;

/// <summary>
/// Запись в списке сохраненных подборок
/// Краткие данные оригинала доступны, пока подборка открывается по ссылке
/// </summary>
public record SavedCollectionResponse(Guid CollectionId, CollectionSummaryResponse? Collection)
{
    public bool IsUnavailable => Collection is null;
}
