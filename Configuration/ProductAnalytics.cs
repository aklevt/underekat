using System.Text.Json;
using UnderEkat.Api.Infrastructure;

namespace UnderEkat.Api.Configuration;

internal static class ProductAnalytics
{
    internal const string VisitorHeader = "X-Analytics-Visitor-Id";
    internal const string VisitHeader = "X-Analytics-Visit-Id";

    internal static bool TryReadVisit(HttpContext context, out Guid visitorId, out Guid visitId)
    {
        var headers = context.Request.Headers;
        var hasVisitor = Guid.TryParse(headers[VisitorHeader], out visitorId) && visitorId != Guid.Empty;
        var hasVisit = Guid.TryParse(headers[VisitHeader], out visitId) && visitId != Guid.Empty;
        return hasVisitor && hasVisit;
    }

    /// <summary>
    /// Добавляет подтвержденное действие в ту же транзакцию, что и изменение данных
    /// </summary>
    internal static void Record(UnderEkatDbContext db, HttpContext context, Guid userId, string name, object payload)
    {
        if (TryReadVisit(context, out var visitorId, out var visitId))
            db.ProductEvents.Add(new ProductEvent(Guid.NewGuid(), visitorId, visitId, userId, name,
                JsonSerializer.Serialize(payload)));
    }
}
