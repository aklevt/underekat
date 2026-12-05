using System.ComponentModel.DataAnnotations;

namespace UnderEkat.Api.Contracts;

public class CreatePersonalPlaceRequest : CreatePlaceRequest
{
    [Required]
    public Guid? CollectionId { get; init; }
}
