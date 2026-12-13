using System.Text.Json;
using UnderEkat.Api.Application;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Infrastructure;

/// <summary>
/// Добавляет события использования в текущий контекст без сохранения изменений
/// </summary>
public class EfProductEventRecorder(UnderEkatDbContext db) : IProductEventRecorder
{
    public void Record(VisitInfo? visit, Guid? userId, string name, object payload)
    {
        if (visit is null)
            return;

        db.ProductEvents.Add(new ProductEvent(Guid.NewGuid(), visit.VisitorId, visit.VisitId, userId, name,
            JsonSerializer.Serialize(payload), DateTime.UtcNow));
    }
}
