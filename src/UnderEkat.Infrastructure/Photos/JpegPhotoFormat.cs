using System.Buffers.Binary;

namespace UnderEkat.Api.Infrastructure;

/// <summary>
/// Проверяет формат JPEG и читает размеры из блока SOF
/// </summary>
internal sealed class JpegPhotoFormat : IPhotoFormat
{
    public string ContentType => "image/jpeg";

    public string Extension => ".jpg";

    public bool Matches(ReadOnlySpan<byte> signature)
    {
        return signature[0] == 255 && signature[1] == 216 && signature[2] == 255;
    }

    /// <summary>
    /// Проверяет маркер конца JPEG, читает размеры из SOF и ищет начало данных SOS
    /// SOF (ширина и высота) / SOS (начало данных) / EOI (конец файла)
    /// </summary>
    public (int Width, int Height) ReadDimensions(Stream image)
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
