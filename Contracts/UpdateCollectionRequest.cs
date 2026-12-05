using System.ComponentModel.DataAnnotations;

namespace UnderEkat.Api.Contracts;

public record UpdateCollectionRequest(
    [Required] string Name,
    string? Description,
    string? Icon,
    string? Tint,
    bool? IsPublic,
    Guid[]? PlaceIds);
