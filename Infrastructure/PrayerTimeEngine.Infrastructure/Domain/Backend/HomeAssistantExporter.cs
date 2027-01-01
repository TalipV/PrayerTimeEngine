using System.Globalization;
using System.Text;
using System.Text.Json;
using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Data.JsonSerialization;
using PrayerTimeEngine.Core.Domain.ApiAccess;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Interfaces;
using PrayerTimeEngine.Core.Domain.ProfileManagement.Interfaces;
using PrayerTimeEngine.Core.Domain.ProfileManagement.Models.Entities;

namespace PrayerTimeEngine.Core.Domain.Backend;

internal sealed class HomeAssistantExporter(
        IProfileService profileService,
        IAcarogluAccessService acarogluAccessService,
        TimeTypeAttributeService timeTypeAttributeService,
        string backendBaseUrl
    ) : IHomeAssistantExporter
{
    public string CreateConfiguration(DynamicProfile profile, Func<ETimeType, string> getName)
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

        IEnumerable<ETimeType> timeTypes = providerSettings.Concat(derivedSettings).Select(x => x.TimeType)
            .Concat(timeTypeAttributeService.SimpleTypes.Except(timeTypeAttributeService.ConfigurableSimpleTypes))
            .Order();

        // every 15 minutes, so the times of a new day are there soon after midnight; the server has them stored
        StringBuilder yaml = new();
        yaml.Append(CultureInfo.InvariantCulture, $"""
            rest:
              - resource: {new Uri(new Uri(backendBaseUrl), "v1/prayer-times/profile")}
                method: POST
                scan_interval: 900
                timeout: 60
                headers:
                  X-App-Key: {IHomeAssistantExporter.TokenPlaceholder}
                  Content-Type: application/json
                payload: '{body.Replace("'", "''", StringComparison.Ordinal)}'
                sensor:

            """);

        foreach (ETimeType timeType in timeTypes)
        {
            yaml.Append(CultureInfo.InvariantCulture, $$$"""
                      - name: '{{{getName(timeType).Replace("'", "''", StringComparison.Ordinal)}}}'
                        unique_id: prayer_time_{{{profile.ID}}}_{{{timeType}}}
                        device_class: timestamp
                        value_template: "{{ value_json.times.{{{timeType}}} | default(none) }}"

                """);
        }

        return yaml.Replace("\r\n", "\n").ToString();
    }
}
