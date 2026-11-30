namespace UnderEkat.Api.Contracts;

/// <summary>
/// Название тега и количество публичных мест с этим тегом
/// </summary>
public record TagSuggestionResponse(string Name, int Count);
