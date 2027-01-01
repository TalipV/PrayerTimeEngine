using Android.App;
using Android.Content;
using Android.OS;
using AsyncAwaitBestPractices;
using Microsoft.Extensions.Logging;
using NodaTime;
using PrayerTimeEngine.Core.Common;
using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Management;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;
using PrayerTimeEngine.Core.Domain.Models;
using PrayerTimeEngine.Core.Domain.Models.PrayerTimes;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes.Management;
using PrayerTimeEngine.Core.Domain.ProfileManagement.Interfaces;
using PrayerTimeEngine.Core.Domain.ProfileManagement.Models.Entities;
using PrayerTimeEngine.Presentation;
using PrayerTimeEngine.Presentation.Localization;

namespace PrayerTimeEngine.Platforms.Android.Notifications;

[Service(
    ForegroundServiceType = global::Android.Content.PM.ForegroundService.TypeSpecialUse,
    Enabled = true,
    Exported = true)]
public class PrayerTimeSummaryNotification : Service
{
    internal const string CHANNEL_ID = "prayer_time_channel";
    private const int TIMER_FREQUENCY_MS = 1_000;
    private const int MAXIMUM_UPDATE_WAITING_DURATION_MS = 5_000;
    private const int NotificationId = 1000;

    private readonly System.Timers.Timer _updateTimer;

    private readonly IProfileService _profileService;
    private readonly IDynamicPrayerTimeProviderManager _prayerTimeDynamicPrayerTimeProviderManager;
    private readonly IMosquePrayerTimeProviderManager _mosquePrayerTimeProviderManager;
    private readonly ILogger<PrayerTimeSummaryNotification> _logger;
    private readonly ISystemInfoService _systemInfoService;

    public PrayerTimeSummaryNotification()
    {
        _profileService = MauiProgram.ServiceProvider.GetRequiredService<IProfileService>();
        _prayerTimeDynamicPrayerTimeProviderManager = MauiProgram.ServiceProvider.GetRequiredService<IDynamicPrayerTimeProviderManager>();
        _mosquePrayerTimeProviderManager = MauiProgram.ServiceProvider.GetRequiredService<IMosquePrayerTimeProviderManager>();
        _logger = MauiProgram.ServiceProvider.GetRequiredService<ILogger<PrayerTimeSummaryNotification>>();
        _systemInfoService = MauiProgram.ServiceProvider.GetRequiredService<ISystemInfoService>();

        _updateTimer = new System.Timers.Timer(TIMER_FREQUENCY_MS);
        _updateTimer.Elapsed += (sender, e) => Task.Run(UpdateNotification);

        // "hack" to make sure that the timer starts at a round second
        Task.Run(() =>
        {
            Thread.Sleep(1000 - DateTime.Now.Millisecond);
            _updateTimer.Start();
        });
    }

    public override IBinder OnBind(Intent? intent) => throw new NotImplementedException();

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        Notification.Builder builder = GetNotificationBuilder();
        builder.SetContentText(AppResources.Notification_Loading);

        Notification initialNotification = builder.Build();

        try
        {
            _logger.LogInformation("Try start foreground service");

            if (OperatingSystem.IsAndroidVersionAtLeast(34))
            {
                StartForeground(NotificationId, initialNotification, global::Android.Content.PM.ForegroundService.TypeSpecialUse);
            }
            else if (OperatingSystem.IsAndroidVersionAtLeast(29))
            {
                StartForeground(NotificationId, initialNotification, global::Android.Content.PM.ForegroundService.TypeNone);
            }
            else
            {
                StartForeground(NotificationId, initialNotification);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during starting of foreground service");
        }

        return StartCommandResult.Sticky;
    }

    private const int TrueInt = 1;
    private const int FalseInt = 0;
    private int _isUpdateInProgress = 0;

    private async Task UpdateNotification()
    {
        // when _isUpdateInProgress equals comparand (i.e. it equals "not in progress" then set it to value (i.e. to "in progress").
        // Always return the previous value of _isUpdateInProgress
        // This is thread safer than checking and then writing in two steps
        if (Interlocked.CompareExchange(ref _isUpdateInProgress, value: TrueInt, comparand: FalseInt) == TrueInt)
        {
            // The previous value was "in progress"
            return;
        }

        // The per-second render must never do (cancellable) network work - it only reads already
        // calculated times from the manager's in-memory cache. The short timeout therefore only guards
        // the local profile read, which cannot legitimately take seconds.
        using var renderCancellationTokenSource = new CancellationTokenSource(delay: TimeSpan.FromMilliseconds(MAXIMUM_UPDATE_WAITING_DURATION_MS));
        try
        {
            List<Profile> profiles = await _profileService.GetProfiles(renderCancellationTokenSource.Token);

            // potential for performance improvement
            DynamicProfile mainProfile = profiles.OfType<DynamicProfile>().OrderBy(x => x.SequenceNo).First();

            // Loading the prayer times (potentially over the network) happens off this per-second
            // render path, with its own generous timeout, so a slow first fetch can never be canceled
            // by the short render timeout above. Deduplicated so overlapping ticks don't stack.
            EnsureProfilesLoadedInBackground(profiles, mainProfile);

            Notification.Builder notificationBuilder = GetNotificationBuilder();

            if (mainProfile == null)
            {
                ApplyContent(notificationBuilder, profileInfo: AppResources.Notification_NoDynamicProfile, progress: null);
            }
            else
            {
                ApplyContent(
                    notificationBuilder,
                    profileInfo: mainProfile.PlaceInfo.City,
                    GetProgress(mainProfile));
            }

            Context context = global::Android.App.Application.Context;
            NotificationManager notificationManager = context.GetSystemService(NotificationService) as NotificationManager
                ?? throw new Exception("NotificationManager could not be retrieved");
            notificationManager.Notify(NotificationId, notificationBuilder.Build());
        }
        finally
        {
            // Reset _isUpdateInProgress to allow for new updates
            Interlocked.Exchange(ref _isUpdateInProgress, FalseInt);
        }
    }

    private Notification.Builder? _notificationBuilder;

    private Notification.Builder GetNotificationBuilder()
    {
        if (_notificationBuilder is null)
        {
            string title = "PrayerTimeEngine";

            Context context = global::Android.App.Application.Context;

            if (context?.PackageManager is null || context.PackageName is null)
            {
                throw new Exception("Package information could not be retrieved");
            }

            Intent intent = context.PackageManager.GetLaunchIntentForPackage(context.PackageName)
                ?? throw new Exception("Intent could not be retrieved");

            PendingIntent pendingIntent = PendingIntent.GetActivity(context, 0, intent, PendingIntentFlags.Immutable)
                ?? throw new Exception("PendingIntent could not be retrieved");

            Notification.Builder notificationBuilder = new Notification.Builder(context, CHANNEL_ID)
                .SetContentTitle(title)
                .SetContentIntent(pendingIntent)
                .SetSmallIcon(_Microsoft.Android.Resource.Designer.ResourceConstant.Drawable.ic_notification)
                .SetColor(AppColors.AccentArgb)
                .SetOngoing(true)
                // the builder is reused for an update every second, so the notification must stay quiet
                .SetOnlyAlertOnce(true);

            _notificationBuilder = notificationBuilder;
        }

        return _notificationBuilder;
    }

    /// <summary>Everything is expressed as a share of the prayer time, so the bar never needs its length.</summary>
    private const int PROGRESS_MAX = 100;

    /// <summary>The sections the sub times cut the prayer time into, plus their names.</summary>
    private sealed record ProgressBarInfo(int[] SegmentLengths, string[] Labels);

    /// <summary>
    /// How far the currently running prayer time has advanced, plus the bar showing it. The section
    /// lengths of that bar add up to <see cref="PROGRESS_MAX"/>.
    /// </summary>
    private sealed record CurrentTimeProgress(
        int ElapsedPercent,
        ProgressBarInfo Bar,
        string StartText,
        string EndText,
        string RemainingText,
        string SectionText,
        string? StartSubText = null,
        string? EndSubText = null,
        bool IsGapBetweenTimesMode = false);

    /// <summary>
    /// Progress of the prayer time which currently contains <paramref name="now"/>.
    /// <para>
    /// Prayer times overlap, so the shortest window containing <paramref name="now"/> wins - that is
    /// the most specific information there is. Returns <c>null</c> when no window contains it, e.g.
    /// between Fajr-End and Duha-Start, in which case no progress is shown at all.
    /// </para>
    /// </summary>
    private CurrentTimeProgress? GetProgress(DynamicProfile profile)
    {
        ZonedDateTime now = _profileService.GetCurrentZonedDateTime(profile);

        // read-only: never trigger a calculation here. If the times aren't calculated yet (first run,
        // or after a reboot before the background load finished) simply show no progress instead of
        // forcing a network fetch under the short render timeout.
        if (!_prayerTimeDynamicPrayerTimeProviderManager.TryGetAlreadyCalculatedPrayerTimes(
                profile.ID,
                now,
                out DynamicPrayerTimesDaySet prayerTimeBundle))
        {
            return null;
        }

        var nowInstant = now.ToInstant();
        GenericPrayerTime? currentTime = null;
        ETimeSection currentSection = default;

        foreach ((ETimeSection section, GenericPrayerTime prayerTime) in prayerTimeBundle.AllPrayerTimes)
        {
            if (prayerTime?.Start is null || prayerTime.End is null)
            {
                continue;
            }

            if (nowInstant < prayerTime.Start.Value.ToInstant() || nowInstant >= prayerTime.End.Value.ToInstant())
            {
                continue;
            }

            if (currentTime is null
                // prioritize the shorter one when two times overlap
                || GetDuration(prayerTime) < GetDuration(currentTime))
            {
                currentTime = prayerTime;
                currentSection = section;
            }
        }

        if (currentTime?.Start is null || currentTime.End is null)
        {
            return GetGapProgress(now, prayerTimeBundle);
        }

        var start = currentTime.Start.Value.ToInstant();
        double totalSeconds = GetDuration(currentTime).TotalSeconds;

        if (totalSeconds <= 0)
        {
            return null;
        }

        int elapsedPercent = (int)Math.Clamp((nowInstant - start).TotalSeconds / totalSeconds * PROGRESS_MAX, 0, PROGRESS_MAX);

        return new CurrentTimeProgress(
            elapsedPercent,
            GetBar(currentTime, totalSeconds),
            currentTime.Start.Value.ToString("HH:mm", null),
            currentTime.End.Value.ToString("HH:mm", null),
            (currentTime.End.Value - now).ToString("HH:mm:ss", null),
            currentSection.ToString());
    }

    /// <summary>
    /// Progress through the gap between two prayer times: it starts where the previous one ended and
    /// ends where the next one begins, so it fits the very same bar. Both durations are spelled out
    /// underneath the two ends, since there is no prayer time whose name could carry the meaning.
    /// </summary>
    private static CurrentTimeProgress? GetGapProgress(ZonedDateTime now, DynamicPrayerTimesDaySet prayerTimeBundle)
    {
        var nowInstant = now.ToInstant();

        ZonedDateTime? previousEnd = null;
        ZonedDateTime? nextStart = null;
        ETimeSection previousSection = default;
        ETimeSection nextSection = default;

        foreach ((ETimeSection section, GenericPrayerTime prayerTime) in prayerTimeBundle.AllPrayerTimes)
        {
            if (prayerTime?.End?.ToInstant() <= nowInstant
                && (previousEnd is null || previousEnd.Value.ToInstant() < prayerTime.End.Value.ToInstant()))
            {
                previousEnd = prayerTime.End;
                previousSection = section;
            }

            if (nowInstant < prayerTime?.Start?.ToInstant()
                && (nextStart is null || prayerTime.Start.Value.ToInstant() < nextStart.Value.ToInstant()))
            {
                nextStart = prayerTime.Start;
                nextSection = section;
            }
        }

        if (previousEnd is null || nextStart is null)
        {
            return null;
        }

        double totalSeconds = (nextStart.Value.ToInstant() - previousEnd.Value.ToInstant()).TotalSeconds;

        if (totalSeconds <= 0)
        {
            return null;
        }

        int elapsedPercent = (int)Math.Clamp(
            (nowInstant - previousEnd.Value.ToInstant()).TotalSeconds / totalSeconds * PROGRESS_MAX,
            0,
            PROGRESS_MAX);

        return new CurrentTimeProgress(
            ElapsedPercent: elapsedPercent,
            Bar: new ProgressBarInfo([PROGRESS_MAX], []),
            StartText: previousEnd.Value.ToString("HH:mm", null),
            EndText: nextStart.Value.ToString("HH:mm", null),
            // the two durations below the bar say everything, a third one in the header would only repeat them
            RemainingText: string.Empty,
            SectionText: $"{previousSection} → {nextSection}",
            StartSubText: $"({(now - previousEnd.Value).ToString("HH:mm:ss", null)})",
            EndSubText: $"({(nextStart.Value - now).ToString("HH:mm:ss", null)})",
            IsGapBetweenTimesMode: true);
    }

    private static Duration GetDuration(GenericPrayerTime prayerTime)
    {
        if (prayerTime?.Start is null || prayerTime.End is null)
        {
            throw new ArgumentException("Prayer time start or end is null", nameof(prayerTime));
        }

        return prayerTime.End.Value.ToInstant() - prayerTime.Start.Value.ToInstant();
    }

    /// <summary>
    /// Builds one bar per division of the prayer time, each split at the sub times of that division.
    /// A prayer time without usable sub times ends up with a single undivided bar.
    /// </summary>
    /// <summary>
    /// Splits the prayer time at its sub times. Without usable sub times the bar stays undivided.
    /// </summary>
    private static ProgressBarInfo GetBar(GenericPrayerTime prayerTime, double totalSeconds)
    {
        if (prayerTime?.Start is null || prayerTime.End is null)
        {
            throw new ArgumentException("Prayer time start or end is null", nameof(prayerTime));
        }

        var start = prayerTime.Start.Value.ToInstant();
        var end = prayerTime.End.Value.ToInstant();

        List<(string Name, Instant Time)> subTimes =
            [.. GetSubTimes(prayerTime)
                    .Where(subTime => subTime.Time is not null)
                    .Select(subTime => (subTime.Name, Time: subTime.Time!.Value.ToInstant()))
                    .Where(subTime => start < subTime.Time && subTime.Time < end)
                    .OrderBy(subTime => subTime.Time)];

        if (subTimes.Count == 0)
        {
            return new ProgressBarInfo([PROGRESS_MAX], []);
        }

        return new ProgressBarInfo(
            GetSegmentLengths(start, end, [.. subTimes.Select(subTime => subTime.Time)], totalSeconds),
            [.. subTimes.Select(subTime => subTime.Name)]);
    }

    private static int[] GetSegmentLengths(Instant start, Instant end, List<Instant> subTimes, double totalSeconds)
    {
        List<Instant> boundaries = [.. subTimes, end];

        int[] lengths = new int[boundaries.Count];
        Instant sectionStart = start;
        int assigned = 0;

        for (int i = 0; i < boundaries.Count; i++)
        {
            bool isLastSection = i == boundaries.Count - 1;

            lengths[i] = isLastSection
                ? PROGRESS_MAX - assigned // take whatever is left
                : (int)Math.Round((boundaries[i] - sectionStart).TotalSeconds / totalSeconds * PROGRESS_MAX);

            assigned += lengths[i];
            sectionStart = boundaries[i];
        }

        return lengths;
    }

    /// <summary>The sub times which divide a prayer time, in no particular order.</summary>
    private static IEnumerable<(string Name, ZonedDateTime? Time)> GetSubTimes(GenericPrayerTime prayerTime)
    {
        return prayerTime switch
        {
            FajrPrayerTime fajr => [(AppResources.SubTime_Ghalas, fajr.Ghalas), (AppResources.SubTime_Redness, fajr.Karaha)],
            DuhaPrayerTime duha => [("1/4", duha.QuarterOfDay), ("1/2", duha.HalfOfDay)],
            AsrPrayerTime asr => [(AppResources.SubTime_Mithlayn, asr.Mithlayn), (AppResources.SubTime_Karaha, asr.Karaha)],
            MaghribPrayerTime maghrib => [(AppResources.SubTime_Sufficient, maghrib.SufficientTime), (AppResources.SubTime_Ishtibak, maghrib.Ishtibak)],
            IshaPrayerTime isha =>
            [
                ("1/3", isha.FirstThirdOfNight),
                ("1/2", isha.MiddleOfNight),
                ("2/3", isha.SecondThirdOfNight)
            ],
            _ => []
        };
    }

    /// <summary>
    /// Fills the notification through a custom layout instead of the standard template.
    /// <para>
    /// <c>Notification.ProgressStyle</c> draws the nicer bar, but only in the expanded notification -
    /// it had to be pulled open every single time to see anything. A custom content view is the only
    /// way to get the bar into the collapsed state, and the only way to label the sub times at all.
    /// </para>
    /// </summary>
    private static void ApplyContent(
        Notification.Builder notificationBuilder,
        string profileInfo,
        CurrentTimeProgress? progress)
    {
        // the running prayer time belongs next to the place, both name the same thing.
        // outside of any prayer time the name is simply missing, the place is not
        string title = $"{progress?.SectionText ?? "-"} @ {profileInfo}";

        // the countdown ends right above the end of the bar, whose time is written right below it
        string headline = progress?.RemainingText ?? string.Empty;

        // the custom views are what gets displayed, these two only travel along inside the
        // notification for whoever reads it without rendering it
        notificationBuilder.SetContentTitle(title);
        notificationBuilder.SetContentText(headline);

        // both states get the same content - the whole point of the custom layout is that nothing
        // requires expanding the notification first
        notificationBuilder
            .SetStyle(new Notification.DecoratedCustomViewStyle())
            .SetCustomContentView(CreateViews(title, headline, progress))
            .SetCustomBigContentView(CreateViews(title, headline, progress));
    }

    /// <summary>
    /// Builds the notification body.
    /// <para>
    /// The collapsed notification has a fixed height. Handing it a taller image does not crop that
    /// image, it scales the whole thing down - bars and text alike - until it fits. So the collapsed
    /// state gets the first division only, at full size, and the rest appears on expanding.
    /// </para>
    /// </summary>
    private static global::Android.Widget.RemoteViews CreateViews(
        string title,
        string headline,
        CurrentTimeProgress? progress)
    {
        Context context = global::Android.App.Application.Context;

        var views = new global::Android.Widget.RemoteViews(
            context.PackageName,
            _Microsoft.Android.Resource.Designer.ResourceConstant.Layout.notification_prayer_time);

        views.SetTextViewText(ResourceIds.Title, title);
        views.SetTextViewText(ResourceIds.Headline, headline);

        ApplyBar(views, progress);

        return views;
    }

    /// <summary>
    /// Draws every division of the prayer time into a single image, or hides it when no prayer time
    /// is running. They all divide the same span, so the start and end time end up underneath the
    /// whole stack instead of being repeated per bar.
    /// </summary>
    private static void ApplyBar(global::Android.Widget.RemoteViews views, CurrentTimeProgress? progress)
    {
        views.SetViewVisibility(
            ResourceIds.ProgressBar,
            progress is not null
                ? global::Android.Views.ViewStates.Visible
                : global::Android.Views.ViewStates.Gone);

        if (progress is null)
        {
            return;
        }

        views.SetImageViewBitmap(
            ResourceIds.ProgressBar,
            PrayerTimeProgressBarRenderer.Render(
                progress.ElapsedPercent,
                progress.Bar.SegmentLengths,
                progress.Bar.Labels,
                progress.StartText,
                progress.EndText,
                progress.StartSubText,
                progress.EndSubText,
                progress.IsGapBetweenTimesMode));
    }

    private static class ResourceIds
    {
        public const int Title = _Microsoft.Android.Resource.Designer.ResourceConstant.Id.notification_title;
        public const int Headline = _Microsoft.Android.Resource.Designer.ResourceConstant.Id.notification_headline;
        public const int ProgressBar = _Microsoft.Android.Resource.Designer.ResourceConstant.Id.notification_progress_bar;
    }

    /// <summary>
    /// Minimum time between two load attempts while the main profile could not be calculated completely.
    /// The manager's backoff keeps a failing provider from being requested too often anyway, this only
    /// avoids running the whole load every second for nothing.
    /// </summary>
    private static readonly Duration s_loadRetryInterval = Duration.FromSeconds(30);

    private LocalDate _lastLoadedDate = new(2000, 1, 1);
    private Instant _nextLoadAttempt = Instant.MinValue;
    private int _isLoadInProgress = 0;

    /// <summary>
    /// Ensures the prayer times of all profiles are calculated (and thereby cached) for the current day,
    /// off the per-second render path. The actual fetch may need the network, so it runs with a generous
    /// timeout (bounded by the HttpClient/resilience pipeline) instead of the short render timeout.
    /// Deduplicated so overlapping timer ticks never stack, and retried every <see cref="s_loadRetryInterval"/>
    /// until the main profile is calculated completely, so a failed fetch doesn't stay unnoticed all day.
    /// </summary>
    private void EnsureProfilesLoadedInBackground(List<Profile> profiles, DynamicProfile mainProfile)
    {
        ZonedDateTime currentZonedDateTime = _systemInfoService.GetCurrentZonedDateTime();

        if (profiles.Count == 0
            || _lastLoadedDate == currentZonedDateTime.Date
            || currentZonedDateTime.ToInstant() < _nextLoadAttempt)
        {
            return;
        }

        // when _isLoadInProgress equals "not in progress", set it to "in progress" and return the previous
        // value. If a load is already running, skip this tick instead of starting a second one.
        if (Interlocked.CompareExchange(ref _isLoadInProgress, value: TrueInt, comparand: FalseInt) == TrueInt)
        {
            return;
        }

        LoadProfilesData(profiles, mainProfile, currentZonedDateTime)
            .SafeFireAndForget(exception => _logger.LogError(exception, "Error while loading prayer time data for the notification"));
    }

    private async Task LoadProfilesData(List<Profile> profiles, DynamicProfile mainProfile, ZonedDateTime currentZonedDateTime)
    {
        try
        {
            // set up front so that an exception during the load doesn't lead to a retry on every tick
            _nextLoadAttempt = currentZonedDateTime.ToInstant() + s_loadRetryInterval;
            bool isMainProfileComplete = false;

            // load the rendered (main) profile first so the notification comes alive as soon as possible
            IEnumerable<Profile> orderedProfiles = profiles.OrderByDescending(profile => ReferenceEquals(profile, mainProfile));

            foreach (Profile profile in orderedProfiles)
            {
                // No timeout token on purpose: this initial fetch may hit the network and is already
                // bounded by the HttpClient/resilience timeouts. Keeping it off the per-second render path
                // is exactly what prevents the short render timeout from canceling a slow first request.
                if (profile is DynamicProfile dynamicProfile)
                {
                    // in the profile's own time zone like the main page does, not in the device's: providers like
                    // Semerkand reject a request whose zone differs from their location data (e.g. a Vienna profile
                    // on a device set to Berlin), even when both zones have the same offset
                    CalculatePrayerTimesResultVO result =
                        await _prayerTimeDynamicPrayerTimeProviderManager.CalculatePrayerTimesAsync(
                            dynamicProfile.ID,
                            _profileService.GetCurrentZonedDateTime(dynamicProfile),
                            CancellationToken.None);

                    if (ReferenceEquals(profile, mainProfile))
                    {
                        isMainProfileComplete = result.CalculationErrors.Count == 0;
                    }
                }
                else if (profile is MosqueProfile mosqueProfile)
                {
                    try
                    {
                        await _mosquePrayerTimeProviderManager.CalculatePrayerTimesAsync(mosqueProfile.ID, currentZonedDateTime, CancellationToken.None);
                    }
                    catch (Exception exception)
                    {
                        // only loaded in advance here, the notification does not show it: must not make the whole
                        // load fail, which would be repeated every s_loadRetryInterval all day
                        _logger.LogWarning(exception, "Times of mosque profile {ProfileID} could not be loaded in advance", mosqueProfile.ID);
                    }
                }
                else
                {
                    throw new NotImplementedException($"Type of profile '{profile?.GetType().ToString() ?? "NULL"}' is not implemented");
                }
            }

            // only consider the day loaded once the profile the notification renders is calculated completely,
            // so a failed provider is retried later instead of being skipped for the rest of the day.
            // The failure itself is already logged by the manager.
            if (isMainProfileComplete)
            {
                _lastLoadedDate = currentZonedDateTime.Date;
            }
            else
            {
                _logger.LogDebug(
                    "Prayer times for the rendered profile {ProfileID} are incomplete for {Date}; retrying in {RetryInterval}",
                    mainProfile.ID,
                    currentZonedDateTime.Date,
                    s_loadRetryInterval);
            }
        }
        finally
        {
            Interlocked.Exchange(ref _isLoadInProgress, FalseInt);
        }
    }
}
