using UnderEkat.Api.Application;

namespace UnderEkat.Api.Configuration;

internal static class ProductAnalytics
{
    internal const string VisitorHeader = "X-Analytics-Visitor-Id";
    internal const string VisitHeader = "X-Analytics-Visit-Id";

    /// <summary>
    /// Определяет тип устройства по полю User-Agent запроса
    /// </summary>
    internal static string ReadDevice(HttpContext context)
    {
        var userAgent = context.Request.Headers.UserAgent.ToString();
        return userAgent.Contains("Mobile", StringComparison.OrdinalIgnoreCase)
            || userAgent.Contains("Android", StringComparison.OrdinalIgnoreCase)
            || userAgent.Contains("iPhone", StringComparison.OrdinalIgnoreCase) ? "mobile" : "desktop";
    }

    internal static VisitInfo? ReadVisit(HttpContext context)
    {
        var headers = context.Request.Headers;
        var hasVisitor = Guid.TryParse(headers[VisitorHeader], out var visitorId) && visitorId != Guid.Empty;
        var hasVisit = Guid.TryParse(headers[VisitHeader], out var visitId) && visitId != Guid.Empty;
        return hasVisitor && hasVisit ? new VisitInfo(visitorId, visitId) : null;
    }

    internal static bool TryReadVisit(HttpContext context, out Guid visitorId, out Guid visitId)
    {
        var visit = ReadVisit(context);
        visitorId = visit?.VisitorId ?? Guid.Empty;
        visitId = visit?.VisitId ?? Guid.Empty;
        return visit is not null;
    }
}