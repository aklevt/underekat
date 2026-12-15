using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;
using UnderEkat.Api.Application;
using UnderEkat.Api.Application.Exceptions;
using UnderEkat.Api.Domain.Entities;

namespace UnderEkat.Api.Infrastructure;

/// <summary>
/// Хранит фото в каталоге приложения и связывает их с местами в PostgreSQL
/// </summary>
public class PlacePhotoService(UnderEkatDbContext db, IConfiguration configuration, ILogger<PlacePhotoService> logger)
    : IPlacePhotoService
{
    private static readonly SemaphoreSlim photoWriteLock = new(1, 1);
    private readonly string root = Path.TrimEndingDirectorySeparator(
        Path.GetFullPath(configuration["Photos:Root"] ?? "artifacts/photos"));
    private readonly long minimumFreeBytes = Math.Max(0, configuration.GetValue<int>("Photos:MinFreeSpaceMiB")) * 1024L * 1024;
    private readonly bool requireMount = configuration.GetValue<bool>("Photos:RequireMount");

    public async Task<Place?> FindPlaceAsync(Guid placeId, CancellationToken cancellationToken)
    {
        return await db.Places.AsNoTracking().SingleOrDefaultAsync(place => place.Id == placeId && !place.IsDeleted,
            cancellationToken);
    }

    public Task<bool> IsPlacePublishedAsync(Guid placeId, CancellationToken cancellationToken)
    {
        return db.Places.AnyAsync(
            place => place.Id == placeId && place.IsPublished && !place.IsDeleted, cancellationToken);
    }

    public Task<PlacePhoto[]> ListAsync(Guid placeId, CancellationToken cancellationToken)
    {
        return db.PlacePhotos.AsNoTracking().Where(photo => photo.PlaceId == placeId)
            .OrderBy(photo => photo.CreatedAt).ThenBy(photo => photo.Id).ToArrayAsync(cancellationToken);
    }

    public Task<PlacePhoto?> FindAsync(Guid placeId, Guid photoId, CancellationToken cancellationToken)
    {
        return db.PlacePhotos.AsNoTracking().SingleOrDefaultAsync(
            photo => photo.PlaceId == placeId && photo.Id == photoId, cancellationToken);
    }

    public Stream OpenRead(PlacePhoto photo)
    {
        EnsureStorageMounted();
        return new FileStream(GetPath(photo), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete,
            bufferSize: 65536, useAsync: true);
    }

    private string GetPath(PlacePhoto photo) => Path.Combine(root, photo.StorageKey);

    /// <summary>
    /// Проверяет точку монтирования по таблице Linux до обращения к каталогу фото
    /// </summary>
    internal void EnsureStorageMounted()
    {
        if (requireMount && (!OperatingSystem.IsLinux() || !DriveInfo.GetDrives().Any(drive => drive.Name == root)))
            throw new IOException("Хранилище фото недоступно");
    }

    /// <summary>
    /// Проверяет файл и дубликаты одним способом для API и пакетного импорта
    /// При предпросмотре читает локальный файл без записи на диск и в БД
    /// </summary>
    public async Task<(PlacePhoto Photo, bool Added)> SaveAsync(
        Place place, Stream source, Guid? uploadedById, bool dryRun, CancellationToken cancellationToken)
    {
        if (place.IsDeleted || (uploadedById is null && place.AuthorId != SystemUsers.UnderEkatId))
            throw new InvalidDataException("Фото нельзя импортировать для этого места");

        if (!dryRun)
            EnsureStorageMounted();

        var photoId = Guid.NewGuid();
        var temporaryPath = dryRun ? null : Path.Combine(root, ".staging", photoId.ToString("N"));

        try
        {
            var file = temporaryPath is null
                ? await PhotoFile.InspectAsync(source, null, cancellationToken)
                : await WriteTemporaryPhotoAsync(source, temporaryPath, cancellationToken);
            var duplicate = await FindByHashAsync(place.Id, file.Hash, cancellationToken);
            if (duplicate is not null)
                return (duplicate, false);

            var photo = new PlacePhoto
            {
                Id = photoId,
                PlaceId = place.Id,
                StorageKey = Path.Combine(place.Id.ToString(), $"{photoId}{file.Extension}"),
                ContentHash = file.Hash,
                ContentType = file.ContentType,
                UploadedById = uploadedById,
                CreatedAt = DateTime.UtcNow
            };

            if (dryRun)
                return (photo, true);

            var path = GetPath(photo);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Move(temporaryPath!, path);
            db.PlacePhotos.Add(photo);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception)
            {
                if (exception.InnerException is not PostgresException postgres)
                    throw;

                TryDelete(path);
                if (postgres.SqlState != PostgresErrorCodes.UniqueViolation
                    || postgres.ConstraintName != UnderEkatDbContext.UniquePhotoIndexName)
                    throw;

                duplicate = await FindByHashAsync(place.Id, file.Hash, cancellationToken);
                if (duplicate is null)
                    throw;

                return (duplicate, false);
            }
            finally
            {
                db.Entry(photo).State = EntityState.Detached;
            }

            return (photo, true);
        }
        finally
        {
            if (temporaryPath is not null)
                TryDelete(temporaryPath);
        }
    }

    /// <summary>
    /// Проверяет свободное место и записывает временное фото по одному файлу за раз
    /// </summary>
    private async Task<(string Hash, string ContentType, string Extension)> WriteTemporaryPhotoAsync(
        Stream source, string temporaryPath, CancellationToken cancellationToken)
    {
        await photoWriteLock.WaitAsync(cancellationToken);
        try
        {
            EnsureStorageMounted();
            var staging = Directory.CreateDirectory(Path.GetDirectoryName(temporaryPath)!);
            var freeBytes = new DriveInfo(staging.FullName).AvailableFreeSpace;
            if (freeBytes < minimumFreeBytes + PhotoFile.MaxBytes)
                throw new PhotoStorageFullException();

            return await PhotoFile.InspectAsync(source, temporaryPath, cancellationToken);
        }
        finally
        {
            photoWriteLock.Release();
        }
    }

    public async Task DeleteAsync(PlacePhoto photo, CancellationToken cancellationToken)
    {
        if (requireMount)
        {
            EnsureStorageMounted();
            _ = new DriveInfo(root).AvailableFreeSpace;
        }

        var deleted = await db.PlacePhotos.Where(item => item.Id == photo.Id).ExecuteDeleteAsync(cancellationToken);
        if (deleted > 0)
            TryDelete(GetPath(photo));
    }

    private Task<PlacePhoto?> FindByHashAsync(Guid placeId, string hash, CancellationToken cancellationToken)
    {
        return db.PlacePhotos.AsNoTracking().SingleOrDefaultAsync(
            photo => photo.PlaceId == placeId && photo.ContentHash == hash, cancellationToken);
    }

    private void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "Не удалось удалить файл фото {FileName}", Path.GetFileName(path));
        }
    }
}
