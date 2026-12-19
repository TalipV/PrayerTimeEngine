using System.Text.Json.Serialization;

namespace PrayerTimeEngine.Core.Domain.PlaceManagement.Services.PlaceApi.DTOs;

/// <summary>
/// A place as the place API returns it, already in the shape of <c>BasicPlaceInfo</c>: missing
/// district, post code and street are empty texts; a missing city, state or country is null.
/// The coordinates are texts so that no digit is lost on the way.
/// </summary>
public class PlaceApiPlaceDTO
{
    [JsonPropertyName("externalId")]
    public required string ExternalID { get; set; }

    [JsonPropertyName("latitude")]
    public required string Latitude { get; set; }

    [JsonPropertyName("longitude")]
    public required string Longitude { get; set; }

    [JsonPropertyName("languageCode")]
    public required string LanguageCode { get; set; }

    [JsonPropertyName("country")]
    public string? Country { get; set; }

    [JsonPropertyName("state")]
    public string? State { get; set; }

    [JsonPropertyName("city")]
    public string? City { get; set; }

    [JsonPropertyName("cityDistrict")]
    public required string CityDistrict { get; set; }

    [JsonPropertyName("postCode")]
    public required string PostCode { get; set; }

    [JsonPropertyName("street")]
    public required string Street { get; set; }
}
