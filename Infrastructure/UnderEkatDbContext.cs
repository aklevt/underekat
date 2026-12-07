using Microsoft.EntityFrameworkCore;
using UnderEkat.Api.Application;
using UnderEkat.Api.Domain.Entities;
using UnderEkat.Api.Domain.Enums;

namespace UnderEkat.Api.Infrastructure;

/// <summary>
/// Контекст EF Core для чтения и сохранения данных приложения в базе
/// Места хранятся в places, подборки в collections, связи между ними в collection_places
/// </summary>
public class UnderEkatDbContext : DbContext
{
    public const string UniqueLoginIndexName = "IX_users_normalized_login";
    public const string UniquePhotoIndexName = "IX_place_photos_place_id_content_hash";

    public DbSet<Place> Places => Set<Place>();
    public DbSet<Collection> Collections => Set<Collection>();
    public DbSet<User> Users => Set<User>();
    public DbSet<UserSession> Sessions => Set<UserSession>();
    public DbSet<PlacePhoto> PlacePhotos => Set<PlacePhoto>();
    public DbSet<SavedCollection> SavedCollections => Set<SavedCollection>();
    public DbSet<Feedback> Feedbacks => Set<Feedback>();
    public DbSet<FavoritePlace> FavoritePlaces => Set<FavoritePlace>();
    public DbSet<PlaceCheck> PlaceChecks => Set<PlaceCheck>();
    internal DbSet<ProductEvent> ProductEvents => Set<ProductEvent>();

    /// <summary>
    /// Блокирует запись подборки до конца транзакции
    /// Если одновременно открыть доступ по ссылке и добавить свою метку, один запрос дождется другого
    /// Так метка будет опубликована и доступна тем, кто откроет подборку по ссылке
    /// </summary>
    internal Task LockCollectionAsync(Guid id, Guid ownerId, CancellationToken cancellationToken)
    {
        return Database.ExecuteSqlInterpolatedAsync(
            $"SELECT id FROM collections WHERE id = {id} AND owner_id = {ownerId} FOR UPDATE", cancellationToken);
    }

    public UnderEkatDbContext(DbContextOptions<UnderEkatDbContext> options)
        : base(options)
    {
    }

    /// <summary>
    /// Выбирает опубликованные метки, которые авторы не удалили
    /// </summary>
    internal IQueryable<Place> PublishedPlaces()
    {
        return Places.Where(place => place.IsPublished && !place.IsDeleted);
    }

    /// <summary>
    /// Считает актуальность по оценкам для переданных мест, места без оценок в результат не входят
    /// </summary>
    internal async Task<Dictionary<Guid, PlaceFreshness>> GetFreshnessAsync(
        Guid[] placeIds, CancellationToken cancellationToken = default)
    {
        var checks = await PlaceChecks.AsNoTracking()
            .Where(check => placeIds.Contains(check.PlaceId)).ToListAsync(cancellationToken);

        return checks.GroupBy(check => check.PlaceId).ToDictionary(group => group.Key, group =>
        {
            var last = group.MaxBy(check => check.CheckedAt)!;
            return new PlaceFreshness(last.CheckedAt, last.Ok, group.Count(check => check.Ok));
        });
    }

    /// <summary>
    /// Проверяет доступ по ссылке и сохраняет подборку
    /// </summary>
    internal async Task<(bool IsAvailable, bool SavedNonempty)> TrySaveCollectionAsync(
        Guid userId, Guid collectionId, CancellationToken cancellationToken)
    {
        // Повторное сохранение доступной подборки возвращает успех без создания дубля
        var result = await Database.SqlQueryRaw<SavedCollectionWriteResult>("""
            WITH available_collection AS (
                SELECT c.id, EXISTS (
                    SELECT 1 FROM collection_places cp JOIN places p ON p.id = cp.place_id
                    WHERE cp.collection_id = c.id AND NOT p.is_deleted AND p.is_published
                ) AS has_places
                FROM collections c
                WHERE c.id = {0} AND c.owner_id <> {1} AND c.is_public AND NOT c.is_deleted
                FOR SHARE
            ),
            saved AS (
                INSERT INTO saved_collections (user_id, collection_id)
                SELECT {1}, id FROM available_collection
                ON CONFLICT (user_id, collection_id) DO NOTHING
                RETURNING 1
            )
            SELECT EXISTS (SELECT 1 FROM available_collection) AS "IsAvailable",
                   EXISTS (SELECT 1 FROM saved) AND EXISTS (
                       SELECT 1 FROM available_collection WHERE has_places
                   ) AS "SavedNonempty"
            """, collectionId, userId).ToListAsync(cancellationToken);

        var write = result.Single();
        return (write.IsAvailable, write.SavedNonempty);
    }

    private sealed record SavedCollectionWriteResult(bool IsAvailable, bool SavedNonempty);

    /// <summary>
    /// Вызывается EF Core для настройки таблиц мест, подборок и связей между ними
    /// </summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ConfigurePlaces(modelBuilder);
        ConfigureCollections(modelBuilder);
        ConfigureUsers(modelBuilder);
        ConfigureSessions(modelBuilder);
        ConfigurePlacePhotos(modelBuilder);
        ConfigureSavedCollections(modelBuilder);
        ConfigureFeedback(modelBuilder);
        ConfigureFavoritePlaces(modelBuilder);
        ConfigurePlaceChecks(modelBuilder);
        ConfigureProductEvents(modelBuilder);
    }

    /// <summary>
    /// Задает структуру таблицы пользователей
    /// </summary>
    private static void ConfigureUsers(ModelBuilder modelBuilder)
    {
        var user = modelBuilder.Entity<User>();

        user.ToTable("users");
        user.HasKey(u => u.Id);
        user.Property(u => u.Id).HasColumnName("id").ValueGeneratedNever();
        user.Property(u => u.Login).HasColumnName("login").HasMaxLength(30).IsRequired();
        user.Property(u => u.NormalizedLogin).HasColumnName("normalized_login").HasMaxLength(30).IsRequired();
        user.Property(u => u.PasswordHash).HasColumnName("password_hash").IsRequired();
        user.Property(u => u.Role).HasColumnName("role").HasConversion<string>().HasMaxLength(16).HasDefaultValue(UserRole.User);
        user.Property(u => u.CreatedAt).HasColumnName("created_at");
        user.HasIndex(u => u.NormalizedLogin).IsUnique().HasDatabaseName(UniqueLoginIndexName);
    }

    private static void ConfigurePlacePhotos(ModelBuilder modelBuilder)
    {
        var photo = modelBuilder.Entity<PlacePhoto>();
        photo.ToTable("place_photos");
        photo.HasKey(p => p.Id);
        photo.Property(p => p.Id).HasColumnName("id").ValueGeneratedNever();
        photo.Property(p => p.PlaceId).HasColumnName("place_id");
        photo.Property(p => p.StorageKey).HasColumnName("storage_key").HasMaxLength(100);
        photo.Property(p => p.ContentHash).HasColumnName("content_hash").HasMaxLength(64);
        photo.Property(p => p.ContentType).HasColumnName("content_type").HasMaxLength(16);
        photo.Property(p => p.UploadedById).HasColumnName("uploaded_by_id");
        photo.Property(p => p.CreatedAt).HasColumnName("created_at");
        photo.HasIndex(p => new { p.PlaceId, p.ContentHash }).IsUnique().HasDatabaseName(UniquePhotoIndexName);
        photo.HasOne<Place>().WithMany().HasForeignKey(p => p.PlaceId).OnDelete(DeleteBehavior.Restrict);
        photo.HasOne<User>().WithMany().HasForeignKey(p => p.UploadedById).OnDelete(DeleteBehavior.SetNull);
    }

    private static void ConfigureSavedCollections(ModelBuilder modelBuilder)
    {
        var saved = modelBuilder.Entity<SavedCollection>();
        saved.ToTable("saved_collections");
        saved.HasKey(s => new { s.UserId, s.CollectionId });
        saved.Property(s => s.UserId).HasColumnName("user_id");
        saved.Property(s => s.CollectionId).HasColumnName("collection_id");
        saved.HasOne<User>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
        saved.HasOne<Collection>().WithMany().HasForeignKey(s => s.CollectionId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureFeedback(ModelBuilder modelBuilder)
    {
        var feedback = modelBuilder.Entity<Feedback>();
        feedback.ToTable("feedback");
        feedback.HasKey(f => f.Id);
        feedback.Property(f => f.Id).HasColumnName("id").ValueGeneratedNever();
        feedback.Property(f => f.UserId).HasColumnName("user_id");
        feedback.Property(f => f.Text).HasColumnName("text").HasMaxLength(Feedback.MaxTextLength).IsRequired();
        feedback.Property(f => f.CreatedAt).HasColumnName("created_at");
        feedback.HasOne<User>().WithMany().HasForeignKey(f => f.UserId).OnDelete(DeleteBehavior.SetNull);
    }

    private static void ConfigureFavoritePlaces(ModelBuilder modelBuilder)
    {
        var favorite = modelBuilder.Entity<FavoritePlace>();
        favorite.ToTable("favorite_places");
        favorite.HasKey(f => new { f.UserId, f.PlaceId });
        favorite.Property(f => f.UserId).HasColumnName("user_id");
        favorite.Property(f => f.PlaceId).HasColumnName("place_id");
        favorite.HasOne<User>().WithMany().HasForeignKey(f => f.UserId).OnDelete(DeleteBehavior.Cascade);
        favorite.HasOne<Place>().WithMany().HasForeignKey(f => f.PlaceId).OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigurePlaceChecks(ModelBuilder modelBuilder)
    {
        var check = modelBuilder.Entity<PlaceCheck>();
        check.ToTable("place_checks");
        check.HasKey(c => new { c.PlaceId, c.UserId });
        check.Property(c => c.PlaceId).HasColumnName("place_id");
        check.Property(c => c.UserId).HasColumnName("user_id");
        check.Property(c => c.Ok).HasColumnName("ok");
        check.Property(c => c.CheckedAt).HasColumnName("checked_at");
        check.HasOne<Place>().WithMany().HasForeignKey(c => c.PlaceId).OnDelete(DeleteBehavior.Cascade);
        check.HasOne<User>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureProductEvents(ModelBuilder modelBuilder)
    {
        var productEvent = modelBuilder.Entity<ProductEvent>();
        productEvent.ToTable("product_events");
        productEvent.HasKey(e => e.Id);
        productEvent.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
        productEvent.Property(e => e.VisitorId).HasColumnName("visitor_id");
        productEvent.Property(e => e.VisitId).HasColumnName("visit_id");
        productEvent.Property(e => e.UserId).HasColumnName("user_id");
        productEvent.Property(e => e.Name).HasColumnName("name").HasMaxLength(40).IsRequired();
        productEvent.Property(e => e.Payload).HasColumnName("payload").HasColumnType("jsonb").IsRequired();
        productEvent.Property(e => e.OccurredAt).HasColumnName("occurred_at");
        productEvent.Property(e => e.RecordedAt).HasColumnName("recorded_at");
        productEvent.HasIndex(e => new { e.VisitorId, e.OccurredAt });
        productEvent.HasIndex(e => e.OccurredAt);
    }

    /// <summary>
    /// Задает структуру таблицы сессий и связь с пользователем
    /// </summary>
    private static void ConfigureSessions(ModelBuilder modelBuilder)
    {
        var session = modelBuilder.Entity<UserSession>();

        session.ToTable("sessions");
        session.HasKey(s => s.Id);
        session.Property(s => s.Id).HasColumnName("id").ValueGeneratedNever();
        session.Property(s => s.UserId).HasColumnName("user_id");
        session.Property(s => s.TokenHash).HasColumnName("token_hash").IsRequired();
        session.Property(s => s.CreatedAt).HasColumnName("created_at");
        session.Property(s => s.ExpiresAt).HasColumnName("expires_at");
        session.Property(s => s.TerminatedAt).HasColumnName("terminated_at");
        session.HasIndex(s => s.TokenHash).IsUnique();
        session.HasOne<User>().WithMany().HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }

    /// <summary>
    /// Описывает соответствие свойств Place столбцам таблицы places
    /// Location хранится в столбцах latitude и longitude той же строки
    /// </summary>
    private static void ConfigurePlaces(ModelBuilder modelBuilder)
    {
        var place = modelBuilder.Entity<Place>();

        place.ToTable("places");
        place.HasKey(p => p.Id);
        place.Property(x => x.IsPublished).HasColumnName("is_published").HasDefaultValue(false);
        place.Property(p => p.Id).HasColumnName("id").ValueGeneratedNever();
        place.Property(p => p.AuthorId).HasColumnName("author_id");
        place.Property(p => p.CreatedAt).HasColumnName("created_at");
        place.Property(p => p.Name).HasColumnName("name").HasMaxLength(65);
        place.Property(p => p.Description).HasColumnName("description").HasMaxLength(1000);
        place.Property(p => p.Address).HasColumnName("address");
        place.Property(p => p.Access).HasColumnName("access");
        place.Property(p => p.Guard).HasColumnName("guard");
        place.Property(p => p.Tags).HasColumnName("tags").HasColumnType("text[]");
        place.Property(p => p.IsDeleted).HasColumnName("is_deleted");

        place.OwnsOne(p => p.Location, location =>
        {
            location.Property(c => c.Latitude).HasColumnName("latitude");
            location.Property(c => c.Longitude).HasColumnName("longitude");
        });
        place.Navigation(p => p.Location).IsRequired();
    }

    /// <summary>
    /// Описывает хранение Collection в collections, а списка PlaceLinks в collection_places
    /// Изменения связей сохраняются в БД при вызове SaveChanges
    /// Удаление связи из списка исключает место из подборки, но не удаляет само место
    /// </summary>
    private static void ConfigureCollections(ModelBuilder modelBuilder)
    {
        var collection = modelBuilder.Entity<Collection>();

        collection.ToTable("collections");
        collection.HasKey(c => c.Id);
        collection.Property(x => x.IsFeatured).HasColumnName("is_featured").HasDefaultValue(false);
        collection.Property(c => c.Id).HasColumnName("id").ValueGeneratedNever();
        collection.Property(c => c.OwnerId).HasColumnName("owner_id");
        collection.Property(c => c.Name).HasColumnName("name").HasMaxLength(55);
        collection.Property(c => c.Description).HasColumnName("description").HasMaxLength(200);
        collection.Property(c => c.Icon).HasColumnName("icon").HasMaxLength(16);
        collection.Property(c => c.Tint).HasColumnName("tint").HasMaxLength(7);
        collection.Property(c => c.IsPublic).HasColumnName("is_public");
        collection.Property(c => c.IsDeleted).HasColumnName("is_deleted");

        // PlaceIds вычисляется из PlaceLinks и не хранится отдельным столбцом
        collection.Ignore(c => c.PlaceIds);

        // Связь многие ко многим (место может входить в несколько подборок, подборка содержит несколько мест)
        collection.OwnsMany(c => c.PlaceLinks, link =>
        {
            link.ToTable("collection_places");
            link.WithOwner().HasForeignKey(l => l.CollectionId);

            // Каждая пара id подборки и места уникальна (составной первичный ключ) 
            // Запрещает повторное добавление одного места в подборку, но не запрещает добавление одного места в разные подборки
            link.HasKey(l => new { l.CollectionId, l.PlaceId });

            link.Property(l => l.CollectionId).HasColumnName("collection_id").ValueGeneratedNever();
            link.Property(l => l.PlaceId).HasColumnName("place_id").ValueGeneratedNever();
            link.HasOne<Place>().WithMany().HasForeignKey(l => l.PlaceId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        collection.Navigation(c => c.PlaceLinks).HasField("placeLinks");
    }
}
