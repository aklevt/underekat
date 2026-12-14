using System.Text.Json;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Application;

/// <summary>
/// Проверяет и сохраняет события аналитики
/// </summary>
public class ProductEventService(IProductEventRecorder events)
{
    /// <summary>
    /// Сохраняет событие
    /// false, если оно некорректно
    /// </summary>
    public async Task<bool> RecordAsync(
        CreateProductEventRequest request, VisitInfo? visit, Guid? userId, DateTime now,
        CancellationToken cancellationToken)
    {
        if (visit is null || request.Id == Guid.Empty || (request.Name == "account_signed_in" && userId is null)
            || !TryReadPayload(request, out var payload))
            return false;

        var occurredAt = NormalizeOccurredAt(request.OccurredAt?.UtcDateTime, now);
        var productEvent = new ProductEvent(request.Id, visit.VisitorId, visit.VisitId, userId,
            request.Name!, payload, occurredAt);
        await events.RecordAsync(productEvent, cancellationToken);
        return true;
    }

    /// <summary>
    /// Заменяет время клиента текущим, если оно вышло за пределы последних десяти минут
    /// </summary>
    private static DateTime NormalizeOccurredAt(DateTime? clientTime, DateTime now)
    {
        return clientTime.HasValue && clientTime.Value >= now.AddMinutes(-10) && clientTime.Value <= now
            ? clientTime.Value
            : now;
    }

    /// <summary>
    /// Проверяет поля контракта события и сохраняет дополнительные данные
    /// </summary>
    /// <summary>
    /// Проверяет поля контракта события и собирает payload для сохранения
    /// </summary>
    private static bool TryReadPayload(CreateProductEventRequest request, out string payload)
    {
        payload = "{}";

        if (!request.Payload.HasValue)
            return request.Name is "map_opened" or "account_signed_in";

        if (request.Payload.Value.ValueKind != JsonValueKind.Object)
            return false;

        var fields = new Dictionary<string, object>();
        foreach (var field in request.Payload.Value.EnumerateObject())
        {
            var value = field.Value;
            object? normalized = field.Name switch
            {
                "placeId" or "collectionId" or "routeId" => ReadNonemptyGuid(value),
                "device" => ReadChoice(value, "mobile", "desktop"),
                "source" => ReadChoice(value, "home", "search", "favorites", "own_collection",
                    "saved_collection", "shared_link", "map"),
                "method" => ReadChoice(value, "walk", "yandex", "google", "2gis"),
                "stopCount" => value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var count)
                    && count is >= 2 and <= 100 ? count : null,
                _ => value
            };

            if (normalized is null || !fields.TryAdd(field.Name, normalized))
                return false;
        }

        if (!HasRequiredFields(request.Name, fields))
            return false;

        payload = request.Name == "first_stop_reached"
            ? JsonSerializer.Serialize(new { routeId = (Guid)fields["routeId"] })
            : JsonSerializer.Serialize(fields);
        return true;
    }

    /// <summary>
    /// Проверяет, что для события переданы все обязательные поля
    /// </summary>
    private static bool HasRequiredFields(string? name, Dictionary<string, object> fields)
    {
        var sourceNeedsCollection = fields.TryGetValue("source", out var source)
                                    && (string)source is "own_collection" or "saved_collection" or "shared_link";

        switch (name)
        {
            case "map_opened" or "account_signed_in":
                return true;
            case "place_opened":
                return fields.ContainsKey("placeId") && fields.ContainsKey("source") &&
                       (!sourceNeedsCollection || fields.ContainsKey("collectionId"));
            case "saved_collection_opened" or "shared_collection_opened":
                return fields.ContainsKey("collectionId");
            case "route_calculated" or "first_stop_reached":
                return fields.ContainsKey("routeId");
            case "navigation_selected":
                return fields.ContainsKey("routeId") && fields.ContainsKey("method");
            default:
                return false;
        }
    }

    private static Guid? ReadNonemptyGuid(JsonElement value)
    {
        return value.ValueKind == JsonValueKind.String && value.TryGetGuid(out var id) && id != Guid.Empty ? id : null;
    }

    private static string? ReadChoice(JsonElement value, params string[] choices)
    {
        var text = value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        return choices.Contains(text) ? text : null;
    }
}
