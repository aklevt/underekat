using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using UnderEkat.Api.Configuration;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Infrastructure;

namespace UnderEkat.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1/analytics/events")]
public class ProductAnalyticsController(UnderEkatDbContext db) : ControllerBase
{
    [HttpPost]
    [RequestSizeLimit(4096)]
    [EnableRateLimiting(SecurityExtensions.AnalyticsRateLimitPolicy)]
    [EndpointSummary("Записать событие использования приложения")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Record(CreateProductEventRequest request, CancellationToken cancellationToken)
    {
        Guid? userId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
        if (request.Id == Guid.Empty || !ProductAnalytics.TryReadVisit(HttpContext, out var visitorId, out var visitId)
            || (request.Name == "account_signed_in" && userId is null) || !TryReadPayload(request, out var payload))
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Некорректное событие аналитики");

        var recordedAt = DateTime.UtcNow;
        var clientTime = request.OccurredAt?.UtcDateTime;
        var occurredAt = clientTime >= recordedAt.AddMinutes(-10) && clientTime <= recordedAt
            ? clientTime.GetValueOrDefault()
            : recordedAt;
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO product_events (id, visitor_id, visit_id, user_id, name, payload, occurred_at, recorded_at)
                VALUES ({request.Id}, {visitorId}, {visitId}, {userId}, {request.Name}, {payload}::jsonb, {occurredAt}, {recordedAt})
                ON CONFLICT (id) DO NOTHING
                """, cancellationToken);
        }
        catch (PostgresException exception) when (exception.SqlState is PostgresErrorCodes.InvalidTextRepresentation
            or PostgresErrorCodes.NumericValueOutOfRange or PostgresErrorCodes.UntranslatableCharacter
            or PostgresErrorCodes.CharacterNotInRepertoire)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Некорректные данные события аналитики");
        }

        return NoContent();
    }

    /// <summary>
    /// Проверяет поля контракта события и сохраняет дополнительные данные
    /// </summary>
    private static bool TryReadPayload(CreateProductEventRequest request, out string payload)
    {
        payload = "{}";
        if (request.Payload is not { ValueKind: JsonValueKind.Object } data)
            return request.Name is ("map_opened" or "account_signed_in") && request.Payload is null;

        var fields = new Dictionary<string, object>();
        foreach (var field in data.EnumerateObject())
        {
            var value = field.Value;
            object? normalized = field.Name switch
            {
                "placeId" or "collectionId" or "routeId" => ReadNonemptyGuid(value),
                "device" => ReadChoice(value, "mobile", "desktop"),
                "source" => ReadChoice(value, "home", "search", "favorites", "own_collection", "saved_collection", "shared_link", "map"),
                "method" => ReadChoice(value, "walk", "yandex", "google", "2gis"),
                "stopCount" => value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var count)
                    && count is >= 2 and <= 100 ? count : null,
                _ => value
            };

            if (normalized is null || !fields.TryAdd(field.Name, normalized))
                return false;
        }

        var valid = request.Name switch
        {
            "map_opened" or "account_signed_in" => true,
            "place_opened" => fields.ContainsKey("placeId") && fields.TryGetValue("source", out var source)
                && ((string)source is not ("own_collection" or "saved_collection" or "shared_link") || fields.ContainsKey("collectionId")),
            "saved_collection_opened" or "shared_collection_opened" => fields.ContainsKey("collectionId"),
            "route_calculated" or "first_stop_reached" => fields.ContainsKey("routeId"),
            "navigation_selected" => fields.ContainsKey("routeId") && fields.ContainsKey("method"),
            _ => false
        };

        if (valid && request.Name == "first_stop_reached")
            payload = JsonSerializer.Serialize(new { routeId = (Guid)fields["routeId"] });
        else if (valid)
            payload = JsonSerializer.Serialize(fields);

        return valid;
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
