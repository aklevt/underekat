namespace UnderEkat.Api.Application;

/// <summary>
/// Добавляет события использования приложения к текущим изменениям
/// </summary>
public interface IProductEventRecorder
{
    /// <summary>
    /// Записывает событие, без заголовков визита ничего не добавляет
    /// </summary>
    void Record(VisitInfo? visit, Guid? userId, string name, object payload);
}
