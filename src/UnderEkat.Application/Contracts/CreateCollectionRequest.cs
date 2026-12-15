using System.ComponentModel.DataAnnotations;

namespace UnderEkat.Api.Contracts;

public record CreateCollectionRequest([Required] string Name);
