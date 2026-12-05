using System.Text.Json;

namespace UnderEkat.Api.Contracts;

public record CreateProductEventRequest(Guid Id, string? Name, JsonElement? Payload, DateTimeOffset? OccurredAt);
