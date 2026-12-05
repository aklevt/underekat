using System.ComponentModel.DataAnnotations;

namespace UnderEkat.Api.Contracts;

public class CreateOfficialPlaceRequest : CreatePlaceRequest
{
    [Required, MinLength(1)]
    public Guid[] CollectionIds { get; init; } = [];
}
