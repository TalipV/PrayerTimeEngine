using System.Text.Json;
using System.Text.Json.Serialization;

namespace PrayerTimeEngine.Core.Domain.PlaceManagement.Services.LocationIQ.DTOs;

/// <summary>The city around a point with its border.</summary>
public class LocationIQOutlineResponseDTO
{
    [JsonPropertyName("display_name")]
    public string? DisplayName { get; set; }

    /// <summary>GeoJSON geometry of the border: a Polygon or a MultiPolygon, for small places a Point.</summary>
    [JsonPropertyName("geojson")]
    public JsonElement? GeoJson { get; set; }
}
