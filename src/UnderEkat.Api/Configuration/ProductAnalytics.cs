using UnderEkat.Api.Application;

namespace UnderEkat.Api.Configuration;

internal static class ProductAnalytics
{
    internal const string VisitorHeader = "X-Analytics-Visitor-Id";
    internal const string VisitHeader = "X-Analytics-Visit-Id";
    internal const string VisitorCookie = "ue_vid";
    internal const string VisitCookie = "ue_sid";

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

    /// <summary>
    /// Читает id посетителя из заголовка, затем из cookie
    /// </summary>
    internal static Guid? ReadVisitorId(HttpContext context)
    {
        return ReadGuid(context.Request.Headers[VisitorHeader])
            ?? ReadGuid(context.Request.Cookies[VisitorCookie]);
    }

    /// <summary>
    /// Читает id визита из заголовка, затем из cookie
    /// </summary>
    internal static Guid? ReadVisitId(HttpContext context)
    {
        return ReadGuid(context.Request.Headers[VisitHeader])
            ?? ReadGuid(context.Request.Cookies[VisitCookie]);
    }

    internal static VisitInfo? ReadVisit(HttpContext context)
    {
        var visitorId = ReadVisitorId(context);
        var visitId = ReadVisitId(context);
        return visitorId.HasValue && visitId.HasValue
            ? new VisitInfo(visitorId.Value, visitId.Value)
            : null;
    }

    internal static bool TryReadVisit(HttpContext context, out Guid visitorId, out Guid visitId)
    {
        var visit = ReadVisit(context);
        visitorId = visit?.VisitorId ?? Guid.Empty;
        visitId = visit?.VisitId ?? Guid.Empty;
        return visit is not null;
    }

    /// <summary>
    /// Сохраняет id посетителя и визита, чтобы короткая ссылка и следующие события совпадали
    /// </summary>
    internal static void WriteVisitCookies(HttpContext context, Guid visitorId, Guid visitId)
    {
        var secure = context.Request.IsHttps;
        context.Response.Cookies.Append(VisitorCookie, visitorId.ToString(), new CookieOptions
        {
            Path = "/",
            MaxAge = TimeSpan.FromDays(365),
            SameSite = SameSiteMode.Lax,
            Secure = secure,
            HttpOnly = false
        });
        context.Response.Cookies.Append(VisitCookie, visitId.ToString(), new CookieOptions
        {
            Path = "/",
            SameSite = SameSiteMode.Lax,
            Secure = secure,
            HttpOnly = false
        });
    }

    private static Guid? ReadGuid(string? value)
    {
        return Guid.TryParse(value, out var id) && id != Guid.Empty ? id : null;
    }
}
