using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Application;

/// <summary>
/// Принимает отзывы о приложении
/// </summary>
public class FeedbackService(IFeedbackRepository feedbacks)
{
    /// <summary>
    /// Создает отзыв и сохраняет его
    /// </summary>
    public Task SubmitAsync(string? text, Guid? userId, CancellationToken cancellationToken)
        => feedbacks.AddAsync(new Feedback(text, userId), cancellationToken);
}
