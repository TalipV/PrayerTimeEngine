using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Management;
using PrayerTimeEngine.Core.Infrastructure;

namespace PrayerTimeEngine.Api.Hosting;

public static class ServerVersion
{
    /// <summary>Differs as soon as the code of any ring differs, without anybody having to remember to raise a number.</summary>
    public static string Current { get; } = string.Concat(
        new[] { typeof(ETimeType), typeof(DerivedTimeService), typeof(InfrastructureServiceCollectionExtensions), typeof(Program) }
            .Select(type => type.Assembly.ManifestModule.ModuleVersionId.ToString("N")[..8]));
}
