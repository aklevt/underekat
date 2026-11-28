using Microsoft.EntityFrameworkCore;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Infrastructure;

/// <summary>
/// Контекст EF Core для чтения и сохранения данных приложения в базе
/// Места хранятся в places, подборки в collections, связи между ними в collection_places
/// </summary>
public class UnderEkatDbContext : DbContext
{
    public const string UniqueLoginIndexName = "IX_users_normalized_login";

    public DbSet<Place> Places => Set<Place>();
    public DbSet<Collection> Collections => Set<Collection>();
    public DbSet<User> Users => Set<User>();
    public DbSet<UserSession> Sessions => Set<UserSession>();

    public UnderEkatDbContext(DbContextOptions<UnderEkatDbContext> options)
        : base(options)
    {
    }

    /// <summary>
    /// Вызывается EF Core для настройки таблиц мест, подборок и связей между ними
    /// </summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ConfigurePlaces(modelBuilder);
        ConfigureCollections(modelBuilder);
        ConfigureUsers(modelBuilder);
        ConfigureSessions(modelBuilder);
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
        user.Property(u => u.CreatedAt).HasColumnName("created_at");
        user.HasIndex(u => u.NormalizedLogin).IsUnique().HasDatabaseName(UniqueLoginIndexName);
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
        place.Property(p => p.Id).HasColumnName("id").ValueGeneratedNever();
        place.Property(p => p.AuthorId).HasColumnName("author_id");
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
        collection.Property(c => c.Id).HasColumnName("id").ValueGeneratedNever();
        collection.Property(c => c.OwnerId).HasColumnName("owner_id");
        collection.Property(c => c.Name).HasColumnName("name").HasMaxLength(55);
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