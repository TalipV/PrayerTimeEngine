using CommunityToolkit.Maui.Markup;
using Microsoft.Maui.Controls.Shapes;
using PrayerTimeEngine.Presentation.Localization;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace PrayerTimeEngine.Presentation.Pages.ProfileOrder;

/// <summary>
/// The profiles as a list. A profile is moved by holding it (e.g. at the grip on the left) and dragging it
/// to its new place; the new order is stored as soon as it is dropped.
/// </summary>
public class ProfileOrderPage : ContentPage
{
    private readonly ProfileOrderPageViewModel _viewModel;

    public ProfileOrderPage(ProfileOrderPageViewModel viewModel)
    {
        _viewModel = viewModel;
        BindingContext = viewModel;
        Title = AppResources.ProfileOrder_Title;
        BackgroundColor = AppColors.Background;

        var contentGrid = new Grid
        {
            RowDefinitions = Rows.Define(GridLength.Auto, GridLength.Star),
            RowSpacing = 10,
            Padding = new Thickness(10),
        };

        contentGrid.Add(
            new Label
            {
                Text = AppResources.ProfileOrder_Hint,
                FontSize = 13,
                TextColor = AppColors.TextMuted,
            },
            column: 0, row: 0);
        contentGrid.Add(CreateProfileList(), column: 0, row: 1);

        Content = contentGrid;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }

    private CollectionView CreateProfileList()
    {
        CollectionView collectionView = new CollectionView
        {
            SelectionMode = SelectionMode.None,
            CanReorderItems = true,
            ItemTemplate = new DataTemplate(CreateProfileView),
        }
        .Bind(ItemsView.ItemsSourceProperty, nameof(ProfileOrderPageViewModel.Profiles));

        collectionView.ReorderCompleted += async (_, _) => await _viewModel.SaveOrderAsync();

        return collectionView;
    }

    /// <summary>One profile: the grip on the left, next to it the name and below it the kind of profile.</summary>
    private static View CreateProfileView()
    {
        var gripLabel = new Label
        {
            Text = "☰",
            FontSize = 22,
            TextColor = AppColors.Accent,
            VerticalTextAlignment = TextAlignment.Center,
            HorizontalTextAlignment = TextAlignment.Center,
            WidthRequest = 40,
        };

        Label nameLabel = new Label()
            .FontSize(16)
            .TextColor(AppColors.Text)
            .Bind(Label.TextProperty, nameof(ProfileOrderItem.Name));
        nameLabel.LineBreakMode = LineBreakMode.TailTruncation;

        Label kindLabel = new Label()
            .FontSize(12)
            .TextColor(AppColors.TextMuted)
            .Bind(Label.TextProperty, nameof(ProfileOrderItem.KindText));

        var rowGrid = new Grid
        {
            ColumnDefinitions = Columns.Define(GridLength.Auto, GridLength.Star),
            ColumnSpacing = 6,
        };
        rowGrid.Add(gripLabel, column: 0, row: 0);
        rowGrid.Add(
            new VerticalStackLayout
            {
                Spacing = 2,
                VerticalOptions = LayoutOptions.Center,
                Children = { nameLabel, kindLabel },
            },
            column: 1, row: 0);

        // wrapped in a plain layout so that the gap between the rows is part of the item (no margin on the item root)
        return new ContentView
        {
            Padding = new Thickness(0, 0, 0, 6),
            Content = new Border
            {
                StrokeThickness = 0,
                BackgroundColor = AppColors.Card,
                StrokeShape = new RoundRectangle { CornerRadius = 8 },
                Padding = new Thickness(6, 10, 10, 10),
                Content = rowGrid,
            },
        };
    }
}
