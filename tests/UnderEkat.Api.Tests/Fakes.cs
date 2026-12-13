using UnderEkat.Api.Application;

namespace UnderEkat.Api.Tests;

/// <summary>
/// Считает вызовы транзакции и сохранения, не обращаясь к БД
/// </summary>
public class FakeUnitOfWork : IUnitOfWork
{
    public int BeginCount { get; private set; }
    public int SaveCount { get; private set; }
    public int CommitCount { get; private set; }

    public Task<IUnitOfWorkTransaction> BeginAsync(CancellationToken ct = default)
    {
        BeginCount++;
        return Task.FromResult<IUnitOfWorkTransaction>(new FakeTransaction(this));
    }

    public Task SaveChangesAsync(CancellationToken ct = default)
    {
        SaveCount++;
        return Task.CompletedTask;
    }

    private sealed class FakeTransaction(FakeUnitOfWork owner) : IUnitOfWorkTransaction
    {
        public Task CommitAsync(CancellationToken ct = default)
        {
            owner.CommitCount++;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

/// <summary>
/// Запоминает записанные события использования
/// </summary>
public class FakeProductEventRecorder : IProductEventRecorder
{
    public List<RecordedEvent> Events { get; } = [];

    public void Record(VisitInfo? visit, Guid? userId, string name, object payload)
    {
        Events.Add(new RecordedEvent(visit, userId, name, payload));
    }
}

public record RecordedEvent(VisitInfo? Visit, Guid? UserId, string Name, object Payload);
