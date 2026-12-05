using System.ComponentModel.DataAnnotations;

namespace UnderEkat.Api.Contracts;

public record ChangeCollectionVisibilityRequest([Required] bool? IsPublic);
