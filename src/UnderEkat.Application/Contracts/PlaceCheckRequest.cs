using System.ComponentModel.DataAnnotations;

namespace UnderEkat.Api.Contracts;

public record PlaceCheckRequest([Required] bool? Ok);
