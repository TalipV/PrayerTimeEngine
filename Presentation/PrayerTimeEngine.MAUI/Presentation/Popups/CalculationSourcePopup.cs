using CommunityToolkit.Maui.Markup;
using CommunityToolkit.Maui.Views;
using Microsoft.Maui.Controls.Shapes;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;
using PrayerTimeEngine.Presentation.Pages.Settings.SettingsContent;

namespace PrayerTimeEngine.Presentation.Popups;

/// <summary>
/// The choice of the calculation source of a time, in the app palette: all sources on one sheet,
/// each with the link to the website of whoever provides it. Tapping a source selects it and
/// closes the popup; tapping a link only opens the website.
/// </summary>
public sealed partial class CalculationSourcePopup : Popup
{
    private const double CORNER_RADIUS = 18;

    public CalculationSourcePopup(string title, IReadOnlyList<CalculationSourceOption> options)
    {
        BackgroundColor = AppColors.Card;
        Padding = new Thickness(0);
        Margin = new Thickness(16, 24);

        var titleLabel = new Label
        {
            Text = title,
            FontSize = 20,
            FontAttributes = FontAttributes.Bold,
            TextColor = AppColors.Text,
            VerticalOptions = LayoutOptions.Center
        };

        var closeButton = new Label
        {
            Text = "✕",
            FontSize = 18,
            TextColor = AppColors.TextMuted,
            Padding = new Thickness(12, 4),
            VerticalOptions = LayoutOptions.Center
        };
        closeButton.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(async () => await CloseAsync()) });

        var header = new Grid
        {
            Padding = new Thickness(20, 18, 8, 10),
            ColumnDefinitions = Columns.Define(GridLength.Star, GridLength.Auto)
        };
        header.Add(titleLabel, column: 0);
        header.Add(closeButton, column: 1);

        var list = new VerticalStackLayout { Spacing = 6, Padding = new Thickness(14, 0, 14, 16) };
        BindableLayout.SetItemTemplate(list, new DataTemplate(CreateCalculationSourceRow));
        BindableLayout.SetItemsSource(list, options);

        double maximumHeight = DeviceDisplay.MainDisplayInfo.Height / DeviceDisplay.MainDisplayInfo.Density * 0.8;

        Content = new VerticalStackLayout
        {
            WidthRequest = 340,
            Children =
            {
                header,
                new ScrollView
                {
                    MaximumHeightRequest = maximumHeight - 80,
                    Content = list
                }
            }
        };
    }

    private async void OnSourceTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: CalculationSourceOption option })
        {
            option.SelectCommand.Execute(null);
        }

        await CloseAsync();
    }

    /// <summary>
    /// One calculation source: a selectable field with a radio mark and the name, and to its right
    /// a short link to the provider's website, so the user sees who is behind the source. The link
    /// sits outside the selectable field, so tapping it does not also select the source.
    /// </summary>
    private Grid CreateCalculationSourceRow()
    {
        Ellipse radioDot = new Ellipse
        {
            WidthRequest = 8,
            HeightRequest = 8,
            Fill = AppColors.Accent,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center
        }
        .Bind(IsVisibleProperty, nameof(CalculationSourceOption.IsSelected));

        var radioMark = new Grid
        {
            WidthRequest = 18,
            HeightRequest = 18,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                new Ellipse
                {
                    StrokeThickness = 2,
                    WidthRequest = 18,
                    HeightRequest = 18
                }
                .Bind(Shape.StrokeProperty, nameof(CalculationSourceOption.IsSelected),
                    convert: (bool isSelected) => (Brush)(isSelected ? AppColors.Accent : AppColors.TextMuted)),
                radioDot
            }
        };

        Label nameLabel = new Label
        {
            TextColor = AppColors.Text,
            FontSize = 15,
            VerticalOptions = LayoutOptions.Center
        }
        .Bind(Label.TextProperty, nameof(CalculationSourceOption.Name));

        var selectableContent = new Grid
        {
            ColumnSpacing = 10,
            ColumnDefinitions = Columns.Define(GridLength.Auto, GridLength.Star)
        };
        selectableContent.Add(radioMark, column: 0);
        selectableContent.Add(nameLabel, column: 1);

        Border selectableField = new Border
        {
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Padding = new Thickness(12, 10),
            Content = selectableContent
        }
        .Bind(Border.BackgroundColorProperty, nameof(CalculationSourceOption.IsSelected),
            convert: (bool isSelected) => isSelected ? AppColors.Card : AppColors.Surface)
        .Bind(Border.StrokeProperty, nameof(CalculationSourceOption.IsSelected),
            convert: (bool isSelected) => (Brush)(isSelected ? AppColors.Accent : AppColors.Border));
        var selectTap = new TapGestureRecognizer();
        selectTap.Tapped += OnSourceTapped;
        selectableField.GestureRecognizers.Add(selectTap);

        Label websiteLink = new Label
        {
            TextColor = AppColors.Accent,
            FontSize = 13,
            TextDecorations = TextDecorations.Underline,
            VerticalOptions = LayoutOptions.Center,
            // a larger touch target than the small text alone
            Padding = new Thickness(4, 10)
        }
        .Bind(Label.TextProperty, nameof(CalculationSourceOption.WebsiteText))
        .Bind(IsVisibleProperty, nameof(CalculationSourceOption.HasWebsite));
        websiteLink.GestureRecognizers.Add(
            new TapGestureRecognizer()
            .Bind(TapGestureRecognizer.CommandProperty, nameof(CalculationSourceOption.OpenWebsiteCommand)));

        var row = new Grid
        {
            ColumnSpacing = 10,
            ColumnDefinitions = Columns.Define(GridLength.Star, GridLength.Auto)
        };
        row.Add(selectableField, column: 0);
        row.Add(websiteLink, column: 1);

        return row;
    }

    /// <summary>Overlay and shape of the popup, to be passed to <c>ShowPopupAsync</c>.</summary>
    public static CommunityToolkit.Maui.PopupOptions CreatePopupOptions()
    {
        return new CommunityToolkit.Maui.PopupOptions
        {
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
