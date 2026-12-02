using CommunityToolkit.Maui.Markup;
using Microsoft.Maui.Controls.Shapes;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;
using PrayerTimeEngine.Presentation.Localization;

namespace PrayerTimeEngine.Presentation.Pages.Settings.SettingsContent;

public partial class SettingsContentPage : ContentPage
{
    public SettingsContentPageViewModel ViewModel { get; private set; }

    private StackLayout _configurableUIContainer;

    private VerticalStackLayout _calculationSourceSection;
    private VerticalStackLayout _calculationSourceList;
    private Picker _minuteAdjustmentPicker;

    private Label _dynamicPrayerTimeProviderPickerLabel;
    private Label _isTimeShownCheckBoxLabel;
    private CheckBox _isTimeShownCheckBox;
    private Grid _isTimeShownRow;

    public SettingsContentPage(SettingsContentPageViewModel viewModel)
    {
        Content = CreateUI();

        ViewModel = viewModel;
        BindingContext = ViewModel;

        ViewModel.OnInitializeCustomUI_EventTrigger += OnInitializeCustomUI_EventTrigger;
    }

    /// <summary>
    /// One card with the general settings of the time and, below it, the settings that only
    /// some calculation sources have (e.g. the Muwaqqit degree).
    /// </summary>
    private VerticalStackLayout CreateUI()
    {
        _dynamicPrayerTimeProviderPickerLabel = CreateFieldLabel(AppResources.Settings_CalculationSource);
        _calculationSourceList = new VerticalStackLayout { Spacing = 6 };
        BindableLayout.SetItemTemplate(_calculationSourceList, new DataTemplate(CreateCalculationSourceRow));

        var minuteAdjustmentLabel = new Label
        {
            Text = AppResources.Settings_MinuteAdjustment,
            TextColor = AppColors.Text,
            FontSize = 15,
            VerticalOptions = LayoutOptions.Center
        };
        _minuteAdjustmentPicker = CreatePicker();
        _minuteAdjustmentPicker.WidthRequest = 90;
        _minuteAdjustmentPicker.HorizontalTextAlignment = TextAlignment.End;

        _isTimeShownCheckBoxLabel = new Label
        {
            Text = AppResources.Settings_Shown,
            TextColor = AppColors.Text,
            FontSize = 15,
            VerticalOptions = LayoutOptions.Center
        };
        _isTimeShownCheckBox = new CheckBox
        {
            Color = AppColors.Text,
            HorizontalOptions = LayoutOptions.End,
            VerticalOptions = LayoutOptions.Center
        };

        _calculationSourceSection = new VerticalStackLayout
        {
            Spacing = 6,
            Children = { _dynamicPrayerTimeProviderPickerLabel, _calculationSourceList }
        };

        var minuteAdjustmentRow = new Grid
        {
            ColumnDefinitions = Columns.Define(GridLength.Star, GridLength.Auto)
        };
        minuteAdjustmentRow.Add(minuteAdjustmentLabel, column: 0);
        minuteAdjustmentRow.Add(_minuteAdjustmentPicker, column: 1);

        _isTimeShownRow = new Grid
        {
            ColumnDefinitions = Columns.Define(GridLength.Star, GridLength.Auto)
        };
        _isTimeShownRow.Add(_isTimeShownCheckBoxLabel, column: 0);
        _isTimeShownRow.Add(_isTimeShownCheckBox, column: 1);

        // only shown when a calculation source brings its own settings, otherwise it would add an empty gap to the card
        _configurableUIContainer = new StackLayout { IsVisible = false };

        // no ScrollView: the content is short, and on Android a ScrollView would swallow the
        // horizontal swipe the settings page uses to switch between the tabs
        var card = new Border
        {
            BackgroundColor = AppColors.Card,
            Stroke = AppColors.Card,
            StrokeShape = new RoundRectangle { CornerRadius = 14 },
            Padding = new Thickness(16, 14),
            Content = new VerticalStackLayout
            {
                Spacing = 14,
                Children = { _calculationSourceSection, minuteAdjustmentRow, _isTimeShownRow, _configurableUIContainer }
            }
        };

        return new VerticalStackLayout
        {
            Padding = new Thickness(14, 16),
            Children = { card }
        };
    }

    private static Label CreateFieldLabel(string text)
    {
        return new Label
        {
            Text = text,
            TextColor = AppColors.TextMuted,
            FontSize = 13
        };
    }

    /// <summary>
    /// Colours are set explicitly instead of following the system theme,
    /// because the app is on the fixed dark palette of <see cref="AppColors"/>.
    /// </summary>
    private static Picker CreatePicker()
    {
        return new Picker
        {
            TextColor = AppColors.Text,
            TitleColor = AppColors.Text
        };
    }

    /// <summary>
    /// One calculation source: a selectable field with a radio mark and the name, and to its right
    /// a short link to the provider's website, so the user sees who is behind the source. The link
    /// sits outside the selectable field, so tapping it does not also select the source.
    /// </summary>
    private static View CreateCalculationSourceRow()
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
            convert: (bool isSelected) => isSelected ? AppColors.Surface : AppColors.Card)
        .Bind(Border.StrokeProperty, nameof(CalculationSourceOption.IsSelected),
            convert: (bool isSelected) => (Brush)(isSelected ? AppColors.Accent : AppColors.Border));
        selectableField.GestureRecognizers.Add(
            new TapGestureRecognizer()
            .Bind(TapGestureRecognizer.CommandProperty, nameof(CalculationSourceOption.SelectCommand)));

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

    private void OnInitializeCustomUI_EventTrigger()
    {
        ConfigureCustomUISection();
    }

    private void ConfigureCustomUISection()
    {
        _configurableUIContainer.Children.Clear();
        _configurableUIContainer.IsVisible = false;

        if (ViewModel.CustomSettingConfigurationViewModel is null)
        {
            return;
        }

        if (ViewModel.CustomSettingConfigurationViewModel.GetUI() is IView customSettingConfiguration)
        {
            _configurableUIContainer.Children.Add(customSettingConfiguration);
            _configurableUIContainer.IsVisible = true;
        }
    }

    public void AddDataBindings()
    {
        _calculationSourceList.SetBinding(BindableLayout.ItemsSourceProperty, nameof(SettingsContentPageViewModel.CalculationSourceOptions), BindingMode.Default);
        _calculationSourceSection.SetBinding(IsVisibleProperty, nameof(SettingsContentPageViewModel.ShowDynamicPrayerTimeProviderPicker), BindingMode.Default);

        _minuteAdjustmentPicker.SetBinding(Picker.ItemsSourceProperty, nameof(SettingsContentPageViewModel.MinuteAdjustments), BindingMode.Default);
        _minuteAdjustmentPicker.SetBinding(Picker.SelectedItemProperty, nameof(SettingsContentPageViewModel.SelectedMinuteAdjustment), BindingMode.TwoWay);

        _isTimeShownCheckBoxLabel.SetBinding(IsVisibleProperty, nameof(SettingsContentPageViewModel.IsTimeShownCheckBoxVisible), BindingMode.Default);
        _isTimeShownCheckBox.SetBinding(CheckBox.IsCheckedProperty, nameof(SettingsContentPageViewModel.IsTimeShown), BindingMode.TwoWay);
        _isTimeShownRow.SetBinding(IsVisibleProperty, nameof(SettingsContentPageViewModel.IsTimeShownCheckBoxVisible), BindingMode.Default);
    }
}