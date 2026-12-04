using System.Net;
using System.Text.Json;
using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Extensions;
using Microsoft.Extensions.Logging;
using PrayerTimeEngine.Core.Common;
using PrayerTimeEngine.Presentation.Popups;

namespace PrayerTimeEngine.Presentation.Services;

/// <summary>
/// Looks for a newer version of the app in the rolling release "latest" on GitHub and tells the
/// user about it with the <see cref="UpdateAvailablePopup"/>. The version is read from the title
/// of the release, which the workflow <c>android-apk.yml</c> writes.
/// </summary>
/// <remarks>
/// A singleton: it remembers when it last asked GitHub and whether its popup is open.
/// </remarks>
public sealed class UpdateCheckService(
        IPreferenceService preferenceService,
        IBrowser browser,
        ILogger<UpdateCheckService> logger
    )
{
    private const string REPOSITORY = "TalipV/PrayerTimeEngine";
    private const string RELEASE_API_URL = $"https://api.github.com/repos/{REPOSITORY}/releases/tags/latest";
    private const string RELEASE_PAGE_URL = $"https://github.com/{REPOSITORY}/releases/tag/latest";

    private const string FOUND_VERSION_KEY = "UPDATE_CHECK_FOUND_VERSION";
    private const string SKIPPED_VERSION_KEY = "UPDATE_CHECK_SKIPPED_VERSION";

    // GitHub allows 60 requests per hour and IP without a login
    private static readonly TimeSpan s_minimumCheckInterval = TimeSpan.FromMinutes(5);

    private static readonly HttpClient s_httpClient = CreateHttpClient();

    // milliseconds since the start of the system; not affected by changes of the clock
    private long? _lastCheckAt;
    private bool _isPopupOpen;

    /// <summary>
    /// To be called on the main thread whenever the main page comes to the foreground. Never throws
    /// and never disturbs the user with a problem: those are only logged.
    /// </summary>
    public async Task OnMainPageInForegroundAsync(Page mainPage)
    {
        // the release only has an app for Android
        if (DeviceInfo.Platform != DevicePlatform.Android)
        {
            return;
        }

        try
        {
            // a version found earlier is shown at once
            await ShowPopupIfNewerAsync(mainPage);

            if (_lastCheckAt is long lastCheckAt
                && Environment.TickCount64 - lastCheckAt < s_minimumCheckInterval.TotalMilliseconds)
            {
                return;
            }

            _lastCheckAt = Environment.TickCount64;

            if (await Task.Run(FindReleasedVersionAsync) is string releasedVersion)
            {
                preferenceService.SetValue(FOUND_VERSION_KEY, releasedVersion);
                await MainThread.InvokeOnMainThreadAsync(() => ShowPopupIfNewerAsync(mainPage));
            }
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Update check failed");
        }
    }

    /// <summary>The version of the release, or null if there is none to offer.</summary>
    private async Task<string?> FindReleasedVersionAsync()
    {
        using HttpResponseMessage response = await s_httpClient.GetAsync(RELEASE_API_URL).ConfigureAwait(false);

        if (response.StatusCode != HttpStatusCode.OK)
        {
            logger.LogWarning("Update check: GitHub answered with {StatusCode}", (int)response.StatusCode);
            return null;
        }

        using Stream content = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        using JsonDocument release = await JsonDocument.ParseAsync(content).ConfigureAwait(false);

        // a release without a file has nothing to install
        if (!release.RootElement.TryGetProperty("assets", out JsonElement assets)
            || assets.ValueKind != JsonValueKind.Array
            || assets.GetArrayLength() == 0)
        {
            logger.LogInformation("Update check: the release has no assets");
            return null;
        }

        string? title = release.RootElement.TryGetProperty("name", out JsonElement name) ? name.GetString() : null;
        string? version = ReleaseVersion.FindIn(title);

        if (version is null)
        {
            logger.LogWarning("Update check: no version in the release title '{Title}'", title);
        }

        return version;
    }

    private async Task ShowPopupIfNewerAsync(Page mainPage)
    {
        string foundVersion = preferenceService.GetValue(FOUND_VERSION_KEY, defaultValue: "");
        string installedVersion = AppInfo.Current.VersionString;

        if (_isPopupOpen
            || !ReleaseVersion.IsNewer(foundVersion, installedVersion)
            || foundVersion == preferenceService.GetValue(SKIPPED_VERSION_KEY, defaultValue: "")
            || !IsInForeground(mainPage))
        {
            return;
        }

        _isPopupOpen = true;
        try
        {
            IPopupResult<bool> popupResult = await mainPage.ShowPopupAsync<bool>(
                new UpdateAvailablePopup(installedVersion, foundVersion, OpenDownloadPageAsync),
                UpdateAvailablePopup.CreatePopupOptions());

            // the user does not want to hear of this version again; a later one is shown again
            if (popupResult.Result)
            {
                preferenceService.SetValue(SKIPPED_VERSION_KEY, foundVersion);
            }
        }
        finally
        {
            _isPopupOpen = false;
        }
    }

    /// <summary>
    /// Whether the main page is what the user sees: no other page and no dialog on top of it,
    /// so that the popup never interrupts something else.
    /// </summary>
    private static bool IsInForeground(Page mainPage)
    {
        return mainPage.Navigation.ModalStack.Count == 0
            && mainPage.Navigation.NavigationStack.LastOrDefault() == mainPage;
    }

    private async Task OpenDownloadPageAsync()
    {
        try
        {
            await browser.OpenAsync(new Uri(RELEASE_PAGE_URL), BrowserLaunchMode.External);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Update check: the download page could not be opened");
        }
    }

    private static HttpClient CreateHttpClient()
    {
        var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("PrayerTimeEngine");
        return httpClient;
    }
}
