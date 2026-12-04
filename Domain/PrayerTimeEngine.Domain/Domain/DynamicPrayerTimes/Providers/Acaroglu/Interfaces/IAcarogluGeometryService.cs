using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Models;

namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Interfaces;

/// <summary>
/// Determines what the calculation after Acaroğlu needs to know about the city of a place
/// (dissertation, section 4.2.2): its outermost coordinates, the highest elevation within its border
/// and the lowest elevation within the distance to the visible horizon around that highest point.
/// </summary>
public interface IAcarogluGeometryService
{
    /// <summary>
    /// Never fails because of a missing outline or missing elevations: what could not be determined
    /// is replaced by the single point of the place respectively by a height of zero, and the result
    /// says so.
    /// </summary>
    Task<AcarogluCityOutline> GetCityOutlineAsync(BasicPlaceInfo place, CancellationToken cancellationToken);
}
