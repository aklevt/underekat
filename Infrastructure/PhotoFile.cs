using System.Buffers.Binary;
using System.Security.Cryptography;
using UnderEkat.Api.Application;

namespace UnderEkat.Api.Infrastructure;

internal static class PhotoFile
{
    public const int MaxBytes = IPlacePhotoService.MaxPhotoBytes;
    public const int MaxSide = 4096;
    public const int MaxPixels = 16_000_000;
    private const int BufferSize = 64 * 1024;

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
        var isPng = signature.AsSpan().SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var isJpeg = signature[0] == 255 && signature[1] == 216 && signature[2] == 255;
        if (!isJpeg && !isPng)
            throw new InvalidDataException("Поддерживаются только фотографии JPEG и PNG");

        (int Width, int Height) dimensions;
        try
        {
            dimensions = isPng ? ReadPngDimensions(image) : ReadJpegDimensions(image);
        }
        catch (EndOfStreamException exception)
        {
            throw new InvalidDataException("Не удалось прочитать изображение", exception);
        }

        if (dimensions.Width < 1 || dimensions.Height < 1 || dimensions.Width > MaxSide || dimensions.Height > MaxSide
            || (long)dimensions.Width * dimensions.Height > MaxPixels)
            throw new InvalidDataException("Сторона фото должна быть не больше 4096 пикселей, всего не больше 16 млн пикселей");

        return (Convert.ToHexString(hash.GetHashAndReset()), isPng ? "image/png" : "image/jpeg",
            isPng ? ".png" : ".jpg");
    }

    /// <summary>
    /// Читает ширину и высоту из первого блока PNG (IHDR)
    /// Проверяет длины блоков, наличие данных изображения (IDAT) и конец файла (IEND)
    /// </summary>
    private static (int Width, int Height) ReadPngDimensions(Stream image)
    {
        Span<byte> header = stackalloc byte[8];
        image.ReadExactly(header);
        if (BinaryPrimitives.ReadUInt32BigEndian(header) != 13 || !header[4..].SequenceEqual("IHDR"u8))
            throw new InvalidDataException("Неверный заголовок PNG");

        Span<byte> dimensions = stackalloc byte[8];
        image.ReadExactly(dimensions);
        image.Seek(9, SeekOrigin.Current);

        var hasData = false;
        while (image.Position < image.Length)
        {
            image.ReadExactly(header);
            var length = BinaryPrimitives.ReadUInt32BigEndian(header);
            if (length + 4L > image.Length - image.Position)
                break;

            image.Seek(length + 4L, SeekOrigin.Current);
            if (header[4..].SequenceEqual("IDAT"u8) && length > 0)
                hasData = true;
            if (header[4..].SequenceEqual("IEND"u8))
            {
                if (hasData && length == 0 && image.Position == image.Length)
                    return (BinaryPrimitives.ReadInt32BigEndian(dimensions), BinaryPrimitives.ReadInt32BigEndian(dimensions[4..]));

                break;
            }
        }

        throw new InvalidDataException("Повреждена структура PNG");
    }

    /// <summary>
    /// Проверяет маркер конца JPEG, читает размеры из SOF и ищет начало данных SOS
    /// SOF (ширина и высота) / SOS (начало данных) / EOI (конец файла)
    /// </summary>
    private static (int Width, int Height) ReadJpegDimensions(Stream image)
    {
        image.Seek(-2, SeekOrigin.End);
        if (image.ReadByte() != 255 || image.ReadByte() != 217)
            throw new InvalidDataException("Не найден конец JPEG");

        image.Position = 2;
        Span<byte> size = stackalloc byte[2];
        Span<byte> frame = stackalloc byte[6];
        var dimensions = (Width: 0, Height: 0);
        while (image.ReadByte() == 255)
        {
            int marker;
            do
            {
                marker = image.ReadByte();
            } while (marker == 255);

            if (marker <= 0 || marker == 217)
                break;

            image.ReadExactly(size);
            var length = BinaryPrimitives.ReadUInt16BigEndian(size);
            var next = image.Position + length - 2;
            if (length < 2 || next > image.Length - 2)
                break;

            if (marker == 218 && length >= 6 && dimensions.Width > 0 && next < image.Length - 2)
                return dimensions;

            if (marker is >= 192 and <= 207 and not (196 or 200 or 204) && length >= 11)
            {
                image.ReadExactly(frame);
                var components = frame[5];
                if (components < 1 || length != 8 + 3 * components)
                    break;
                dimensions = (BinaryPrimitives.ReadUInt16BigEndian(frame[3..]), BinaryPrimitives.ReadUInt16BigEndian(frame[1..]));
            }

            image.Position = next;
        }

        throw new InvalidDataException("Повреждена структура JPEG");
    }
}
