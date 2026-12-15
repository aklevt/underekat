using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using UnderEkat.Api.Application;
using UnderEkat.Api.Application.Exceptions;
using UnderEkat.Api.Configuration;
using UnderEkat.Api.Contracts;

namespace UnderEkat.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1/events")]
public class ProductAnalyticsController(ProductEventService productEvents) : ControllerBase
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
        try
        {
            var recorded = await productEvents.RecordAsync(request, ProductAnalytics.ReadVisit(HttpContext),
                User.FindUserId(), DateTime.UtcNow, cancellationToken);

            return recorded
                ? NoContent()
                : Problem(statusCode: StatusCodes.Status400BadRequest, title: "Некорректное событие аналитики");
        }
        catch (InvalidProductEventException exception)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: exception.Message);
        }
    }
}
