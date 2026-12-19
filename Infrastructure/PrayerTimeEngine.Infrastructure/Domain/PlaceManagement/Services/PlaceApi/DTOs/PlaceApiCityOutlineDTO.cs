using System.Text.Json;
using System.Text.Json.Serialization;

namespace PrayerTimeEngine.Core.Domain.PlaceManagement.Services.PlaceApi.DTOs;

/// <summary>The city around a point with its border.</summary>
public class PlaceApiCityOutlineDTO
{
    [JsonPropertyName("displayName")]
    public string? DisplayName { get; set; }

    /// <summary>GeoJSON geometry of the border: a Polygon or a MultiPolygon, for small places a Point.</summary>
    [JsonPropertyName("geoJson")]
    public JsonElement? GeoJson { get; set; }
}
