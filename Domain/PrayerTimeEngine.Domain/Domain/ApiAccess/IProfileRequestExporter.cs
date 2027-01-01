using PrayerTimeEngine.Core.Domain.ProfileManagement.Models.Entities;

namespace PrayerTimeEngine.Core.Domain.ApiAccess;

/// <summary>Lets any other program ask the API for the same times the app shows.</summary>
public interface IProfileRequestExporter
{
    /// <summary>The address to post to and the JSON body with the settings and the place of the profile. Without the access token.</summary>
    (Uri Address, string Body) CreateRequest(DynamicProfile profile);
}
