using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using MetroLog.Maui;
using Microsoft.Extensions.Logging;
using NodaTime;
using PrayerTimeEngine.Core.Common;
using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Domain.ApiAccess;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Management;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Muwaqqit.Models;
using PrayerTimeEngine.Core.Domain.IslamicCalendar.Interfaces;
using PrayerTimeEngine.Core.Domain.Models;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes.Management;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes.Models;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Interfaces;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Models;
using PrayerTimeEngine.Core.Domain.ProfileManagement.Interfaces;
using PrayerTimeEngine.Core.Domain.ProfileManagement.Models;
using PrayerTimeEngine.Core.Domain.ProfileManagement.Models.Entities;
using PrayerTimeEngine.Presentation.Pages.DatabaseTables;
using PrayerTimeEngine.Presentation.Pages.LogViewer;
using PrayerTimeEngine.Presentation.Pages.ProfileOrder;
using PrayerTimeEngine.Presentation.Pages.Settings.SettingsHandler;
using PrayerTimeEngine.Presentation.Services;
using PrayerTimeEngine.Presentation.Services.Navigation;
using PrayerTimeEngine.Presentation.Views;
using PrayerTimeEngine.Presentation.Views.PrayerTimes;
using PrayerTimeEngine.Services;
using PrayerTimeEngine.Services.Notifications;
using PrayerTimeEngine.Presentation.Localization;

namespace PrayerTimeEngine.Presentation.Pages.Main;

public partial class MainPageViewModel(
        IDispatcher dispatcher,
        IBrowser browser,
        ToastMessageService toastMessageService,
        FavoritePlacesService favoritePlacesService,
        ProfileOverviewTextService profileOverviewTextService,
        ISystemInfoService systemInfoService,
        IMosquePrayerTimeProviderManager mosquePrayerTimeProviderManager,
        PrayerTimeViewModelFactory prayerTimeViewModelFactory,
        NotificationService prayerTimeNotificationManager,
        IApiAccessService apiAccessService,
        WelcomeService welcomeService,
        IPlaceService placeService,
        IProfileService profileService,
        IDynamicPrayerTimeProviderManager dynamicPrayerTimeProviderManager,
        INavigationService navigationService,
        IIslamicDateCalculationService islamicDateCalculationService,
        IAppInitializer appInitializer,
        ILogger<MainPageViewModel> logger
    ) : LogController
{
    #region fields

    private Debounce.Core.Debouncer _debouncer;
    private bool _isSettingsPageOpening = false;

    #endregion fields

    #region properties

    // LogController (MetroLog) offers OnPropertyChanged but no SetProperty
    private void SetProperty<T>(ref T backingStore, T value, [CallerMemberName] string propertyName = "", Action? onChanged = null)
    {
        if (EqualityComparer<T>.Default.Equals(backingStore, value))
        {
            return;
        }

        backingStore = value;
        onChanged?.Invoke();
        OnPropertyChanged(propertyName);
    }

    private void NotifyLoadingChanged()
    {
        OnPropertyChanged(nameof(IsLoadingPrayerTimesOrSelectedPlace));
        OnPropertyChanged(nameof(LoadingStatusText));
        OnPropertyChanged(nameof(IsSearchBoxEnabled));
    }

    public List<IPrayerTimeViewModel> ProfilesWithModel { get; set => SetProperty(ref field, value); }

    public IPrayerTimeViewModel CurrentProfileWithModel
    {
        get;
        set => SetProperty(ref field, value, onChanged: () =>
        {
            OnCurrentProfileWithModelChanged();
            OnPropertyChanged(nameof(CurrentProfile));
        });
    }

    public Profile CurrentProfile
    {
        get
        {
            return CurrentProfileWithModel?.Profile;
        }
    }

    public bool IsLoadingPrayerTimes { get; set => SetProperty(ref field, value, onChanged: NotifyLoadingChanged); }

    public bool IsLoadingPrayerTimesOrSelectedPlace => IsLoadingPrayerTimes || IsLoadingSelectedPlace;

    public bool IsLoadingSelectedPlace { get; set => SetProperty(ref field, value, onChanged: NotifyLoadingChanged); }

    /// <summary>Text of the loading indicator on the main page, naming what is currently being loaded.</summary>
    public string LoadingStatusText =>
        IsLoadingSelectedPlace
            ? AppResources.MainPage_LoadingPlace
            : AppResources.MainPage_LoadingPrayerTimes;

    public bool IsSearchBoxEnabled
    {
        get
        {
            return !IsLoadingPrayerTimesOrSelectedPlace && CurrentProfile is DynamicProfile;
        }
    }

    public bool IsMainPageEnabled { get; private set => SetProperty(ref field, value); } = false;

    public string PlaceSearchText { get; set => SetProperty(ref field, value, onChanged: OnPlaceSearchTextChanged); }

    /// <summary>Rows shown in the custom search dropdown: favorites, a separator, then normal results.</summary>
    public List<PlaceSearchResultItem> SearchItems { get; set => SetProperty(ref field, value); } = [];

    /// <summary>Whether the search dropdown is currently shown below the search field.</summary>
    public bool IsSearchDropdownVisible { get; set => SetProperty(ref field, value); }

    // last normal search results, kept so focusing the field can re-show the dropdown without re-searching
    private List<BasicPlaceInfo> _lastResults = [];

    #region selected date

    /// <summary>
    /// The day chosen in the date bar; <c>null</c> means the current day, which also keeps following
    /// the current day when the date changes while the app is open.
    /// </summary>
    public LocalDate? SelectedDate { get; private set => SetProperty(ref field, value, onChanged: NotifySelectedDateChanged); }

    /// <summary>When the date was last chosen. After a longer break the app returns to the current day.</summary>
    private Instant _selectedDateChangedAt;

    private static readonly Duration s_selectedDateResetAfter = Duration.FromMinutes(15);

    public bool IsCurrentDaySelected => SelectedDate is null;

    /// <summary>The day that is shown (or about to be shown) for the current profile.</summary>
    public LocalDate DisplayedDate => SelectedDate ?? GetCurrentDate();

    /// <summary>Text of the date bar, e.g. "Heute, Sa. 21.11.2026" or "Mi. 3.12.2026".</summary>
    public string SelectedDateText
    {
        get
        {
            LocalDate currentDate = GetCurrentDate();
            LocalDate displayedDate = DisplayedDate;
            string dateText = displayedDate.ToString("ddd dd.MM.yyyy", CultureInfo.CurrentUICulture);

            int dayDifference = Period.Between(currentDate, displayedDate, PeriodUnits.Days).Days;
            string? relativeDayText = dayDifference switch
            {
                0 => AppResources.MainPage_Date_Today,
                -1 => AppResources.MainPage_Date_Yesterday,
                1 => AppResources.MainPage_Date_Tomorrow,
                _ => null,
            };

            return relativeDayText is null ? dateText : $"{relativeDayText}, {dateText}";
        }
    }

    /// <summary>Two-way bound to the date picker of the date bar.</summary>
    public DateTime SelectedDateTime
    {
        get => DisplayedDate.ToDateTimeUnspecified();
        set => SelectDate(LocalDate.FromDateTime(value));
    }

    public ICommand PreviousDayCommand => new Command(() => SelectDate(DisplayedDate.PlusDays(-1)));
    public ICommand NextDayCommand => new Command(() => SelectDate(DisplayedDate.PlusDays(1)));
    public ICommand CurrentDayCommand => new Command(() => SelectDate(null));

    private LocalDate GetCurrentDate()
    {
        DateTimeZone dateTimeZone = CurrentProfile is Profile profile
            ? profileService.GetDateTimeZone(profile)
            : systemInfoService.GetSystemTimeZone();

        return systemInfoService.GetCurrentInstant().InZone(dateTimeZone).Date;
    }

    private void SelectDate(LocalDate? date)
    {
        // choosing the current day means following the current day
        if (date == GetCurrentDate())
        {
            date = null;
        }

        _selectedDateChangedAt = systemInfoService.GetCurrentInstant();

        if (date == SelectedDate)
        {
            return;
        }

        SelectedDate = date;

        Task.Run(RefreshData);
    }

    private void NotifySelectedDateChanged()
    {
        OnPropertyChanged(nameof(IsCurrentDaySelected));
        OnPropertyChanged(nameof(DisplayedDate));
        OnPropertyChanged(nameof(SelectedDateText));
        OnPropertyChanged(nameof(SelectedDateTime));
    }

    #endregion selected date

    #region loading problems

    /// <summary>
    /// What went wrong while loading the shown times, e.g. a provider that failed or has no times for the day.
    /// Shown as a warning sign; tapping it lists the problems.
    /// </summary>
    public List<LoadingProblem> LoadingProblems { get; private set => SetProperty(ref field, value); } = [];

    public bool HasLoadingProblems => LoadingProblems.Count != 0;

    /// <summary>
    /// The sources whose location data is still being looked up for the place (e.g. a source that
    /// was just unlocked or chosen for the first time). Nothing went wrong there, so they are not
    /// part of <see cref="LoadingProblems"/> but shown as loading; their times appear by themselves.
    /// </summary>
    public List<string> SourcesLoadingLocationData { get; private set => SetProperty(ref field, value); } = [];

    public bool IsLoadingLocationData => SourcesLoadingLocationData.Count != 0;

    public string LoadingLocationDataText =>
        string.Format(CultureInfo.CurrentCulture, AppResources.MainPage_LoadingLocationData, string.Join(", ", SourcesLoadingLocationData));

    /// <summary>The problems as text for the popup, grouped by source and message, with the affected days.</summary>
    public string LoadingProblemsText =>
        string.Join(
            Environment.NewLine + Environment.NewLine,
            LoadingProblems
                .GroupBy(x => (x.Source, x.Message))
                .OrderBy(x => x.Key.Source)
                .Select(group =>
                {
                    string dates = string.Join(
                        ", ",
                        group
                            .Where(x => x.Date is not null)
                            .Select(x => x.Date.Value)
                            .Distinct()
                            .Order()
                            .Select(x => x.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)));

                    string header = string.IsNullOrEmpty(dates) ? group.Key.Source : $"{group.Key.Source} ({dates})";
                    return $"{header}:{Environment.NewLine}{group.Key.Message}";
                }));

    private void SetLoadingProblems(List<LoadingProblem> loadingProblems)
    {
        LoadingProblems = [.. loadingProblems.Where(x => !x.IsStillLoading)];
        OnPropertyChanged(nameof(HasLoadingProblems));
        OnPropertyChanged(nameof(LoadingProblemsText));

        SourcesLoadingLocationData = [.. loadingProblems.Where(x => x.IsStillLoading).Select(x => x.Source).Distinct().Order()];
        OnPropertyChanged(nameof(IsLoadingLocationData));
        OnPropertyChanged(nameof(LoadingLocationDataText));
    }

    private static string GetLoadingProblemMessage(Exception exception) => ProblemMessages.Describe(exception);

    #endregion loading problems

    public string WeeksUntilLabelText
    {
        get
        {
            int weeksUntilRamadan = islamicDateCalculationService.GetWeeksUntilRamadan();
            int weeksUntilHajjSeason = islamicDateCalculationService.GetWeeksUntilHajj();

            List<(int WeeksCount, string Text)> weeksUntilLabelLines = [];
            weeksUntilLabelLines.Add((weeksUntilHajjSeason, string.Format(AppResources.MainPage_WeeksUntilHajj, weeksUntilHajjSeason)));
            weeksUntilLabelLines.Add((weeksUntilRamadan, string.Format(AppResources.MainPage_WeeksUntilRamadan, weeksUntilRamadan)));
            return string.Join(
                Environment.NewLine,
                weeksUntilLabelLines
                    .Where(x => x.WeeksCount < 25)
                    .OrderByDescending(x => x.WeeksCount)
                    .Select(x => x.Text));
        }
    }

    #endregion properties

    #region ICommand

    public ICommand GoToSettingsPageCommand
            => new Command<ETimeSection>(
                async (section) =>
                {
                    if (_isSettingsPageOpening)
                    {
                        return;
                    }

                    // stop loading times and stop loading places
                    _loadingTimesCancellationTokenSource?.Cancel();
                    _placeSearchCancellationTokenSource?.Cancel();

                    try
                    {
                        _isSettingsPageOpening = true;
                        await navigationService.NavigateTo<SettingsHandlerPageViewModel>(CurrentProfile, section);
                    }
                    finally
                    {
                        _isSettingsPageOpening = false;
                    }
                });

    public event Action OnAfterLoadingPrayerTimes_EventTrigger = delegate { };

    #endregion ICommand

    #region public methods

    public async void OnPlaceSearchTextChanged()
    {
        if (!IsValidPlaceSearchText())
        {
            // no (valid) search text yet: drop old results but still offer favorites
            _lastResults = [];
            await BuildSearchItemsAsync([]);
            return;
        }

        _debouncer ??= new Debounce.Core.Debouncer(SearchPlace, intervalMs: 600);
        _debouncer.Debounce();
    }

    /// <summary>Called when the search field gets focus: (re)builds and shows the dropdown (favorites first).</summary>
    public async Task OnSearchFocused()
    {
        await BuildSearchItemsAsync(_lastResults);
    }

    /// <summary>Called when the search field loses focus. Delayed so a row tap can still register first.</summary>
    public void OnSearchUnfocused()
    {
        dispatcher.DispatchDelayed(
            TimeSpan.FromMilliseconds(200),
            () => IsSearchDropdownVisible = false);
    }

    /// <summary>Closes the suggestion dropdown (e.g. when the user taps outside of it).</summary>
    public void CloseSearchDropdown()
    {
        IsSearchDropdownVisible = false;
    }

    /// <summary>Removes a place from the favorites and refreshes the dropdown so the row disappears.</summary>
    public async Task RemoveFavorite(BasicPlaceInfo place)
    {
        if (place is null)
        {
            return;
        }

        try
        {
            await favoritePlacesService.RemoveAsync(place, cancellationToken: default);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Error while removing a favorite place");
            toastMessageService.ShowError(ProblemMessages.Describe(exception));
        }

        await BuildSearchItemsAsync(_lastResults);
    }

    public ICommand SelectPlaceCommand
        => new Command<PlaceSearchResultItem>(item =>
        {
            if (item is null || item.IsSeparator || item.Place is null)
            {
                return;
            }

            IsSearchDropdownVisible = false;
            SelectPlace(item.Place);
        });

    private CancellationTokenSource _placeSearchCancellationTokenSource;

    public async Task<List<BasicPlaceInfo>> PerformPlaceSearch(string searchText)
    {
        logger.LogInformation("Place search triggered with search text '{SearchText}'", searchText);

        var currentTokenSource = new CancellationTokenSource();
        try
        {
            // cancel a previous request, if there is one
            _placeSearchCancellationTokenSource?.Cancel();
            _placeSearchCancellationTokenSource = currentTokenSource;

            string languageCode = systemInfoService.GetSystemCulture().TwoLetterISOLanguageName;
            return await placeService.SearchPlacesAsync(searchText, languageCode, currentTokenSource.Token);
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation("Place search was canceled.");
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Error during place search");
            toastMessageService.ShowError(ProblemMessages.Describe(exception));
        }
        finally
        {
            currentTokenSource?.Dispose();

            if (_placeSearchCancellationTokenSource == currentTokenSource)
            {
                _placeSearchCancellationTokenSource = null;
            }
        }

        return [];
    }

    /// <summary>
    /// The server was updated (e.g. an error in a calculation was fixed), so the times stored before
    /// are deleted and loaded again.
    /// </summary>
    public async Task ReloadAfterServerUpdate()
    {
        // a load that is still running would store old times again; the first one also creates the database
        while (!_firstLoadDone || IsLoadingPrayerTimes)
        {
            await Task.Delay(200);
        }

        logger.LogInformation("The server was updated, all stored times are loaded again");
        await apiAccessService.DeleteStoredTimesAsync(CancellationToken.None);
        await dynamicPrayerTimeProviderManager.ForgetResults(CancellationToken.None);
        await RefreshData();
    }

    public async Task OnActualAppearing()
    {
        // after a longer break the app shows the current day again instead of a day chosen back then
        if (SelectedDate is not null
            && systemInfoService.GetCurrentInstant() - _selectedDateChangedAt > s_selectedDateResetAfter)
        {
            SelectedDate = null;
        }

        // also updates relative texts like "today" after the date changed while the app was in the background
        await dispatcher.DispatchAsync(NotifySelectedDateChanged);

        await RefreshData();
    }

    public async Task CreateNewProfile()
    {
        try
        {
            CancellationToken cancellationToken = default;

            Profile copiedProfile = await profileService.CopyProfile(CurrentProfile, cancellationToken);
            await ReloadProfiles(copiedProfile.ID);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Error while creating a new profile");
            toastMessageService.ShowError(ProblemMessages.Describe(exception));
        }
    }

    public async Task CreateNewMosqueProfile(EMosquePrayerTimeProviderType providerType, string externalID)
    {
        try
        {
            CancellationToken cancellationToken = default;

            // e.g. Mawaqit's numeric "id/11504" from the share text becomes the slug "assunnah-frechen", together
            // with the mosque's name from the mosque app (independent of any language); null when the mosque does not exist
            MosqueIdentity? mosqueIdentity = await mosquePrayerTimeProviderManager.GetMosqueIdentityAsync(providerType, externalID, cancellationToken);

            if (mosqueIdentity is null)
            {
                toastMessageService.ShowError(string.Format(AppResources.MosqueProfile_NotFound, providerType));
                return;
            }

            MosqueProfile newMosqueProfile = await profileService.CreateNewMosqueProfile(providerType, mosqueIdentity.ExternalID, mosqueIdentity.Name, cancellationToken);
            await ReloadProfiles(newMosqueProfile.ID);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Error while creating a new mosque profile");
            toastMessageService.ShowError(ProblemMessages.Describe(exception));
        }
    }

    public async Task DeleteCurrentProfile()
    {
        try
        {
            CancellationToken cancellationToken = default;

            await profileService.DeleteProfile(CurrentProfile, cancellationToken);
            await ReloadProfiles();
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Error while deleting current profile");
            toastMessageService.ShowError(ProblemMessages.Describe(exception));
        }
    }

    public async Task ShowDatabaseTable()
    {
        await navigationService.NavigateTo<DatabaseTablesPageViewModel>();
    }

    public async Task ShowLogs()
    {
        await navigationService.NavigateTo<LogsPageViewModel>();
    }

    /// <summary>Opens the list in which the profiles can be reordered; every stored change is taken over here at once.</summary>
    public async Task ShowProfileOrder()
    {
        int? currentProfileID = CurrentProfile?.ID;
        Func<Task> onOrderChanged = () => ReloadProfiles(currentProfileID ?? 1);

        await navigationService.NavigateTo<ProfileOrderPageViewModel>(onOrderChanged);
    }

    public string GetPrayerTimeConfigDisplayText()
    {
        try
        {
            if (CurrentProfile is not DynamicProfile dynamicProfile)
            {
                return string.Format(AppResources.Common_NotSupportedForProfile, CurrentProfile?.GetType().Name ?? "NULL");
            }

            return profileOverviewTextService.GetTimeConfigurationText(dynamicProfile);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Error while deleting current profile");
            toastMessageService.ShowError(ProblemMessages.Describe(exception));

            return string.Format(AppResources.Common_ErrorWithMessage, exception.Message);
        }
    }

    public string GetLocationDataDisplayText()
    {
        try
        {
            if (CurrentProfile is not DynamicProfile dynamicProfile)
            {
                return string.Format(AppResources.Common_NotSupportedForProfile, CurrentProfile?.GetType().Name ?? "NULL");
            }

            return profileOverviewTextService.GetLocationDataText(dynamicProfile);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Error while deleting current profile");
            toastMessageService.ShowError(ProblemMessages.Describe(exception));

            return string.Format(AppResources.Common_ErrorWithMessage, exception.Message);
        }
    }

    /// <summary>
    /// The coordinates the location overview shows (those of Muwaqqit, the only source working with
    /// coordinates), or <c>null</c> when the current profile has none.
    /// </summary>
    public (decimal Latitude, decimal Longitude)? GetLocationCoordinates()
    {
        if (CurrentProfile is not DynamicProfile dynamicProfile
            || profileService.GetLocationConfig(dynamicProfile, EDynamicPrayerTimeProviderType.Muwaqqit) is not MuwaqqitLocationData muwaqqitLocationData)
        {
            return null;
        }

        return (muwaqqitLocationData.Latitude, muwaqqitLocationData.Longitude);
    }

    /// <summary>
    /// Opens the coordinates in the map app of the device. The geo URI lets the user pick any installed
    /// map app; Google Maps in the browser is the fallback for devices without one.
    /// </summary>
    public async Task OpenCoordinatesInMapApp(decimal latitude, decimal longitude)
    {
        string coordinates = string.Create(CultureInfo.InvariantCulture, $"{latitude},{longitude}");

        if (await Launcher.Default.TryOpenAsync(new Uri($"geo:{coordinates}?q={coordinates}")))
        {
            return;
        }

        await browser.OpenAsync(new Uri($"https://www.google.com/maps/search/?api=1&query={coordinates}"));
    }

    public Task ChangeProfileName(string newProfileName)
    {
        CancellationToken cancellationToken = default;

        try
        {
            if (CurrentProfile != null)
            {
                Task task = profileService.ChangeProfileName(CurrentProfile, newProfileName, cancellationToken);
                OnPropertyChanged(nameof(CurrentProfile));
                return task;
            }
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Error while changing the name of a profile");
            toastMessageService.ShowError(ProblemMessages.Describe(exception));
        }

        return Task.CompletedTask;
    }

    public Task OpenMosqueInternetPage()
    {
        if (CurrentProfile is not MosqueProfile mosque)
        {
            return Task.CompletedTask;
        }

        string url = mosque.MosqueProviderType switch
        {
            EMosquePrayerTimeProviderType.Mawaqit => $"https://mawaqit.net/de/{mosque.ExternalID}",
            EMosquePrayerTimeProviderType.MyMosq => $"https://mymosq.com/mosque/{mosque.ExternalID}",
            _ => null
        };

        if (string.IsNullOrWhiteSpace(url))
        {
            return Task.CompletedTask;
        }

        return browser.OpenAsync(new Uri(url));
    }

    public async Task ReloadAfterConfigurationImport()
    {
        await ReloadProfiles();
        await RefreshData();
    }

    /// <summary>
    /// After a provider was unlocked on this device: its location data is looked up for the places
    /// of all profiles right away (in the background), so it is there before a time uses it.
    /// </summary>
    public async Task ReloadAfterUnlock()
    {
        await dynamicPrayerTimeProviderManager.StartMissingLocationDataLookups(cancellationToken: default);
        await ReloadAfterConfigurationImport();
    }

    #endregion public methods

    #region private methods

    private async void SearchPlace()
    {
        if (!IsValidPlaceSearchText())
        {
            return;
        }

        List<BasicPlaceInfo> results = await PerformPlaceSearch(PlaceSearchText);
        await BuildSearchItemsAsync(results);
    }

    /// <summary>
    /// Loads the favorites from the database and then builds the dropdown rows on the UI thread.
    /// </summary>
    private async Task BuildSearchItemsAsync(List<BasicPlaceInfo> results)
    {
        List<FavoritePlace> favorites = await favoritePlacesService.GetFavoritesAsync(cancellationToken: default);

        // building touches bound collections, so make sure it runs on the UI thread
        await dispatcher.DispatchAsync(() => BuildSearchItems(results, favorites));
    }

    /// <summary>
    /// Builds the dropdown rows: matching favorites first, a separator, then the normal results.
    /// With no search text, all favorites are offered so they are available right at the start of a search.
    /// </summary>
    private void BuildSearchItems(List<BasicPlaceInfo> results, List<FavoritePlace> favorites)
    {
        _lastResults = results ?? [];
        string search = (PlaceSearchText ?? string.Empty).Trim();

        List<FavoritePlace> shownFavorites =
            string.IsNullOrWhiteSpace(search)
                ? favorites
                : [.. favorites.Where(f => f.DisplayText.Contains(search, StringComparison.OrdinalIgnoreCase))];

        HashSet<string> favoriteKeys = [.. shownFavorites.Select(f => f.DisplayText)];
        List<BasicPlaceInfo> normalResults =
            [.. _lastResults
                .Where(r => !favoriteKeys.Contains(r.DisplayText))
                .GroupBy(r => r.DisplayText)
                .Select(g => g.First())
                .OrderBy(r => r.DisplayText)
                .Take(7)];

        var items = new List<PlaceSearchResultItem>();

        foreach (FavoritePlace favorite in shownFavorites)
        {
            items.Add(new PlaceSearchResultItem { DisplayText = favorite.DisplayText, IsFavorite = true, Place = favorite });
        }

        if (shownFavorites.Count > 0 && normalResults.Count > 0)
        {
            items.Add(new PlaceSearchResultItem { IsSeparator = true, DisplayText = AppResources.MainPage_SearchResults });
        }

        foreach (BasicPlaceInfo result in normalResults)
        {
            items.Add(new PlaceSearchResultItem { DisplayText = result.DisplayText, IsFavorite = false, Place = result });
        }

        SearchItems = items;
        IsSearchDropdownVisible = items.Count > 0;
    }

    private bool IsValidPlaceSearchText()
    {
        return !string.IsNullOrWhiteSpace(PlaceSearchText)
            && PlaceSearchText.Replace(" ", string.Empty).Length > 4;
    }

    private async Task ReloadProfiles(int selectedProfile = 1)
    {
        List<Profile> profiles = await profileService.GetProfiles(cancellationToken: default);

        bool oldValue = _suspendOnCurrentProfileWithModelChanged;
        try
        {
            _suspendOnCurrentProfileWithModelChanged = true;
            ProfilesWithModel = [.. profiles.Select(prayerTimeViewModelFactory.Create)];
        }
        finally
        {
            _suspendOnCurrentProfileWithModelChanged = oldValue;
        }

        CurrentProfileWithModel =
            ProfilesWithModel.FirstOrDefault(x => x.Profile.ID == selectedProfile)
            ?? CurrentProfileWithModel
            ?? ProfilesWithModel.First();
    }

    // concurrent loading is prevent in that subsequent loading requests are ignored when a previous one is currently running
    // but that one can be cancelled by things like leaving the page
    private long _isLoadPrayerTimesRunningInterlockedInt = 0;  // 0 for false, 1 for true
    private CancellationTokenSource _loadingTimesCancellationTokenSource;
    private bool _firstLoadDone = false;
    private bool _wasColdStart = false;

    private async Task RefreshData()
    {
        string refreshCallID = DebugUtil.GenerateDebugID();
        logger.LogInformation("Refreshing data started. ({RefreshCallID})", refreshCallID);

        IPrayerTimeViewModel? refreshedProfileWithModel = null;
        bool wasCanceled = false;

        try
        {
            if (!appInitializer.IsInitialized)
            {
                await OnBeforeFirstLoad();
            }

            try
            {
                Profile? currentProfile = CurrentProfile;

                if (currentProfile is null || Interlocked.CompareExchange(ref _isLoadPrayerTimesRunningInterlockedInt, 1, 0) == 1)
                {
                    return;
                }

                IsLoadingPrayerTimes = true;

                _loadingTimesCancellationTokenSource?.Cancel();
                _loadingTimesCancellationTokenSource?.Dispose();
                _loadingTimesCancellationTokenSource = new CancellationTokenSource();

                DateTimeZone dateTimeZone = profileService.GetDateTimeZone(currentProfile);
                ZonedDateTime now = systemInfoService.GetCurrentInstant().InZone(dateTimeZone);
                LocalDate? selectedDate = SelectedDate;

                ZonedDateTime zonedDateTime = selectedDate is LocalDate date && date != now.Date
                    ? date.AtStartOfDayInZone(dateTimeZone)
                    : now;

                refreshedProfileWithModel = CurrentProfileWithModel;
                await refreshedProfileWithModel.RefreshData(zonedDateTime, isCurrentDay: zonedDateTime.Date == now.Date, _loadingTimesCancellationTokenSource.Token);
                SetLoadingProblems(GetLoadingProblems(refreshedProfileWithModel));

                OnAfterLoadingPrayerTimes_EventTrigger?.Invoke();
            }
            finally
            {
                Interlocked.Exchange(ref _isLoadPrayerTimesRunningInterlockedInt, 0);  // Reset the flag to allow future runs
                IsLoadingPrayerTimes = false;
            }
        }
        catch (OperationCanceledException)
        {
            wasCanceled = true;
            logger.LogInformation("Loading times was canceled. ({RefreshCallID})", refreshCallID);
        }
        catch (PrayerTimesNotAvailableForDateException exception)
        {
            logger.LogInformation("{ProviderName} provides no times for {Date}. ({RefreshCallID})", exception.ProviderName, exception.Date, refreshCallID);
            SetLoadingProblems([new LoadingProblem(exception.ProviderName, exception.Date, GetLoadingProblemMessage(exception))]);
        }
        catch (Exception exception) when (refreshedProfileWithModel?.Profile is MosqueProfile mosqueProfile)
        {
            // the mosque app failed: shown behind the warning sign like the failures of the calculation sources
            logger.LogError(exception,
                "Error while loading the mosque times. ({RefreshCallID})", refreshCallID);
            SetLoadingProblems([new LoadingProblem(mosqueProfile.MosqueProviderType.ToString(), refreshedProfileWithModel.DisplayedDate, GetLoadingProblemMessage(exception))]);
        }
        catch (Exception exception)
        {
            logger.LogError(exception,
                "Error during refreshData. ({RefreshCallID})", refreshCallID);
            toastMessageService.ShowError(ProblemMessages.Describe(exception));
        }
        finally
        {
            // has to happen even when the loading sequence failed or was skipped because
            // otherwise the main page stays disabled and the app is stuck on the loading screen
            if (!_firstLoadDone)
            {
                _firstLoadDone = true;
                OnAfterFirstLoad();
            }
        }

        logger.LogInformation("Refreshing data finished. ({RefreshCallID})", refreshCallID);

        // another day was chosen while the times were loading (that request was skipped), so load that day now
        if (!wasCanceled
            && refreshedProfileWithModel is not null
            && refreshedProfileWithModel == CurrentProfileWithModel
            && refreshedProfileWithModel.DisplayedDate != DisplayedDate)
        {
            await RefreshData();
        }
    }

    private static List<LoadingProblem> GetLoadingProblems(IPrayerTimeViewModel prayerTimeViewModel)
    {
        // the mosque times either load completely or throw (handled in RefreshData)
        if (prayerTimeViewModel is not DynamicPrayerTimeViewModel dynamicPrayerTimeViewModel)
        {
            return [];
        }

        // the neighbouring days are part of it as well: the times around midnight (e.g. the end of Isha) come from them
        return
            [.. (dynamicPrayerTimeViewModel.CalculationErrors ?? [])
                .Select(x => new LoadingProblem(
                    // the derived times belong to no provider
                    x.DynamicPrayerTimeProviderType == EDynamicPrayerTimeProviderType.None
                        ? ExternalServiceException.FindIn(x.Exception)?.ServiceName ?? string.Empty
                        : x.DynamicPrayerTimeProviderType.ToString(),
                    x.Date,
                    GetLoadingProblemMessage(x.Exception),
                    ProblemMessages.IsStillLoading(x.Exception)))];
    }

    private bool _isSubscribedToLocationDataCompletion;

    /// <summary>
    /// The manager is a singleton while this view model is not (a recreated activity gets a new one),
    /// so the subscription must not keep an old view model alive: it removes itself once it is collected.
    /// Static, so the handler does not capture <c>this</c>.
    /// </summary>
    private static void SubscribeWeaklyToLocationDataCompletion(MainPageViewModel viewModel, IDynamicPrayerTimeProviderManager manager)
    {
        var weakViewModel = new WeakReference<MainPageViewModel>(viewModel);

        void Handler(int profileID)
        {
            if (weakViewModel.TryGetTarget(out MainPageViewModel? target))
            {
                target.OnMissingLocationDataCompleted(profileID);
            }
            else
            {
                manager.MissingLocationDataCompleted -= Handler;
            }
        }

        manager.MissingLocationDataCompleted += Handler;
    }

    /// <summary>
    /// Self-healing: location data that was missing for the place (e.g. because a service refused
    /// requests when the place was selected) was found in the background, so the shown times are
    /// reloaded without the user having to select the place again.
    /// </summary>
    private void OnMissingLocationDataCompleted(int profileID)
    {
        if (CurrentProfile is not DynamicProfile currentProfile || currentProfile.ID != profileID)
        {
            // other profiles get the data with their next calculation anyway
            return;
        }

        Task.Run(async () =>
        {
            try
            {
                logger.LogInformation("Missing location data of the shown profile {ProfileID} was completed, reloading the times", profileID);

                // the shown profile object gets the completed location data as well (e.g. for the settings page)
                if (await profileService.GetUntrackedReferenceOfProfile(profileID, cancellationToken: default) is DynamicProfile reloadedProfile)
                {
                    currentProfile.LocationConfigs = reloadedProfile.LocationConfigs;
                }

                await RefreshData();
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Error while reloading the times after completed location data of profile {ProfileID}", profileID);
            }
        });
    }

    private async Task OnBeforeFirstLoad()
    {
        // the AppInitializer is a singleton, so it is only uninitialized when this process is fresh,
        // which means this is a real app start and not just a recreated activity of a long living process
        _wasColdStart = !appInitializer.IsInitialized;
        await appInitializer.InitializeAsync();

        if (!_isSubscribedToLocationDataCompletion)
        {
            _isSubscribedToLocationDataCompletion = true;
            SubscribeWeaklyToLocationDataCompletion(this, dynamicPrayerTimeProviderManager);
        }

        bool oldValue = _suspendOnCurrentProfileWithModelChanged;
        try
        {
            _suspendOnCurrentProfileWithModelChanged = true;
            await ReloadProfiles();
        }
        finally
        {
            _suspendOnCurrentProfileWithModelChanged = oldValue;
        }

        // Every profile gets the location data of every provider, whichever provider its times
        // use. What is missing (a provider that came with an update) is looked up in the background
        // at the start, also for the profiles that are not shown.
        try
        {
            await dynamicPrayerTimeProviderManager.StartMissingLocationDataLookups(cancellationToken: default);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Error while starting the lookups of missing location data");
        }
    }

    private void OnAfterFirstLoad()
    {
        try
        {
            // initial value is false and things like scroll actions before the first
            // loading sequence is through lead to weird exceptions from within the MAUI CarouselView code itself
            // so blocking the UI generally prevents edge cases like that
            IsMainPageEnabled = true;

            double startUpTimeMS = (DateTime.Now - MauiProgram.StartDateTime).TotalMilliseconds;

            // the duration limit covers the case of the process being restarted headlessly (e.g. by the
            // summary notification service) and the user only entering the app much later, which would
            // otherwise report an astronomically high start up time
            if (_wasColdStart && startUpTimeMS < 60_000)
            {
                toastMessageService.Show(string.Format(AppResources.MainPage_StartUpTime, startUpTimeMS.ToString("N0")));
            }
            dispatcher.Dispatch(async () =>
            {
                // the welcome notice comes first, before the notification permission and the battery optimization hint
                try
                {
                    await welcomeService.ShowIfNotConfirmedAsync();
                }
                catch (Exception exception)
                {
                    logger.LogError(exception, "Error while showing the welcome notice");
                }

                await prayerTimeNotificationManager.StartPrayerTimeSummaryNotification();
            });
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Error during onAfterFirstLoad");
            toastMessageService.ShowError(ProblemMessages.Describe(exception));
        }
    }

    // TODO use different approach
    private bool _suspendOnCurrentProfileWithModelChanged = false;

    private async void OnCurrentProfileWithModelChanged()
    {
        OnPropertyChanged(nameof(IsSearchBoxEnabled));

        if (_suspendOnCurrentProfileWithModelChanged || CurrentProfileWithModel == null)
        {
            return;
        }

        await RefreshData();
    }

    private void SelectPlace(BasicPlaceInfo selectedPlace)
    {
        if (selectedPlace is null)
        {
            return;
        }

        logger.LogInformation("Place '{SelectedPlace}' was selected", selectedPlace.DisplayText);

        Task.Run(async () =>
        {
            if (CurrentProfile is not DynamicProfile currentProfile)
            {
                return;
            }

            await dispatcher.DispatchAsync(() => ResetPlaceInput());

            try
            {
                IsLoadingSelectedPlace = true;

                ProfilePlaceInfo completePlaceInfo = await placeService.GetTimezoneInfo(selectedPlace, cancellationToken: default);

                List<LocationLookupResult> locationLookupResults = await profileService.UpdateLocationConfig(
                    currentProfile,
                    completePlaceInfo,
                    cancellationToken: default);

                // notify UI for updates
                await dispatcher.DispatchAsync(() => OnPropertyChanged(nameof(CurrentProfile)));

                // which sources have no location data and why, e.g. "Semerkand (LocationIQ meldet zu viele Anfragen (HTTP 429))";
                // the details and the automatic retries show up behind the warning sign once the times are loaded
                List<LocationLookupResult> missingLocationData = [.. locationLookupResults.Where(x => !x.IsFound).OrderBy(x => x.Provider.ToString())];
                if (missingLocationData.Count != 0)
                {
                    logger.LogWarning(
                        "Location data missing for '{Place}': {@MissingLocationData}",
                        completePlaceInfo.DisplayText,
                        missingLocationData.Select(x => $"{x.Provider}: {x.Error?.Message ?? "place unknown"}").ToList());

                    toastMessageService.ShowWarning(string.Format(
                        AppResources.MainPage_LocationInformationMissing,
                        string.Join(", ", missingLocationData.Select(x => $"{x.Provider} ({ProblemMessages.DescribeLookupFailureShort(x.Error)})"))));
                }

                // offer to save the just selected place as a favorite (only if it is not one already)
                if (!await favoritePlacesService.IsFavoriteAsync(selectedPlace, cancellationToken: default))
                {
                    toastMessageService.ShowAction(
                        text: string.Format(AppResources.MainPage_AddFavoriteQuestion, selectedPlace.City),
                        actionText: AppResources.MainPage_AddFavoriteAction,
                        action: async () =>
                        {
                            try
                            {
                                await favoritePlacesService.AddAsync(selectedPlace, cancellationToken: default);
                            }
                            catch (Exception exception)
                            {
                                logger.LogError(exception, "Error while adding a favorite place");
                                toastMessageService.ShowError(ProblemMessages.Describe(exception));
                            }
                        },
                        duration: TimeSpan.FromSeconds(5));
                }
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Error during place selection");
                toastMessageService.ShowError(ProblemMessages.Describe(exception));
            }
            finally
            {
                IsLoadingSelectedPlace = false;
            }

            await RefreshData();
        });
    }

    private void ResetPlaceInput(bool resetPlaceSearchText = true)
    {
        if (resetPlaceSearchText)
        {
            PlaceSearchText = string.Empty;
        }

        _lastResults = [];
        SearchItems = [];
        IsSearchDropdownVisible = false;
    }

    #endregion private methods
}

/// <summary>A problem while loading the shown times: which source, for which day and what went wrong.</summary>
/// <param name="IsStillLoading">Not a problem: the location data of the source is still being looked up.</param>
public record LoadingProblem(string Source, LocalDate? Date, string Message, bool IsStillLoading = false);
