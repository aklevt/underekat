namespace UnderEkat.Api.Application;

/// <summary>
/// Подтвержденные заголовки браузера для записи событий использования
/// </summary>
public record VisitInfo(Guid VisitorId, Guid VisitId);