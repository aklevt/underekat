namespace UnderEkat.Api.Infrastructure;

/// <summary>
/// Разбор одного формата изображения
/// </summary>
internal interface IPhotoFormat
{
    string ContentType { get; }

    /// <summary>
    /// Расширение файла (.jpg/.png)
    /// </summary>
    string Extension { get; }

    /// <summary>
    /// Проверяет, подходит ли формат по первым байтам файла (сигнатуре)
    /// </summary>
    bool Matches(ReadOnlySpan<byte> signature);

    /// <summary>
    /// Проверяет структуру изображения и возвращает его размеры в пикселях
    /// </summary>
    (int Width, int Height) ReadDimensions(Stream image);
}
