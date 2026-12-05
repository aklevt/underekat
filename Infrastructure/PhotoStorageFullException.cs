namespace UnderEkat.Api.Infrastructure;

internal sealed class PhotoStorageFullException() : IOException("Недостаточно места для загрузки фото")
{
}
