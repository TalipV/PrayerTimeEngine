using System.Text.Json.Serialization;
using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Muwaqqit.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Waqti.Models;

namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;

[JsonDerivedType(typeof(GenericSettingConfiguration), typeDiscriminator: "GenericConfig")]
[JsonDerivedType(typeof(MuwaqqitDegreeCalculationConfiguration), typeDiscriminator: "MuwaqqitDegreeConfig")]
[JsonDerivedType(typeof(WaqtiCalculationConfiguration), typeDiscriminator: "WaqtiConfig")]
[JsonDerivedType(typeof(AcarogluCalculationConfiguration), typeDiscriminator: "AcarogluConfig")]
public class GenericSettingConfiguration
{
    public required ETimeType TimeType { get; init; }
    public virtual EDynamicPrayerTimeProviderType Source { get; init; } = EDynamicPrayerTimeProviderType.None;
    public int MinuteAdjustment { get; set; } = 0;
    public bool IsTimeShown { get; set; } = true;

    #region System.Object overrides

    public override bool Equals(object obj)
    {
        if (obj is not GenericSettingConfiguration otherSettingConfig)
        {
            return false;
        }

        return TimeType == otherSettingConfig.TimeType
            && Source == otherSettingConfig.Source
            && MinuteAdjustment == otherSettingConfig.MinuteAdjustment
            && IsTimeShown == otherSettingConfig.IsTimeShown;
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(TimeType, Source, MinuteAdjustment, IsTimeShown);
    }

    public override string ToString()
    {
        return $"{TimeType}, {Source}, {MinuteAdjustment} min, Shown: {IsTimeShown}";
    }

    #endregion System.Object overrides
}
