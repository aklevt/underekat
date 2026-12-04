using System.ComponentModel.DataAnnotations;
using UnderEkat.Api.Domain.Enums;

namespace UnderEkat.Api.Contracts;

public class CreateOfficialPlaceRequest
{
    [Required]
    public string Name { get; init; } = "";

    [Required]
    public double? Latitude { get; init; }

    [Required]
    public double? Longitude { get; init; }

    [Required, MinLength(1)]
    public Guid[] CollectionIds { get; init; } = [];

    public string Description { get; init; } = "";
    public string Address { get; init; } = "";
    public PlaceAccess Access { get; init; } = PlaceAccess.Unknown;
    public GuardStatus Guard { get; init; } = GuardStatus.Unknown;
    public string[]? Tags { get; init; }
}
