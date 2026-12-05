namespace UnderEkat.Api.Contracts;

/// <summary>
/// Название тега и количество меток с главной с этим тегом
/// </summary>
public record TagSuggestionResponse(string Name, int Count);
