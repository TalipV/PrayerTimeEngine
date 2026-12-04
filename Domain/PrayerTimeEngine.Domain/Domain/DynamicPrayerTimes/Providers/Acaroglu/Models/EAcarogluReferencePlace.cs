namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;

/// <summary>
/// What counts as "the nearest place" (aqrab al-bilād) whose times are the reference for an artificial
/// time. The place is always on the meridian of the own place; only its latitude differs.
/// </summary>
/// <remarks>
/// Only <see cref="FirstThirdOfNightAllYear"/> is the dissertation's own proposal. It states that the
/// jurists give no precise definition of a regular night; the other values are readings this app
/// offers in addition (docs/acaroglu/decisions.md, D-018).
/// </remarks>
public enum EAcarogluReferencePlace
{
    /// <summary>
    /// The nearest latitude at which the twilight disappears early enough before the end of the first
    /// third of the night on every day of the year (dissertation, section 6.1.2): 45° respectively
    /// 42.5° in the dissertation, 40° 8′ 22.42″ respectively 37° 48′ 24.52″ after the author's corrections.
    /// </summary>
    FirstThirdOfNightAllYear = 0,

    /// <summary>
    /// The nearest latitude at which the twilight disappears on every night of the year, however late.
    /// </summary>
    TwilightDisappearsAllYear = 1,

    /// <summary>
    /// The literally nearest latitude: the one at which the twilight just disappears in the night in
    /// question. It changes from day to day.
    /// </summary>
    TwilightDisappearsThatNight = 2,

    /// <summary>
    /// A latitude chosen by the user.
    /// </summary>
    CustomLatitude = 3,
}
