using System.Security.Cryptography;
using UnderEkat.Api.Application;

namespace UnderEkat.Api.Infrastructure;

internal static class PhotoFile
{
    public const int MaxBytes = IPlacePhotoService.MaxPhotoBytes;
    public const int MaxSide = 4096;
    public const int MaxPixels = 16_000_000;
    private const int BufferSize = 64 * 1024;
    private static readonly IPhotoFormat[] Formats = [new PngPhotoFormat(), new JpegPhotoFormat()];

    /// <summary>
    /// Читает фото частями (чтобы не загружать файл целиком в память)
    /// Проверяет формат и размер, считает хеш и при наличии временного пути записывает туда файл
    /// </summary>
    public static async Task<(string Hash, string ContentType, string Extension)> InspectAsync(
        Stream source, string? temporaryPath, CancellationToken cancellationToken)
    {
        await using var target = temporaryPath is null ? null : new FileStream(
            temporaryPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, BufferSize, useAsync: true);

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[BufferSize];
        var total = 0;
        int read;
        while ((read = await source.ReadAsync(buffer.AsMemory(), cancellationToken)) > 0)
        {
            total += read;
            if (total > MaxBytes)
                throw new InvalidDataException("Фото должно занимать не более 10 МиБ");

            hash.AppendData(buffer.AsSpan(0, read));
            if (target is not null)
                await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }

        if (total < 8)
            throw new InvalidDataException("Не удалось прочитать изображение");

        var image = target ?? source;
        image.Position = 0;
        var signature = new byte[8];
        await image.ReadExactlyAsync(signature, cancellationToken);
        var format = Formats.FirstOrDefault(candidate => candidate.Matches(signature));
        if (format is null)
            throw new InvalidDataException("Поддерживаются только фотографии JPEG и PNG");

        (int Width, int Height) dimensions;
        try
        {
            dimensions = format.ReadDimensions(image);
        }
        catch (EndOfStreamException exception)
        {
            throw new InvalidDataException("Не удалось прочитать изображение", exception);
        }

        if (dimensions.Width < 1 || dimensions.Height < 1 || dimensions.Width > MaxSide || dimensions.Height > MaxSide
            || (long)dimensions.Width * dimensions.Height > MaxPixels)
            throw new InvalidDataException("Сторона фото должна быть не больше 4096 пикселей, всего не больше 16 млн пикселей");

        return (Convert.ToHexString(hash.GetHashAndReset()), format.ContentType, format.Extension);
    }
}
