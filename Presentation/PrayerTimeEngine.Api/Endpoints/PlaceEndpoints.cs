using System.Globalization;
using System.Text.RegularExpressions;
using PrayerTimeEngine.Api.Hosting;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Services.PlaceApi;

namespace PrayerTimeEngine.Api.Endpoints;

/// <summary>
/// The place look ups of the app. Answered by <see cref="IPlaceApiService"/>, which on
/// the server asks LocationIQ directly.
/// </summary>
public static partial class PlaceEndpoints
{
    public const string SearchCachePolicy = "places-search";
    public const string ReverseCachePolicy = "places-reverse";
    public const string TimezoneCachePolicy = "timezone";

    private const int MaxSearchTermLength = 200;

    public static bool IsPlaceLookup(PathString path)
    {
        return path.StartsWithSegments("/v1/places") || path.StartsWithSegments("/v1/timezone") || path.StartsWithSegments("/v1/city-outline");
    }

    public static void MapPlaceEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/v1/places/search", async (string? q, string? lang, IPlaceApiService placeApi, CancellationToken cancellationToken) =>
            Results.Ok(await placeApi.SearchPlacesAsync(ReadSearchTerm(q), ReadLanguage(lang), cancellationToken).ConfigureAwait(false)))
            .CacheOutput(SearchCachePolicy);

        app.MapGet("/v1/places/reverse", async (string? lat, string? lon, string? osmId, string? lang, IPlaceApiService placeApi, CancellationToken cancellationToken) =>
            Results.Ok(await placeApi.GetSpecificPlaceAsync(
                ReadCoordinate(lat, "lat"), ReadCoordinate(lon, "lon"), ReadOsmID(osmId), ReadLanguage(lang), cancellationToken).ConfigureAwait(false)))
            .CacheOutput(ReverseCachePolicy);

        app.MapGet("/v1/timezone", async (string? lat, string? lon, IPlaceApiService placeApi, CancellationToken cancellationToken) =>
            Results.Ok(await placeApi.GetTimezoneAsync(ReadCoordinate(lat, "lat"), ReadCoordinate(lon, "lon"), cancellationToken).ConfigureAwait(false)))
            .CacheOutput(TimezoneCachePolicy);

        app.MapGet("/v1/city-outline", async (string? lat, string? lon, IPlaceApiService placeApi, CancellationToken cancellationToken) =>
            Results.Ok(await placeApi.GetCityOutlineAsync(ReadCoordinate(lat, "lat"), ReadCoordinate(lon, "lon"), cancellationToken).ConfigureAwait(false)));
    }

    /// <summary>Trimmed, inner spaces collapsed and lower case, so equal searches share one cache entry.</summary>
    internal static string ReadSearchTerm(string? searchTerm)
    {
        string normalized = WhitespaceRegex().Replace(Required(searchTerm, "q").Trim(), " ").ToLowerInvariant();
        return normalized.Length <= MaxSearchTermLength
            ? normalized
            : throw new BadRequestException("Parameter 'q' is too long");
    }

    internal static string ReadLanguage(string? language)
    {
        string normalized = Required(language, "lang").Trim().ToLowerInvariant();
        return LanguageRegex().IsMatch(normalized)
            ? normalized
            : throw new BadRequestException("Parameter 'lang' is invalid");
    }

    internal static decimal ReadCoordinate(string? coordinate, string name)
    {
        string value = Required(coordinate, name).Trim();
        return CoordinateRegex().IsMatch(value) && decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal result)
            ? result
            : throw new BadRequestException($"Parameter '{name}' is invalid");
    }

    private static string ReadOsmID(string? osmID)
    {
        string value = Required(osmID, "osmId").Trim();
        return OsmIDRegex().IsMatch(value)
            ? value
            : throw new BadRequestException("Parameter 'osmId' is invalid");
    }

    private static string Required(string? value, string name)
    {
        return string.IsNullOrWhiteSpace(value)
            ? throw new BadRequestException($"Parameter '{name}' is missing")
            : value;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"^[a-z]{2,3}(-[a-z]{2})?$")]
    private static partial Regex LanguageRegex();

    [GeneratedRegex(@"^-?\d{1,3}(\.\d{1,20})?$")]
    private static partial Regex CoordinateRegex();

    [GeneratedRegex(@"^\d{1,20}$")]
    private static partial Regex OsmIDRegex();
}
