using UnderEkat.Api.Application;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Infrastructure;

public class EfFeedbackRepository : IFeedbackRepository
{
    private readonly UnderEkatDbContext db;

    public EfFeedbackRepository(UnderEkatDbContext db)
    {
        this.db = db;
    }

    public async Task AddAsync(Feedback feedback, CancellationToken cancellationToken)
    {
        db.Feedbacks.Add(feedback);
        await db.SaveChangesAsync(cancellationToken);
    }
}
