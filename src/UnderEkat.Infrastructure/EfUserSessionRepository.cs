using Microsoft.EntityFrameworkCore;
using UnderEkat.Api.Application;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Infrastructure;

public class EfUserSessionRepository : IUserSessionRepository
{
    private readonly UnderEkatDbContext db;

    public EfUserSessionRepository(UnderEkatDbContext db)
    {
        this.db = db;
    }

    public async Task AddAsync(UserSession session)
    {
        db.Sessions.Add(session);
        await db.SaveChangesAsync();
    }

    public Task<UserSession?> FindByTokenHashAsync(string tokenHash)
    {
        return db.Sessions.SingleOrDefaultAsync(session => session.TokenHash == tokenHash);
    }

    /// <summary>
    /// Сохраняет завершение сессии в БД
    /// </summary>
    public async Task SaveChangesAsync()
    {
        await db.SaveChangesAsync();
    }
}
