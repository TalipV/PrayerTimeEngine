using MvvmHelpers;
using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Domain;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Interfaces;
using PrayerTimeEngine.Core.Domain.ProfileManagement.Interfaces;
using PrayerTimeEngine.Core.Domain.ProfileManagement.Models.Entities;
using PrayerTimeEngine.Presentation.Pages.Settings.SettingsContent.Custom;

namespace PrayerTimeEngine.Presentation.Pages.Settings.SettingsContent;

public class SettingsContentPageViewModel(
        IProfileService profileService,
        TimeTypeAttributeService timeTypeAttributeService,
        IAcarogluAccessService acarogluAccessService,
        IBrowser browser
    ) : ObservableObject
{
    #region static fields

    public static readonly IReadOnlyCollection<double> FAJR_ISHA_SELECTABLE_DEGREES = [
            -12.0, -12.5, -13.0, -13.5, -14.0,
            -14.5, -15.0, -15.5, -16.0, -16.5,
            -17.0, -17.5, -18.0, -18.5, -19.0,
            -19.5, -20.0
        ];

    public static readonly IReadOnlyCollection<double> MODERATE_SELECTABLE_DEGREES_NEGATIVE = [
            -3.5, -4.0, -4.5, -5.0, -5.5, -6.0,
            -6.5, -7.0, -7.5, -8.0, -8.5, -9.0,
            -9.5, -10.0
        ];

    public static readonly IReadOnlyCollection<double> ISHTIBAK_SELECTABLE_DEGREES = [
            -9.0, -9.5, -10.0, -10.5, -11.0
        ];

    public static readonly IReadOnlyCollection<double> MODERATE_SELECTABLE_DEGREES_POSITIVE = [
            ..MODERATE_SELECTABLE_DEGREES_NEGATIVE.Select(Math.Abs)
        ];

    #endregion static fields

    public event Action OnInitializeCustomUI_EventTrigger = delegate { };
    public event Action OnViewModelInitialize_EventTrigger = delegate { };

    #region fields

    private bool _isInitialized = false;
    private bool _hasHiddenConfiguration;

    #endregion fields

    #region properties

    public string TabTitle { get; set => SetProperty(ref field, value); }
    public ETimeType TimeType { get; set => SetProperty(ref field, value); }

    public List<CalculationSourceOption> CalculationSourceOptions { get; set => SetProperty(ref field, value); } = [];

    /// <summary>The option of the chosen calculation source; null when the chosen source is not offered.</summary>
    public CalculationSourceOption? SelectedCalculationSourceOption { get; private set => SetProperty(ref field, value); }
    public EDynamicPrayerTimeProviderType SelectedDynamicPrayerTimeProvider
    {
        get;
        set => SetProperty(ref field, value, onChanged: OnSelectedDynamicPrayerTimeProviderChanged);
    }

    public List<int> MinuteAdjustments { get; set => SetProperty(ref field, value); }
    public int SelectedMinuteAdjustment { get; set => SetProperty(ref field, value); }

    public bool IsTimeShown { get; set => SetProperty(ref field, value); }
    public bool IsTimeShownCheckBoxVisible { get; set => SetProperty(ref field, value); }

    public bool ShowMinuteAdjustmentPicker { get; set => SetProperty(ref field, value); }
    public bool ShowDynamicPrayerTimeProviderPicker { get; set => SetProperty(ref field, value); }

    public ISettingConfigurationViewModel CustomSettingConfigurationViewModel { get; set => SetProperty(ref field, value); }

    public DynamicProfile Profile { get; set => SetProperty(ref field, value); }

    #endregion properties

    #region public methods

    public void Initialize(DynamicProfile profile, ETimeType timeType)
    {
        TabTitle = $"{timeType}";
        TimeType = timeType;
        ShowDynamicPrayerTimeProviderPicker = !timeTypeAttributeService.ConfigurableSimpleTypes.Contains(timeType);
        IsTimeShownCheckBoxVisible = !timeTypeAttributeService.NotHideableTypes.Contains(timeType);

        CalculationSourceOptions = CreateCalculationSourceOptions();
        MinuteAdjustments = GetMinuteAdjustmentSource();

        Profile = profile;
        GenericSettingConfiguration calculationConfiguration =
            profileService.GetTimeConfig(Profile, TimeType)
            ?? new GenericSettingConfiguration { TimeType = TimeType };

        // A time that is configured with a provider which is not offered on this device is shown as
        // not configured. Its stored configuration is kept unless the user chooses something else.
        _hasHiddenConfiguration = !acarogluAccessService.IsAvailable(calculationConfiguration.Source);
        if (_hasHiddenConfiguration)
        {
            calculationConfiguration = new GenericSettingConfiguration { TimeType = TimeType, IsTimeShown = calculationConfiguration.IsTimeShown };
        }

        IsTimeShown = !IsTimeShownCheckBoxVisible || calculationConfiguration.IsTimeShown;
        SelectedDynamicPrayerTimeProvider = calculationConfiguration.Source;
        SelectedMinuteAdjustment = calculationConfiguration.MinuteAdjustment;
        _isInitialized = true;

        OnSelectedDynamicPrayerTimeProviderChanged();
        CustomSettingConfigurationViewModel?.AssignSettingValues(calculationConfiguration);
        OnViewModelInitialize_EventTrigger();
    }

    public void OnSelectedDynamicPrayerTimeProviderChanged()
    {
        foreach (CalculationSourceOption option in CalculationSourceOptions)
        {
            option.IsSelected = option.Source == SelectedDynamicPrayerTimeProvider;
        }

        SelectedCalculationSourceOption = CalculationSourceOptions.FirstOrDefault(x => x.IsSelected);

        if (!_isInitialized)
        {
            return;
        }

        if (SelectedDynamicPrayerTimeProvider == EDynamicPrayerTimeProviderType.Muwaqqit
            && timeTypeAttributeService.DegreeTypes.Contains(TimeType))
        {
            CustomSettingConfigurationViewModel = new MuwaqqitDegreeSettingConfigurationViewModel(TimeType);
        }
        else if (SelectedDynamicPrayerTimeProvider == EDynamicPrayerTimeProviderType.Waqti)
        {
            CustomSettingConfigurationViewModel = new WaqtiMethodSettingConfigurationViewModel(TimeType);
        }
        else if (SelectedDynamicPrayerTimeProvider == EDynamicPrayerTimeProviderType.Acaroglu)
        {
            CustomSettingConfigurationViewModel = new AcarogluSettingConfigurationViewModel(TimeType);
        }
        else
        {
            CustomSettingConfigurationViewModel = null;
        }

        OnInitializeCustomUI_EventTrigger.Invoke();
    }

    public Task OnDisappearing()
    {
        if (_hasHiddenConfiguration && SelectedDynamicPrayerTimeProvider == EDynamicPrayerTimeProviderType.None)
        {
            return Task.CompletedTask;
        }

        GenericSettingConfiguration settings = GetCurrentCalculationConfiguration();
        return profileService.UpdateTimeConfig(Profile, TimeType, settings, default);
    }

    #endregion public methods

    #region private methods

    private GenericSettingConfiguration GetCurrentCalculationConfiguration()
    {
        if (CustomSettingConfigurationViewModel is not null)
        {
            return CustomSettingConfigurationViewModel.BuildSetting(SelectedMinuteAdjustment, IsTimeShown);
        }

        return GetGeneralCalculationConfiguration();
    }

    private GenericSettingConfiguration GetGeneralCalculationConfiguration()
    {
        return
            new GenericSettingConfiguration
            {
                TimeType = TimeType,
                MinuteAdjustment = SelectedMinuteAdjustment,
                Source = SelectedDynamicPrayerTimeProvider,
                IsTimeShown = IsTimeShown
            };
    }

    private List<CalculationSourceOption> CreateCalculationSourceOptions()
    {
        if (!timeTypeAttributeService.TimeTypeCompatibleSources.TryGetValue(TimeType, out IReadOnlyList<EDynamicPrayerTimeProviderType> dynamicPrayerTimeProviders))
        {
            return [];
        }

        // a provider that is locked on this device is not offered
        return [.. dynamicPrayerTimeProviders.Where(acarogluAccessService.IsAvailable).Select(CreateCalculationSourceOption)];
    }

    private CalculationSourceOption CreateCalculationSourceOption(EDynamicPrayerTimeProviderType source)
    {
        (string Text, Uri Url)? website = CalculationSourceWebsites.Get(source);

        return new CalculationSourceOption
        {
            Source = source,
            Name = source.ToString(),
            WebsiteText = website?.Text,
            SelectCommand = new Command(() => SelectedDynamicPrayerTimeProvider = source),
            OpenWebsiteCommand = new Command(async () =>
            {
                if (website is not null)
                {
                    await browser.OpenAsync(website.Value.Url);
                }
            })
        };
    }

    private List<int> GetMinuteAdjustmentSource()
    {
        if (TimeType == ETimeType.DuhaEnd)
        {
            return [.. Enumerable.Range(-40, 35)];
        }
        else if (TimeType == ETimeType.MaghribSufficientTime)
        {
            return [15, 20, 25, 30, 35];
        }
        else
        {
            return [.. Enumerable.Range(start: -30, count: 46)];
        }
    }

    #endregion private methods
}
