using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls.Shapes;
using PrayerTimeEngine.Core.Domain.ApiAccess;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Management;
using PrayerTimeEngine.Presentation.Localization;
using PrayerTimeEngine.Presentation.Services;
using PrayerTimeEngine.Services;

namespace PrayerTimeEngine.Presentation.Pages.ApiToken;

/// <summary>
/// Asks for the access token of the API. Lies over the main page and only closes once the API has
/// accepted a token, because without one there is nothing the app could show.
/// </summary>
public sealed partial class ApiTokenPage : ContentPage
{
    private readonly IApiAccessService _apiAccessService;
    private readonly IDynamicPrayerTimeProviderManager _dynamicPrayerTimeProviderManager;
    private readonly IAppInitializer _appInitializer;
    private readonly ILogger<ApiTokenPage> _logger;

    private readonly Entry _tokenEntry;
    private readonly Label _problemLabel;
    private readonly Button _continueButton;
    private readonly ActivityIndicator _spinner;

    public ApiTokenPage(
            IApiAccessService apiAccessService,
            IDynamicPrayerTimeProviderManager dynamicPrayerTimeProviderManager,
            IAppInitializer appInitializer,
            ILogger<ApiTokenPage> logger
        )
    {
        _apiAccessService = apiAccessService;
        _dynamicPrayerTimeProviderManager = dynamicPrayerTimeProviderManager;
        _appInitializer = appInitializer;
        _logger = logger;

        BackgroundColor = AppColors.Background;

        // filled when the API has refused a token that worked before
        string lastToken = apiAccessService.LastToken;

        _tokenEntry = new Entry
        {
            Text = lastToken,
            Placeholder = AppResources.Token_Placeholder,
            PlaceholderColor = AppColors.TextMuted,
            TextColor = AppColors.Text,
            FontSize = 15,
            IsSpellCheckEnabled = false,
            IsTextPredictionEnabled = false,
            ReturnType = ReturnType.Done,
        };
        _tokenEntry.Completed += async (_, _) => await CheckTokenAsync();

        _problemLabel = new Label
        {
            Text = lastToken.Length == 0 ? string.Empty : AppResources.Token_Invalid,
            FontSize = 14,
            TextColor = AppColors.CurrentTime,
            HorizontalTextAlignment = TextAlignment.Center,
        };

        _continueButton = new Button
        {
            Text = AppResources.Token_Continue,
            FontSize = 16,
            FontAttributes = FontAttributes.Bold,
            TextColor = AppColors.Background,
            BackgroundColor = AppColors.Accent,
            CornerRadius = 14,
            HeightRequest = 50,
        };
        _continueButton.Clicked += async (_, _) => await CheckTokenAsync();

        _spinner = new ActivityIndicator { Color = AppColors.Accent, HeightRequest = 28 };

        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = new Thickness(28),
                Spacing = 16,
                MaximumWidthRequest = 440,
                VerticalOptions = LayoutOptions.Center,
                Children =
                {
                    new Label { Text = "🔑", FontSize = 40, HorizontalTextAlignment = TextAlignment.Center },
                    new Label
                    {
                        Text = AppResources.Token_Title,
                        FontSize = 21,
                        FontAttributes = FontAttributes.Bold,
                        TextColor = AppColors.Text,
                        HorizontalTextAlignment = TextAlignment.Center,
                    },
                    new Label
                    {
                        Text = AppResources.Token_Text,
                        FontSize = 15,
                        LineHeight = 1.2,
                        TextColor = AppColors.TextMuted,
                        HorizontalTextAlignment = TextAlignment.Center,
                    },
                    new Border
                    {
                        BackgroundColor = AppColors.Card,
                        Stroke = AppColors.Border,
                        StrokeShape = new RoundRectangle { CornerRadius = 14 },
                        Padding = new Thickness(12, 2),
                        Content = _tokenEntry,
                    },
                    _problemLabel,
                    _continueButton,
                    _spinner,
                }
            }
        };
    }

    /// <summary>The back button does not lead around the token.</summary>
    protected override bool OnBackButtonPressed() => true;

    private async Task CheckTokenAsync()
    {
        if (!_continueButton.IsEnabled)
        {
            return;
        }

        string token = _tokenEntry.Text ?? string.Empty;
        _problemLabel.Text = string.Empty;
        _continueButton.IsEnabled = false;
        _spinner.IsRunning = true;

        try
        {
            if (!await Task.Run(() => _apiAccessService.TryUseTokenAsync(token, CancellationToken.None)))
            {
                _problemLabel.Text = AppResources.Token_Invalid;
                return;
            }

            // with a token that was refused in between, the failures since then must not delay the next load;
            // on the first start there are none yet (and no database either)
            if (_appInitializer.IsInitialized)
            {
                await Task.Run(() => _dynamicPrayerTimeProviderManager.ForgetResults(CancellationToken.None));
            }

            // the main page appears again and loads the times
            await Navigation.PopModalAsync();
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Error while checking the access token");
            _problemLabel.Text = ProblemMessages.Describe(exception);

            if (_apiAccessService.IsAppOutdated)
            {
                await Navigation.PushModalAsync(MauiProgram.ServiceProvider.GetRequiredService<UpdateRequiredPage>(), animated: false);
            }
        }
        finally
        {
            _continueButton.IsEnabled = true;
            _spinner.IsRunning = false;
        }
    }
}
