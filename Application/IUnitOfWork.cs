namespace UnderEkat.Api.Application;

/// <summary>
/// Обертка для открытия транзакций и сохранения изменений нескольких репозиториев одной операцией
/// </summary>
public interface IUnitOfWork
{
    Task<IUnitOfWorkTransaction> BeginAsync(CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
}

public interface IUnitOfWorkTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken ct = default);
}