using MvvmHelpers;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Interfaces;
using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Domain;
using PrayerTimeEngine.Core.Domain.ProfileManagement.Models.Entities;
using PrayerTimeEngine.Presentation.Pages.Settings.SettingsContent;
using PrayerTimeEngine.Presentation.Services.Navigation;
using PrayerTimeEngine.Presentation.Services.SettingsContentPageFactory;

namespace PrayerTimeEngine.Presentation.Pages.Settings.SettingsHandler;

/// <summary>
/// Dummy class for <see cref="INavigationService"/>.
/// </summary>
public abstract class CustomBaseViewModel : BaseViewModel
{
    public abstract void Initialize(params object[] parameter);
}

public partial class SettingsHandlerPageViewModel(
        SettingsContentPageFactory settingsContentPageFactory,
        TimeTypeAttributeService timeTypeAttributeService,
        IAcarogluAccessService acarogluAccessService
    ) : CustomBaseViewModel
{
    public event Action Initialized = delegate { };

    #region fields

    #endregion fields

    #region properties

    public List<SettingsContentPage> SettingsContentPages = [];

    /// <summary>The section the page configures, e.g. Fajr. Shown as the page title.</summary>
    public ETimeSection Section { get; private set => SetProperty(ref field, value); }

    public string ProfileName { get; private set => SetProperty(ref field, value); } = string.Empty;

    #endregion properties

    #region public methods

    public override void Initialize(params object[] parameter)
    {
        if (parameter.Length != 2)
        {
            throw new ArgumentException($"{nameof(parameter)} does not contain exactly two values");
        }

        if (parameter[0] is not DynamicProfile profile)
        {
            throw new ArgumentException($"{nameof(parameter)}[0] is not a {nameof(Profile)}");
        }

        if (parameter[1] is not ETimeSection section)
        {
            throw new ArgumentException($"{nameof(parameter)}[1] is not an {nameof(ETimeSection)}");
        }

        Section = section;
        ProfileName = profile.Name;

        // times that only a locked provider knows get no tab
        foreach (ETimeType timeType in timeTypeAttributeService.SectionToTimeTypes[section]
            .Intersect(timeTypeAttributeService.ConfigurableTypes)
            .Where(x => acarogluAccessService.IsAvailable(x, timeTypeAttributeService)))
        {
            SettingsContentPage settingsContentPage = settingsContentPageFactory.Create();
            var tabViewModel = settingsContentPage.BindingContext as SettingsContentPageViewModel;
            tabViewModel.Initialize(profile, timeType);
            SettingsContentPages.Add(settingsContentPage);
        }

        Initialized.Invoke();
    }

    #endregion public methods
}
