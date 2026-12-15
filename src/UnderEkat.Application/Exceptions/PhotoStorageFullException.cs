namespace UnderEkat.Api.Application.Exceptions;

/// <summary>
/// На диске недостаточно места для сохранения фото
/// </summary>
public class PhotoStorageFullException() : IOException("Недостаточно места для загрузки фото")
{
}
