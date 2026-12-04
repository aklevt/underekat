using UnderEkat.Api.Domain.Enums;

namespace UnderEkat.Api.Contracts;

public record UpdateOfficialPlaceRequest(
    string? Name,
    string? Description,
    string? Address,
    double? Latitude,
    double? Longitude,
    PlaceAccess? Access,
    GuardStatus? Guard,
    string[]? Tags);
