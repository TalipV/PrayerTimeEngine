using System.Text.Json.Serialization;

namespace PrayerTimeEngine.Core.Domain.PlaceManagement.Services.PlaceApi.DTOs;

public class PlaceApiTimezoneDTO
{
    [JsonPropertyName("name")]
    public required string Name { get; set; }

    [JsonPropertyName("shortName")]
    public required string ShortName { get; set; }

    [JsonPropertyName("utcOffsetSeconds")]
    public required int UtcOffsetSeconds { get; set; }
}
