using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UnderEkat.Api.Configuration;
using UnderEkat.Api.Infrastructure;

namespace UnderEkat.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("s")]
public class ShortLinkController(UnderEkatDbContext db, IConfiguration configuration) : ControllerBase
{
    private static readonly Regex ValidSlug = new(
        "^[a-z0-9_-]{1,32}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    [HttpGet("{slug}")]
    [EndpointSummary("Открыть короткую ссылку и перейти на целевую страницу")]
    public async Task<IActionResult> RedirectSlug(string slug, CancellationToken cancellationToken)
    {
        var normalizedSlug = slug.Trim().ToLowerInvariant();
        if (!ValidSlug.IsMatch(normalizedSlug) || IsBot(Request.Headers.UserAgent.ToString()))
            return Redirect("/");

        var targetUrl = "/";
        var source = normalizedSlug;
        var overrideValue = configuration.GetSection("ShortLinks").GetChildren()
            .FirstOrDefault(child => string.Equals(child.Key, normalizedSlug, StringComparison.OrdinalIgnoreCase));
        if (overrideValue is not null)
        {
            var overrideTarget = overrideValue["TargetUrl"];
            if (!string.IsNullOrWhiteSpace(overrideTarget) && IsSafeTargetUrl(overrideTarget))
                targetUrl = overrideTarget;
            var overrideSource = overrideValue["Source"];
            if (!string.IsNullOrWhiteSpace(overrideSource))
                source = overrideSource;
        }

        var device = ProductAnalytics.ReadDevice(HttpContext);

        var visitorId = Guid.NewGuid();
        var visitId = Guid.NewGuid();
        if (ProductAnalytics.TryReadVisit(HttpContext, out var headerVisitorId, out var headerVisitId))
        {
            visitorId = headerVisitorId;
            visitId = headerVisitId;
        }

        Guid? userId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : (Guid?)null;

        var ua = Request.Headers.UserAgent.ToString();
        var shortUa = ua.Length > 150 ? ua[..150] : ua;

        var payload = JsonSerializer.Serialize(new
        {
            source,
            slug = normalizedSlug,
            targetUrl,
            device,
            ua = shortUa
        });

        try
        {
            db.ProductEvents.Add(new ProductEvent(Guid.NewGuid(), visitorId, visitId, userId, "short_link_opened", payload));
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine("SHORTLINK_EVENT_WRITE_FAILURE: " + exception);
        }

        return Redirect(targetUrl);
    }

    /// <summary>
    /// Проверяет, что переопределенный адрес ведет внутрь сайта
    /// </summary>
    private static bool IsSafeTargetUrl(string targetUrl)
    {
        return targetUrl.StartsWith('/') && !targetUrl.StartsWith("//");
    }

    private static bool IsBot(string userAgent)
    {
        return string.IsNullOrWhiteSpace(userAgent);
    }
}