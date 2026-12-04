namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;

/// <summary>
/// Outline and heights of the city around a place, as far as they could be determined.
/// </summary>
/// <param name="Geometry">Outermost coordinates and heights; a single point without heights in the worst case.</param>
/// <param name="HasOutline">The outline of the city was found.</param>
/// <param name="HasElevations">The elevations were determined.</param>
public sealed record AcarogluCityOutline(AcarogluCityGeometry Geometry, bool HasOutline, bool HasElevations);
