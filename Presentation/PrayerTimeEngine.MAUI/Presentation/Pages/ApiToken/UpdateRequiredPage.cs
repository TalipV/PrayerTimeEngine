using PrayerTimeEngine.Presentation.Localization;
using PrayerTimeEngine.Presentation.Services;

namespace PrayerTimeEngine.Presentation.Pages.ApiToken;

/// <summary>
/// The API no longer works with this version of the app (<c>AppVersionMiddleware.MinimumAppVersion</c> on the
/// server). Lies over everything and cannot be closed: only the update helps.
/// </summary>
public sealed partial class UpdateRequiredPage : ContentPage
{
    public UpdateRequiredPage(UpdateCheckService updateCheckService)
    {
        BackgroundColor = AppColors.Background;

        var downloadButton = new Button
        {
            Text = AppResources.UpdateCheck_OpenDownloadPage,
            FontSize = 16,
            FontAttributes = FontAttributes.Bold,
            TextColor = AppColors.Background,
            BackgroundColor = AppColors.Accent,
            CornerRadius = 14,
            HeightRequest = 50,
        };
        downloadButton.Clicked += async (_, _) => await updateCheckService.OpenDownloadPageAsync();

        Content = new VerticalStackLayout
        {
            Padding = new Thickness(28),
            Spacing = 16,
            MaximumWidthRequest = 440,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Label
                {
                    Text = AppResources.UpdateRequired_Title,
                    FontSize = 21,
                    FontAttributes = FontAttributes.Bold,
                    TextColor = AppColors.Text,
                    HorizontalTextAlignment = TextAlignment.Center,
                },
                new Label
                {
                    Text = string.Format(AppResources.UpdateRequired_Text, AppInfo.Current.VersionString),
                    FontSize = 15,
                    LineHeight = 1.2,
                    TextColor = AppColors.TextMuted,
                    HorizontalTextAlignment = TextAlignment.Center,
                },
                downloadButton,
            }
        };
    }

    protected override bool OnBackButtonPressed() => true;
}
