using Microsoft.EntityFrameworkCore;
using Npgsql;
using UnderEkat.Api.Application;
using UnderEkat.Api.Application.Exceptions;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Infrastructure;

public class EfUserRepository : IUserRepository
{
    private readonly UnderEkatDbContext db;

    public EfUserRepository(UnderEkatDbContext db)
    {
        this.db = db;
    }

    /// <summary>
    /// Проверяет существование пользователя
    /// </summary>
    public Task<bool> ExistsAsync(string normalizedLogin)
    {
        return db.Users.AnyAsync(user => user.NormalizedLogin == normalizedLogin);
    }

    public Task<User?> FindByLoginAsync(string normalizedLogin)
    {
        return db.Users.SingleOrDefaultAsync(user => user.NormalizedLogin == normalizedLogin);
    }

    public Task<User?> FindByIdAsync(Guid id)
    {
        return db.Users.SingleOrDefaultAsync(user => user.Id == id);
    }

    /// <summary>
    /// Сохраняет нового пользователя, если логин еще не занят
    /// </summary>
    public async Task AddAsync(User user)
    {
        db.Users.Add(user);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException exception)
        {
            // UniqueViolation - код ошибки PostgreSQL при нарушении уникальности
            if (exception.InnerException is not PostgresException postgresException
                || postgresException.SqlState != PostgresErrorCodes.UniqueViolation
                || postgresException.ConstraintName != UnderEkatDbContext.UniqueLoginIndexName)
                throw;

            db.Entry(user).State = EntityState.Detached;
            throw new LoginAlreadyTakenException();
        }
    }
}
