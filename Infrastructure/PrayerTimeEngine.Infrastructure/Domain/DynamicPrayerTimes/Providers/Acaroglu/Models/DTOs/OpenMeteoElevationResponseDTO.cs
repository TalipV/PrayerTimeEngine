using System.Text.Json.Serialization;

namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models.DTOs;

public class OpenMeteoElevationResponseDTO
{
    /// <summary>Elevations in metres above sea level, in the order of the requested coordinates.</summary>
    [JsonPropertyName("elevation")]
    public List<double>? Elevation { get; set; }
}
