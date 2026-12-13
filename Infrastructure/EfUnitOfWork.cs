using Microsoft.EntityFrameworkCore.Storage;
using UnderEkat.Api.Application;

namespace UnderEkat.Api.Infrastructure;

public sealed class EfUnitOfWork(UnderEkatDbContext dbContext) : IUnitOfWork
{
    public async Task<IUnitOfWorkTransaction> BeginAsync(CancellationToken ct = default)
    {
        var tx = await dbContext.Database.BeginTransactionAsync(ct);
        return new EfTransaction(tx);
    }

    public Task SaveChangesAsync(CancellationToken ct = default) =>
        dbContext.SaveChangesAsync(ct);

    private sealed class EfTransaction(IDbContextTransaction tx) : IUnitOfWorkTransaction
    {
        public Task CommitAsync(CancellationToken ct = default) =>
            tx.CommitAsync(ct);

        public ValueTask DisposeAsync() =>
            tx.DisposeAsync();
    }
}