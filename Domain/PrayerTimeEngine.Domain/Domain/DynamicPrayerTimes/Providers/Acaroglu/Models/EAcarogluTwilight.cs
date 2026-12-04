namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;

/// <summary>
/// The twilight whose disappearance ends the evening prayer and begins the night prayer.
/// </summary>
public enum EAcarogluTwilight
{
    /// <summary>The red twilight (al-shafaq al-aḥmar): al-ʿishāʾ al-awwal of the dissertation.</summary>
    Ahmar = 0,

    /// <summary>The white twilight (al-shafaq al-abyaḍ): al-ʿishāʾ al-thānī of the dissertation.</summary>
    Abyad = 1,
}
