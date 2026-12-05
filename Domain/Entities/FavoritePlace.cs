namespace UnderEkat.Api.Domain.Entities;

public class FavoritePlace(Guid userId, Guid placeId)
{
    public Guid UserId { get; } = userId;
    public Guid PlaceId { get; } = placeId;
}
