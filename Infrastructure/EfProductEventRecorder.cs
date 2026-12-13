using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using UnderEkat.Api.Application;
using UnderEkat.Api.Application.Exceptions;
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

    /// <summary>
    /// Идемпотентно записывает событие напрямую в БД, не изменяя отслеживаемые сущности (игнор дубликатов по id)
    /// </summary>
    public async Task RecordAsync(ProductEvent productEvent, CancellationToken cancellationToken)
    {
        try
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO product_events (id, visitor_id, visit_id, user_id, name, payload, occurred_at, recorded_at)
                VALUES ({productEvent.Id}, {productEvent.VisitorId}, {productEvent.VisitId}, {productEvent.UserId},
                    {productEvent.Name}, {productEvent.Payload}::jsonb, {productEvent.OccurredAt}, {productEvent.RecordedAt})
                ON CONFLICT (id) DO NOTHING
                """, cancellationToken);
        }
        catch (PostgresException exception) when (exception.SqlState is PostgresErrorCodes.InvalidTextRepresentation
            or PostgresErrorCodes.NumericValueOutOfRange or PostgresErrorCodes.UntranslatableCharacter
            or PostgresErrorCodes.CharacterNotInRepertoire)
        {
            throw new InvalidProductEventException();
        }
    }
}
