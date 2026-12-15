namespace UnderEkat.Api.Domain.Entities;

/// <summary>
/// Событие использования приложения для продуктовой аналитики
/// </summary>
public class ProductEvent(
    Guid id,
    Guid visitorId,
    Guid visitId,
    Guid? userId,
    string name,
    string payload,
    DateTime occurredAt)
{
    public Guid Id { get; } = id;
    public Guid VisitorId { get; } = visitorId;
    public Guid VisitId { get; } = visitId;
    public Guid? UserId { get; } = userId;
    public string Name { get; } = name;
    public string Payload { get; } = payload;
    public DateTime OccurredAt { get; private set; } = occurredAt;
    public DateTime RecordedAt { get; private set; } = DateTime.UtcNow;
}
