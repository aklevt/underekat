using Microsoft.EntityFrameworkCore;
using Npgsql;
using UnderEkat.Api.Application;
using UnderEkat.Api.Application.Exceptions;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Infrastructure;

public class EfPlaceCheckRepository : IPlaceCheckRepository
{
    private readonly UnderEkatDbContext db;

    public EfPlaceCheckRepository(UnderEkatDbContext db)
    {
        this.db = db;
    }

    public async Task<PlaceCheck[]> GetMineAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await db.PlaceChecks.AsNoTracking()
            .Where(check => check.UserId == userId)
            .OrderBy(check => check.PlaceId)
            .ToArrayAsync(cancellationToken);
    }

    public async Task<bool> IsAvailableAsync(
        Guid placeId, Guid userId, CancellationToken cancellationToken)
    {
        var place = await db.Places.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == placeId, cancellationToken);
        return place?.IsAvailableTo(userId) ?? false;
    }

    public Task<PlaceCheck?> FindAsync(Guid placeId, Guid userId, CancellationToken cancellationToken)
    {
        return db.PlaceChecks.FirstOrDefaultAsync(
            check => check.PlaceId == placeId && check.UserId == userId, cancellationToken);
    }

    public async Task AddAsync(PlaceCheck check, CancellationToken cancellationToken)
    {
        db.PlaceChecks.Add(check);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            // При одновременной отправке двух оценок от одного пользователя отлавливается повторная запись в БД
            if (exception.InnerException is not PostgresException postgresException
                || postgresException.SqlState != PostgresErrorCodes.UniqueViolation)
                throw;

            db.Entry(check).State = EntityState.Detached;
            throw new PlaceCheckAlreadyExistsException();
        }
    }

    public Task UpdateAsync(PlaceCheck check, CancellationToken cancellationToken)
    {
        db.PlaceChecks.Update(check);
        return db.SaveChangesAsync(cancellationToken);
    }

    public Task RemoveAsync(Guid placeId, Guid userId, CancellationToken cancellationToken)
    {
        return db.PlaceChecks
            .Where(check => check.PlaceId == placeId && check.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);
    }
}
