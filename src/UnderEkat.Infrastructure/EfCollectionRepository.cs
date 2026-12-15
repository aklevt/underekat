using Microsoft.EntityFrameworkCore;
using UnderEkat.Api.Application;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Infrastructure;

/// <summary>
/// Хранит сохраненные подборки в PostgreSQL через EF Core
/// </summary>
public class EfCollectionRepository : ICollectionRepository
{
    private readonly UnderEkatDbContext db;

    public EfCollectionRepository(UnderEkatDbContext db)
    {
        this.db = db;
    }

    public async Task<(bool IsAvailable, bool SavedNonempty)> TrySaveAsync(
        Guid userId, Guid collectionId, CancellationToken cancellationToken)
    {
        // Повторное сохранение доступной подборки возвращает успех без создания дубля (SavedNonempty = false)
        var results = await db.Database.SqlQuery<SavedCollectionWriteResult>($"""
            WITH available_collection AS (
                SELECT c.id, EXISTS (
                    SELECT 1 FROM collection_places cp JOIN places p ON p.id = cp.place_id
                    WHERE cp.collection_id = c.id AND NOT p.is_deleted AND p.is_published
                ) AS has_places
                FROM collections c
                WHERE c.id = {collectionId} AND c.owner_id <> {userId} AND c.is_public AND NOT c.is_deleted
                -- Блокировка строки, чтобы автор не скрыл или не удалил подборку в момент сохранения
                FOR SHARE
            ),
            saved AS (
                INSERT INTO saved_collections (user_id, collection_id)
                SELECT {userId}, id FROM available_collection
                ON CONFLICT (user_id, collection_id) DO NOTHING
                RETURNING 1
            )
            SELECT EXISTS (SELECT 1 FROM available_collection) AS "IsAvailable",
                   EXISTS (SELECT 1 FROM saved) AND EXISTS (
                       SELECT 1 FROM available_collection WHERE has_places
                   ) AS "SavedNonempty"
            """).ToListAsync(cancellationToken);

        var result = results.Single();
        return (result.IsAvailable, result.SavedNonempty);
    }

    public Task RemoveSavedAsync(Guid userId, Guid collectionId, CancellationToken cancellationToken)
    {
        return db.SavedCollections
            .Where(saved => saved.UserId == userId && saved.CollectionId == collectionId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<SavedCollectionEntry>> GetSavedAsync(
        Guid userId, CancellationToken cancellationToken)
    {
        var available = db.Collections.AsNoTracking().Where(c => c.IsPublic && !c.IsDeleted);
        var saved =
            from entry in db.SavedCollections.AsNoTracking()
            where entry.UserId == userId
            join collection in available on entry.CollectionId equals collection.Id into matches
            from collection in matches.DefaultIfEmpty()
            orderby collection.Name, entry.CollectionId
            select new SavedCollectionEntry(entry.CollectionId, collection);

        return await saved.ToArrayAsync(cancellationToken);
    }

    public Task LockOwnAsync(Guid collectionId, Guid ownerId, CancellationToken cancellationToken)
    {
        // Блокирует строку подборки до конца транзакции
        // Одновременное открытие доступа по ссылке и добавление своей метки выполняются по очереди
        // Тогда метка успевает опубликоваться для тех, кто откроет подборку по ссылке
        return db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT id FROM collections WHERE id = {collectionId} AND owner_id = {ownerId} FOR UPDATE",
            cancellationToken);
    }

    public Task<PlaceCollection?> FindOwnAsync(
        Guid collectionId, Guid ownerId, CancellationToken cancellationToken)
    {
        return db.Collections.FirstOrDefaultAsync(
            collection => collection.Id == collectionId && collection.OwnerId == ownerId && !collection.IsDeleted,
            cancellationToken);
    }

    public Task<PlaceCollection?> FindOwnIncludingDeletedAsync(
        Guid collectionId, Guid ownerId, CancellationToken cancellationToken)
    {
        return db.Collections.FirstOrDefaultAsync(
            collection => collection.Id == collectionId && collection.OwnerId == ownerId,
            cancellationToken);
    }

    public async Task<IReadOnlyList<PlaceCollection>> GetPersonalAsync(
        Guid ownerId, CancellationToken cancellationToken)
    {
        return await db.Collections.AsNoTracking()
            .Where(collection => collection.OwnerId == ownerId && !collection.IsDeleted)
            .OrderBy(collection => collection.Name)
            .ThenBy(collection => collection.Id)
            .ToArrayAsync(cancellationToken);
    }

    public void Add(PlaceCollection collection)
    {
        db.Collections.Add(collection);
    }

    public async Task<IReadOnlyList<PlaceCollection>> GetOfficialAsync(
        IReadOnlyCollection<Guid>? collectionIds, CancellationToken cancellationToken)
    {
        var query = db.Collections.Where(collection =>
            collection.OwnerId == SystemUsers.UnderEkatId && collection.IsPublic && !collection.IsDeleted);

        if (collectionIds != null)
            query = query.Where(collection => collectionIds.Contains(collection.Id));

        return await query.OrderBy(collection => collection.Name).ThenBy(collection => collection.Id)
            .ToArrayAsync(cancellationToken);
    }

    private sealed record SavedCollectionWriteResult(bool IsAvailable, bool SavedNonempty);
}
