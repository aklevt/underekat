using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using UnderEkat.Api.Configuration;
using UnderEkat.Api.Contracts;
using UnderEkat.Api.Domain.Entities;
using UnderEkat.Api.Infrastructure;

namespace UnderEkat.Api.Controllers;

[ApiController]
[Route("api/v1/feedback")]
public class FeedbackController(UnderEkatDbContext db) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost]
    [EnableRateLimiting(SecurityExtensions.FeedbackRateLimitPolicy)]
    [EndpointSummary("Отправить отзыв о приложении")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Create(CreateFeedbackRequest request, CancellationToken cancellationToken)
    {
        Guid? userId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
        Feedback feedback;
        try
        {
            feedback = new Feedback(request.Text, userId);
        }
        catch (ArgumentException exception)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: exception.Message);
        }

        db.Feedbacks.Add(feedback);
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}
