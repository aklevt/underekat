using System.Buffers.Binary;

namespace UnderEkat.Api.Infrastructure;

/// <summary>
/// Проверяет формат PNG и читает размеры из первого блока IHDR
/// </summary>
internal sealed class PngPhotoFormat : IPhotoFormat
{
    private static readonly byte[] Signature = [137, 80, 78, 71, 13, 10, 26, 10];

    public string ContentType => "image/png";

    public string Extension => ".png";

    public bool Matches(ReadOnlySpan<byte> signature)
    {
        return signature.SequenceEqual(Signature);
    }

    /// <summary>
    /// Читает ширину и высоту из первого блока PNG (IHDR)
    /// Проверяет длины блоков, наличие данных изображения (IDAT) и конец файла (IEND)
    /// </summary>
    public (int Width, int Height) ReadDimensions(Stream image)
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
}
