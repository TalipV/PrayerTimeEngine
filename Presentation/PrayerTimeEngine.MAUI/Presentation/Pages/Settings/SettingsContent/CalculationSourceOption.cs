using System.Windows.Input;
using MvvmHelpers;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes;

namespace PrayerTimeEngine.Presentation.Pages.Settings.SettingsContent;

/// <summary>
/// One entry of the calculation source popup of the settings: the source itself and, next to it,
/// a short link to the website of whoever provides it.
/// </summary>
public sealed class CalculationSourceOption : ObservableObject
{
    public required EDynamicPrayerTimeProviderType Source { get; init; }
    public required string Name { get; init; }

    /// <summary>
    /// Short text of the link to the provider's website; null when the source has no website.
    /// </summary>
    public string? WebsiteText { get; init; }
    public bool HasWebsite => WebsiteText is not null;

    public bool IsSelected { get; set => SetProperty(ref field, value); }

    public required ICommand SelectCommand { get; init; }
    public required ICommand OpenWebsiteCommand { get; init; }
}

/// <summary>
/// The public page of each calculation source, so the user sees who is behind a source when
/// choosing it. Waqti also requires to be credited and linked as the source of its data
/// (see docs/waqti-api.md).
/// </summary>
public static class CalculationSourceWebsites
{
    public static (string Text, Uri Url)? Get(EDynamicPrayerTimeProviderType source)
    {
        return source switch
        {
            // the empty calculation form
            EDynamicPrayerTimeProviderType.Muwaqqit => ("muwaqqit.com", new Uri("https://www.muwaqqit.com/")),
            EDynamicPrayerTimeProviderType.Fazilet => ("fazilettakvimi.com", new Uri("https://fazilettakvimi.com/de/namaz-vakitleri/")),
            // the prayer time calculation section of the start page
            EDynamicPrayerTimeProviderType.Semerkand => ("semerkandtakvimi.com", new Uri("https://semerkandtakvimi.com/#vakithesaplama")),
            EDynamicPrayerTimeProviderType.Waqti => ("waqti.app", new Uri("https://www.waqti.app")),
            _ => null
        };
    }
}
