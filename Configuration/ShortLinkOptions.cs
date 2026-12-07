namespace UnderEkat.Api.Configuration;

/// <summary>
/// Переопределение целевого адреса короткой ссылки для конкретного ключа
/// </summary>
public sealed class ShortLinkOverride
{
    public string TargetUrl { get; init; } = "/";
    public string? Source { get; init; }
}