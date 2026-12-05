namespace UnderEkat.Api.Domain.Entities;

/// <summary>
/// Связь между пользователем и сохраненной им подборкой
/// </summary>
public class SavedCollection(Guid userId, Guid collectionId)
{
    public Guid UserId { get; } = userId;
    public Guid CollectionId { get; } = collectionId;
}
