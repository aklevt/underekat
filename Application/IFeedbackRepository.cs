using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Application;

/// <summary>
/// Сохраняет отзывы в хранилище
/// </summary>
public interface IFeedbackRepository
{
    Task AddAsync(Feedback feedback, CancellationToken cancellationToken);
}
