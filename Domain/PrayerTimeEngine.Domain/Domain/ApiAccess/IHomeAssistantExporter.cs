using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Domain.ProfileManagement.Models.Entities;

namespace PrayerTimeEngine.Core.Domain.ApiAccess;

/// <summary>Lets Home Assistant ask the API for the same times the app shows.</summary>
public interface IHomeAssistantExporter
{
    /// <summary>Stands in the text where the user has to put an access token.</summary>
    const string TokenPlaceholder = "YOUR_TOKEN";

    /// <summary>
    /// A block for Home Assistant's configuration.yaml: one request with the settings and the place of
    /// the profile, and a sensor for every time the profile shows. Without the access token.
    /// </summary>
    string CreateConfiguration(DynamicProfile profile, Func<ETimeType, string> getName);
}
