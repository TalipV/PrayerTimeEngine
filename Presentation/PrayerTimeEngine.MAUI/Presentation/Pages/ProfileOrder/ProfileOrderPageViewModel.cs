using System.Collections.ObjectModel;
using Microsoft.Extensions.Logging;
using PrayerTimeEngine.Core.Domain.ProfileManagement.Interfaces;
using PrayerTimeEngine.Core.Domain.ProfileManagement.Models.Entities;
using PrayerTimeEngine.Presentation.Localization;
using PrayerTimeEngine.Presentation.Pages.Settings.SettingsHandler;
using PrayerTimeEngine.Presentation.Services;
using PropertyChanged;

namespace PrayerTimeEngine.Presentation.Pages.ProfileOrder;

/// <summary>One row of the profile list: the name and what kind of profile it is.</summary>
public class ProfileOrderItem(int profileID, string name, string kindText)
{
    public int ProfileID { get; } = profileID;
    public string Name { get; } = name;
    public string KindText { get; } = kindText;
}

/// <summary>
/// All profiles as a list whose order can be changed by dragging. Every change is stored at once,
/// then the given callback lets the main page take over the new order.
/// </summary>
[AddINotifyPropertyChangedInterface]
public class ProfileOrderPageViewModel(
        IProfileService profileService,
        ToastMessageService toastMessageService,
        ILogger<ProfileOrderPageViewModel> logger
    ) : CustomBaseViewModel
{
    private Func<Task>? _onOrderChanged;

    public ObservableCollection<ProfileOrderItem> Profiles { get; } = [];

    /// <param name="parameter">Optionally a <see cref="Func{Task}"/> that is called after the order was stored.</param>
    public override void Initialize(params object[] parameter)
    {
        _onOrderChanged = parameter.OfType<Func<Task>>().FirstOrDefault();
    }

    public async Task LoadAsync()
    {
        try
        {
            List<Profile> profiles = await profileService.GetProfiles(cancellationToken: default);

            Profiles.Clear();
            foreach (Profile profile in profiles)
            {
                Profiles.Add(new ProfileOrderItem(profile.ID, profile.Name, GetKindText(profile)));
            }
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Error while loading the profiles for reordering");
            toastMessageService.ShowError(ProblemMessages.Describe(exception));
        }
    }

    /// <summary>Stores the order as it is shown now.</summary>
    public async Task SaveOrderAsync()
    {
        try
        {
            List<int> orderedProfileIDs = [.. Profiles.Select(x => x.ProfileID)];
            await profileService.ChangeProfileOrder(orderedProfileIDs, cancellationToken: default);

            if (_onOrderChanged is not null)
            {
                await _onOrderChanged();
            }
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Error while saving the profile order");
            toastMessageService.ShowError(ProblemMessages.Describe(exception));
        }
    }

    private static string GetKindText(Profile profile)
    {
        return profile switch
        {
            MosqueProfile mosqueProfile => $"{AppResources.ProfileOrder_KindMosque} ({mosqueProfile.MosqueProviderType})",
            DynamicProfile => AppResources.ProfileOrder_KindDynamic,
            _ => string.Empty,
        };
    }
}
