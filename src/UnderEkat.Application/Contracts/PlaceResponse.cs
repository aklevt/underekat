using UnderEkat.Api.Domain.Enums;

namespace UnderEkat.Api.Contracts;

/// <summary>
/// Данные места в ответе API
/// </summary>
public class PlaceResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Address { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public PlaceAccess Access { get; set; }
    public GuardStatus Guard { get; set; }
    public string[] Tags { get; set; } = [];
    public bool IsPublished { get; set; }
    public bool IsOfficial { get; set; }
    public DateTime? CreatedAt { get; set; }
    public DateTime? LastCheckedAt { get; set; }
    public bool? LastCheckOk { get; set; }
    public int ConfirmationCount { get; set; }
}
