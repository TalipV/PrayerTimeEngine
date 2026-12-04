namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes;

public enum EDynamicPrayerTimeProviderType
{
    None = 0,
    Muwaqqit = 5,
    Fazilet = 10,
    Semerkand = 15,
    //AlAdhan = 20,
    Waqti = 25,

    /// <summary>Calculated locally after Harun Acaroğlu's dissertation, without a web service.</summary>
    Acaroglu = 30,
}
