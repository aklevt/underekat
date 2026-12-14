using UnderEkat.Api.Application;

namespace UnderEkat.Api.Infrastructure;

public class PlacePhotoImporter(IPlacePhotoService photos)
{
    /// <summary>
    /// Импортирует фото из локальных подкаталогов, названных по UUID места
    /// </summary>
    public async Task<int> ImportAsync(string directory, bool dryRun, CancellationToken cancellationToken)
    {
        var added = 0;
        var duplicates = 0;
        var errors = 0;
        var seen = new HashSet<(Guid PlaceId, string Hash)>();
        foreach (var folder in Directory.EnumerateDirectories(directory))
        {
            var folderName = Path.GetFileName(folder);
            if (!Guid.TryParseExact(folderName, "D", out var placeId) || File.GetAttributes(folder).HasFlag(FileAttributes.ReparsePoint))
            {
                Console.Error.WriteLine($"Недопустимый каталог {folderName}");
                errors++;
                continue;
            }

            var place = await photos.FindPlaceAsync(placeId, cancellationToken);
            if (place is null || place.AuthorId != Domain.Entities.SystemUsers.UnderEkatId)
            {
                Console.Error.WriteLine($"Официальная метка {placeId} не найдена");
                errors++;
                continue;
            }

            foreach (var path in Directory.EnumerateFiles(folder))
            {
                try
                {
                    if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                        throw new InvalidDataException("Ссылки на файлы не поддерживаются");

                    await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
                        bufferSize: 65536, useAsync: true);
                    var result = await photos.SaveAsync(place, file, null, dryRun, cancellationToken);
                    if (result.Added && (!dryRun || seen.Add((placeId, result.Photo.ContentHash))))
                    {
                        Console.WriteLine($"+ {placeId}/{Path.GetFileName(path)}");
                        added++;
                    }
                    else
                    {
                        duplicates++;
                    }
                }
                catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
                {
                    Console.Error.WriteLine($"{placeId}/{Path.GetFileName(path)}: {exception.Message}");
                    errors++;
                }
            }
        }

        Console.WriteLine(dryRun ? $"К добавлению фото: {added}" : $"Добавлено фото: {added}");
        Console.WriteLine($"Дубликатов: {duplicates}");
        Console.WriteLine($"Ошибок: {errors}");
        return errors;
    }
}
