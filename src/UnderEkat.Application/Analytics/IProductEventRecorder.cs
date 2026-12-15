using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Application;

/// <summary>
/// Добавляет события использования приложения к текущим изменениям
/// </summary>
public interface IProductEventRecorder
{
    void Record(VisitInfo? visit, Guid? userId, string name, object payload);

    Task RecordAsync(ProductEvent productEvent, CancellationToken cancellationToken);
}
