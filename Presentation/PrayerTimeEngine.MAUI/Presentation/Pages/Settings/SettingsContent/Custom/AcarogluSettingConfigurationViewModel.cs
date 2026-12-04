using System.Globalization;
using MvvmHelpers;
using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Services;
using PrayerTimeEngine.Presentation.Localization;

namespace PrayerTimeEngine.Presentation.Pages.Settings.SettingsContent.Custom;

/// <summary>
/// Settings of a time that is calculated locally after the dissertation of Harun Acaroğlu: the
/// shadow length (beginning of the afternoon prayer), the twilight (beginning of the night
/// prayer), the altitude of the sun (the one time the dissertation has no phenomenon for), the
/// version of the algorithm, the extreme time within the place and the method for times that do
/// not occur at high latitudes.
/// </summary>
public class AcarogluSettingConfigurationViewModel : ObservableObject, ISettingConfigurationViewModel
{
    public AcarogluSettingConfigurationViewModel(ETimeType timeType)
    {
        TimeType = timeType;
        SelectedTwilight = TwilightItemsSource[0];
        SelectedVersion = VersionItemsSource[0];
        SelectedHighLatitudeMethod = HighLatitudeMethodItemsSource[0];
        SelectedReferencePlace = ReferencePlaceItemsSource[0];
        SelectedDegree = GetDegreeOption(AcarogluCalculationConfiguration.DefaultDegree);

        // Two options, the earliest and the latest time. The one the dissertation chooses for this
        // time is marked as the default and stands for "as in the dissertation"; shadow length and
        // twilight do not matter here, both afternoon and both night phenomena are latest times.
        _isLatestInDissertation =
            AcarogluDynamicPrayerTimeProvider.GetPhenomenon(timeType) is not (EAcarogluTime phenomenon, _)
            || AcarogluExtremeTimes.IsLatestInDissertation(phenomenon);

        ExtremeTimeItemsSource =
        [
            _isLatestInDissertation
                ? new(EAcarogluExtremeTime.Earliest, AppResources.ExtremeTime_Earliest)
                : new(EAcarogluExtremeTime.AsInDissertation, MarkAsDefault(AppResources.ExtremeTime_Earliest)),
            _isLatestInDissertation
                ? new(EAcarogluExtremeTime.AsInDissertation, MarkAsDefault(AppResources.ExtremeTime_Latest))
                : new(EAcarogluExtremeTime.Latest, AppResources.ExtremeTime_Latest),
        ];
        SelectedExtremeTime = GetExtremeTimeOption(EAcarogluExtremeTime.AsInDissertation);
    }

    private readonly bool _isLatestInDissertation;

    private static string MarkAsDefault(string name)
    {
        return string.Format(CultureInfo.CurrentCulture, AppResources.ExtremeTime_DefaultMark, name);
    }

    /// <summary>
    /// The option that shows a stored value. A stored "earliest" or "latest" that is the
    /// dissertation's own choice for this time is the same as "as in the dissertation".
    /// </summary>
    private Option<EAcarogluExtremeTime> GetExtremeTimeOption(EAcarogluExtremeTime extremeTime)
    {
        EAcarogluExtremeTime ofDissertation = _isLatestInDissertation ? EAcarogluExtremeTime.Latest : EAcarogluExtremeTime.Earliest;
        EAcarogluExtremeTime shown = extremeTime == ofDissertation ? EAcarogluExtremeTime.AsInDissertation : extremeTime;

        return ExtremeTimeItemsSource.First(x => x.Value == shown);
    }

    /// <summary>An item of a picker: the value and the text it is shown with.</summary>
    public sealed record Option<T>(T Value, string Name)
    {
        public override string ToString() => Name;
    }

    public IReadOnlyList<Option<EAcarogluTwilight>> TwilightItemsSource { get; } =
    [
        new(EAcarogluTwilight.Ahmar, AppResources.Twilight_Ahmar),
        new(EAcarogluTwilight.Abyad, AppResources.Twilight_Abyad),
    ];

    public IReadOnlyList<Option<EAcarogluAlgorithmVersion>> VersionItemsSource { get; } =
    [
        new(EAcarogluAlgorithmVersion.Corrected, AppResources.AlgorithmVersion_Corrected),
        new(EAcarogluAlgorithmVersion.Dissertation, AppResources.AlgorithmVersion_Dissertation),
    ];

    public IReadOnlyList<Option<EAcarogluHighLatitudeMethod>> HighLatitudeMethodItemsSource { get; } =
    [
        new(EAcarogluHighLatitudeMethod.AqrabAlBiladBiNisba, AppResources.HighLatitude_AqrabAlBiladBiNisba),
        new(EAcarogluHighLatitudeMethod.AqrabAlBilad, AppResources.HighLatitude_AqrabAlBilad),
        new(EAcarogluHighLatitudeMethod.AqrabAlBiladAlways, AppResources.HighLatitude_AqrabAlBiladAlways),
        new(EAcarogluHighLatitudeMethod.InikasAlFusul, AppResources.HighLatitude_InikasAlFusul),
    ];

    public IReadOnlyList<Option<EAcarogluReferencePlace>> ReferencePlaceItemsSource { get; } =
    [
        new(EAcarogluReferencePlace.FirstThirdOfNightAllYear, AppResources.ReferencePlace_FirstThirdOfNightAllYear),
        new(EAcarogluReferencePlace.TwilightDisappearsAllYear, AppResources.ReferencePlace_TwilightDisappearsAllYear),
        new(EAcarogluReferencePlace.TwilightDisappearsThatNight, AppResources.ReferencePlace_TwilightDisappearsThatNight),
        new(EAcarogluReferencePlace.CustomLatitude, AppResources.ReferencePlace_CustomLatitude),
    ];

    // the same altitudes the other sources offer for this time
    public IReadOnlyList<Option<double>> DegreeItemsSource { get; } =
    [
        .. SettingsContentPageViewModel.MODERATE_SELECTABLE_DEGREES_NEGATIVE.Select(x => new Option<double>(x, x.ToString("0.0", CultureInfo.CurrentCulture))),
    ];

    public IReadOnlyList<Option<EAcarogluExtremeTime>> ExtremeTimeItemsSource { get; }

    public Option<double>? SelectedDegree { get; set => SetProperty(ref field, value); }

    /// <summary>
    /// The altitude is only chosen for the one time the dissertation has no phenomenon for.
    /// </summary>
    public bool IsDegreeVisible => TimeType == ETimeType.FajrKaraha;

    /// <summary>
    /// The Qibla time is calculated for the centre of the place only and has nothing to do with a
    /// twilight that persists, so that neither the extreme time nor the method matters for it.
    /// </summary>
    public bool IsExtremeTimeVisible => TimeType != ETimeType.QiblaTime;

    public bool IsHighLatitudeMethodVisible => TimeType != ETimeType.QiblaTime;

    // null while a picker has no selection
    public Option<EAcarogluExtremeTime>? SelectedExtremeTime { get; set => SetProperty(ref field, value); }
    public Option<EAcarogluTwilight>? SelectedTwilight { get; set => SetProperty(ref field, value); }

    /// <summary>The twilight only decides the end of the evening and the beginning of the night prayer.</summary>
    public bool IsTwilightVisible => TimeType is ETimeType.MaghribEnd or ETimeType.IshaStart;
    public Option<EAcarogluAlgorithmVersion>? SelectedVersion { get; set => SetProperty(ref field, value); }
    public Option<EAcarogluHighLatitudeMethod>? SelectedHighLatitudeMethod
    {
        get;
        set => SetProperty(ref field, value, onChanged: () =>
        {
            OnPropertyChanged(nameof(IsReferencePlaceVisible));
            OnPropertyChanged(nameof(IsCustomReferenceLatitudeVisible));
        });
    }

    public Option<EAcarogluReferencePlace>? SelectedReferencePlace
    {
        get;
        set => SetProperty(ref field, value, onChanged: () => OnPropertyChanged(nameof(IsCustomReferenceLatitudeVisible)));
    }

    /// <summary>The latitude of the reference place as typed by the user, in degrees.</summary>
    public string CustomReferenceLatitudeText { get; set => SetProperty(ref field, value); } = string.Empty;

    /// <summary>The reference place only matters for the aqrab al-bilād methods.</summary>
    public bool IsReferencePlaceVisible => IsHighLatitudeMethodVisible && SelectedHighLatitudeMethod?.Value != EAcarogluHighLatitudeMethod.InikasAlFusul;

    public bool IsCustomReferenceLatitudeVisible => IsReferencePlaceVisible && SelectedReferencePlace?.Value == EAcarogluReferencePlace.CustomLatitude;

    public ETimeType TimeType { get; }

    public GenericSettingConfiguration BuildSetting(int minuteAdjustment, bool isTimeShown)
    {
        return
            new AcarogluCalculationConfiguration
            {
                TimeType = TimeType,
                MinuteAdjustment = minuteAdjustment,
                IsTimeShown = isTimeShown,
                Twilight = SelectedTwilight?.Value ?? EAcarogluTwilight.Ahmar,
                Version = SelectedVersion?.Value ?? EAcarogluAlgorithmVersion.Corrected,
                HighLatitudeMethod = SelectedHighLatitudeMethod?.Value ?? EAcarogluHighLatitudeMethod.AqrabAlBiladBiNisba,
                ReferencePlace = SelectedReferencePlace?.Value ?? EAcarogluReferencePlace.FirstThirdOfNightAllYear,
                CustomReferenceLatitude = ParseLatitude(CustomReferenceLatitudeText),
                ExtremeTime = SelectedExtremeTime?.Value ?? EAcarogluExtremeTime.AsInDissertation,
                Degree = SelectedDegree?.Value ?? AcarogluCalculationConfiguration.DefaultDegree,
            };
    }

    private StackLayout? _stackLayout;

    public IView GetUI()
    {
        if (_stackLayout is null)
        {
            _stackLayout = new StackLayout
            {
                BindingContext = this
            };

            AddPicker(AppResources.Settings_Twilight, TwilightItemsSource, nameof(SelectedTwilight), nameof(IsTwilightVisible));
            AddPicker(AppResources.Settings_Degree, DegreeItemsSource, nameof(SelectedDegree), nameof(IsDegreeVisible));
            AddPicker(AppResources.Settings_AlgorithmVersion, VersionItemsSource, nameof(SelectedVersion));
            AddPicker(AppResources.Settings_ExtremeTime, ExtremeTimeItemsSource, nameof(SelectedExtremeTime), nameof(IsExtremeTimeVisible));
            AddPicker(AppResources.Settings_HighLatitudeMethod, HighLatitudeMethodItemsSource, nameof(SelectedHighLatitudeMethod), nameof(IsHighLatitudeMethodVisible));
            // the nearest place belongs to the method above it and the latitude to the nearest place:
            // each is indented below what it depends on
            AddPicker(AppResources.Settings_ReferencePlace, ReferencePlaceItemsSource, nameof(SelectedReferencePlace), nameof(IsReferencePlaceVisible), level: 1);

            var latitudeLabel = new Label { Text = SUB_SETTING_MARK + AppResources.Settings_ReferenceLatitude, TextColor = AppColors.Text, Margin = GetIndent(level: 2) };
            latitudeLabel.SetBinding(VisualElement.IsVisibleProperty, new Binding(nameof(IsCustomReferenceLatitudeVisible)));
            _stackLayout.Children.Add(latitudeLabel);

            var latitudeEntry = new Entry { Keyboard = Keyboard.Numeric, TextColor = AppColors.Text, Margin = GetIndent(level: 2) };
            latitudeEntry.SetBinding(Entry.TextProperty, new Binding(nameof(CustomReferenceLatitudeText)));
            latitudeEntry.SetBinding(VisualElement.IsVisibleProperty, new Binding(nameof(IsCustomReferenceLatitudeVisible)));
            _stackLayout.Children.Add(latitudeEntry);
        }

        return _stackLayout;
    }

    public void AssignSettingValues(GenericSettingConfiguration configuration)
    {
        // a time switched to this source just now still has the configuration of its previous source
        var acarogluConfiguration = configuration as AcarogluCalculationConfiguration;

        SelectedTwilight = TwilightItemsSource.First(x => x.Value == (acarogluConfiguration?.Twilight ?? EAcarogluTwilight.Ahmar));
        SelectedVersion = VersionItemsSource.First(x => x.Value == (acarogluConfiguration?.Version ?? EAcarogluAlgorithmVersion.Corrected));
        SelectedHighLatitudeMethod = HighLatitudeMethodItemsSource.First(x => x.Value == (acarogluConfiguration?.HighLatitudeMethod ?? EAcarogluHighLatitudeMethod.AqrabAlBiladBiNisba));
        SelectedReferencePlace = ReferencePlaceItemsSource.First(x => x.Value == (acarogluConfiguration?.ReferencePlace ?? EAcarogluReferencePlace.FirstThirdOfNightAllYear));
        SelectedExtremeTime = GetExtremeTimeOption(acarogluConfiguration?.ExtremeTime ?? EAcarogluExtremeTime.AsInDissertation);
        CustomReferenceLatitudeText = acarogluConfiguration?.CustomReferenceLatitude?.ToString("0.####", CultureInfo.CurrentCulture) ?? string.Empty;
        SelectedDegree = GetDegreeOption(acarogluConfiguration?.Degree ?? AcarogluCalculationConfiguration.DefaultDegree);
    }

    /// <summary>
    /// The option of an altitude; the default one for an altitude that is not offered.
    /// </summary>
    private Option<double> GetDegreeOption(double degree)
    {
        return DegreeItemsSource.FirstOrDefault(x => x.Value == degree)
            ?? DegreeItemsSource.First(x => x.Value == AcarogluCalculationConfiguration.DefaultDegree);
    }

    private const string SUB_SETTING_MARK = "↳ ";
    private const double INDENT_PER_LEVEL = 22;

    private static Thickness GetIndent(int level) => new(left: level * INDENT_PER_LEVEL, top: 0, right: 0, bottom: 0);

    /// <param name="level">0 for a setting of its own; 1 and more for a setting that only exists because of
    /// the choice in the setting above it, which is shown by an indent and a mark.</param>
    private void AddPicker<T>(string title, IReadOnlyList<Option<T>> items, string selectedItemProperty, string? isVisibleProperty = null, int level = 0)
    {
        var label = new Label { Text = (level > 0 ? SUB_SETTING_MARK : string.Empty) + title, TextColor = AppColors.Text, Margin = GetIndent(level) };
        var picker = new Picker
        {
            ItemsSource = items.ToList(),
            Margin = GetIndent(level)
        };
        picker.SetBinding(Picker.SelectedItemProperty, new Binding(selectedItemProperty));

        if (isVisibleProperty is not null)
        {
            label.SetBinding(VisualElement.IsVisibleProperty, new Binding(isVisibleProperty));
            picker.SetBinding(VisualElement.IsVisibleProperty, new Binding(isVisibleProperty));
        }

        _stackLayout!.Children.Add(label);
        _stackLayout.Children.Add(picker);
    }

    /// <summary>
    /// A latitude between 0 and 90 degrees, with a comma or a point; anything else counts as not entered.
    /// </summary>
    private static double? ParseLatitude(string text)
    {
        return double.TryParse(text?.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double latitude)
            && latitude is > 0.0 and < 90.0
            ? latitude
            : null;
    }
}
