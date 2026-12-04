using CommunityToolkit.Maui.Views;
using Microsoft.Maui.Controls.Shapes;
using PrayerTimeEngine.Presentation.Localization;

namespace PrayerTimeEngine.Presentation.Popups;

/// <summary>
/// Tells the user that a newer version of the app has been released. It cannot be tapped away:
/// it stays until the user skips the version. Opening the download page leaves it open.
/// Returns <c>true</c> when the user skips the version.
/// </summary>
public sealed partial class UpdateAvailablePopup : Popup<bool>
{
    private const double CORNER_RADIUS = 22;

    public UpdateAvailablePopup(string installedVersion, string newVersion, Func<Task> openDownloadPage)
    {
        BackgroundColor = AppColors.Card;
        Padding = new Thickness(0);
        Margin = new Thickness(24);

        Content = new VerticalStackLayout
        {
            WidthRequest = 320,
            Padding = new Thickness(24, 28, 24, 16),
            Spacing = 0,
            Children =
            {
                new Label
                {
                    Text = AppResources.UpdateCheck_Title,
                    FontSize = 20,
                    FontAttributes = FontAttributes.Bold,
                    TextColor = AppColors.Text,
                    HorizontalTextAlignment = TextAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 8),
                },
                new Label
                {
                    Text = string.Format(AppResources.UpdateCheck_Message, installedVersion, newVersion),
                    FontSize = 15,
                    LineHeight = 1.25,
                    TextColor = AppColors.TextMuted,
                    HorizontalTextAlignment = TextAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 24),
                },
                new Button
                {
                    Text = AppResources.UpdateCheck_OpenDownloadPage,
                    FontSize = 16,
                    FontAttributes = FontAttributes.Bold,
                    TextColor = AppColors.Background,
                    BackgroundColor = AppColors.Accent,
                    CornerRadius = 14,
                    HeightRequest = 50,
                    // the popup stays open
                    Command = new Command(async () => await openDownloadPage()),
                },
                new Button
                {
                    Text = AppResources.UpdateCheck_SkipVersion,
                    FontSize = 15,
                    TextColor = AppColors.TextMuted,
                    BackgroundColor = Colors.Transparent,
                    BorderWidth = 0,
                    HeightRequest = 46,
                    Margin = new Thickness(0, 6, 0, 0),
                    Command = new Command(async () => await CloseAsync(true)),
                },
            }
        };
    }

    /// <summary>Overlay and shape of the popup, to be passed to <c>ShowPopupAsync</c>.</summary>
    public static CommunityToolkit.Maui.PopupOptions CreatePopupOptions()
    {
        return new CommunityToolkit.Maui.PopupOptions
        {
            // only the buttons count
            CanBeDismissedByTappingOutsideOfPopup = false,
            PageOverlayColor = Color.FromRgba(0, 0, 0, 0.6),
            Shape = new RoundRectangle
            {
                CornerRadius = CORNER_RADIUS,
                Stroke = AppColors.Border,
                StrokeThickness = 1
            }
        };
    }
}
