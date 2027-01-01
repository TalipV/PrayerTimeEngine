using System.Text.Json;
using PrayerTimeEngine.Core.Data.JsonSerialization;
using PrayerTimeEngine.Core.Domain.ApiAccess;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Interfaces;
using PrayerTimeEngine.Core.Domain.ProfileManagement.Interfaces;
using PrayerTimeEngine.Core.Domain.ProfileManagement.Models.Entities;

namespace PrayerTimeEngine.Core.Domain.Backend;

internal sealed class ProfileRequestExporter(
        IProfileService profileService,
        IAcarogluAccessService acarogluAccessService,
        TimeTypeAttributeService timeTypeAttributeService,
        string backendBaseUrl
    ) : IProfileRequestExporter
{
    public (Uri Address, string Body) CreateRequest(DynamicProfile profile)
    {
        // the same settings DynamicPrayerTimeProviderManager uses
        List<GenericSettingConfiguration> providerSettings =
            [.. profileService.GetActiveComplexTimeConfigs(profile).Where(x => acarogluAccessService.IsAvailable(x.Source))];
        List<GenericSettingConfiguration> derivedSettings =
            [.. timeTypeAttributeService.ConfigurableSimpleTypes.Select(x => profileService.GetTimeConfig(profile, x)).Where(x => x is { IsTimeShown: true })];

        string body = JsonSerializer.Serialize(
            new BackendProfileTimesRequestDTO(
                profileService.GetDateTimeZone(profile).Id,
                [.. providerSettings.Select(x => x.Source).Distinct().Select(x => profileService.GetLocationConfig(profile, x)).Where(x => x is not null)],
                [.. providerSettings, .. derivedSettings]),
            RefitJsonContext.Default.BackendProfileTimesRequestDTO);

        return (new Uri(new Uri(backendBaseUrl), "v1/prayer-times/profile"), body);
    }
}
