namespace UnderEkat.Api.Domain.Entities;

public class PlacePhoto
{
    public Guid Id { get; init; }
    public Guid PlaceId { get; init; }
    public required string StorageKey { get; init; }
    public required string ContentHash { get; init; }
    public required string ContentType { get; init; }
    public Guid? UploadedById { get; init; }
    public DateTime CreatedAt { get; init; }
}
