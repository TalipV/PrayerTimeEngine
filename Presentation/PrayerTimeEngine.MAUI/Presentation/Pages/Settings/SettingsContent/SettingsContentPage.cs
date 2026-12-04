using CommunityToolkit.Maui.Extensions;
using CommunityToolkit.Maui.Markup;
using Microsoft.Maui.Controls.Shapes;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;
using PrayerTimeEngine.Presentation.Localization;
using PrayerTimeEngine.Presentation.Popups;

namespace PrayerTimeEngine.Presentation.Pages.Settings.SettingsContent;

public partial class SettingsContentPage : ContentPage
{
    public SettingsContentPageViewModel ViewModel { get; private set; }

    private StackLayout _configurableUIContainer;

    private VerticalStackLayout _calculationSourceSection;
    private bool _isCalculationSourcePopupOpen;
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
            Children = { _dynamicPrayerTimeProviderPickerLabel, CreateCalculationSourceField() }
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
    /// The calculation source as one field that shows the chosen source and opens the list of all
    /// sources as a popup, like a picker. The links to the websites of the sources are only in
    /// that popup.
    /// </summary>
    private Border CreateCalculationSourceField()
    {
        Label nameLabel = new Label
        {
            TextColor = AppColors.Text,
            FontSize = 15,
            VerticalOptions = LayoutOptions.Center
        }
        .Bind(Label.TextProperty, $"{nameof(SettingsContentPageViewModel.SelectedCalculationSourceOption)}.{nameof(CalculationSourceOption.Name)}");

        var openMark = new Label
        {
            Text = "▾",
            TextColor = AppColors.TextMuted,
            FontSize = 15,
            VerticalOptions = LayoutOptions.Center
        };

        var fieldContent = new Grid
        {
            ColumnSpacing = 10,
            ColumnDefinitions = Columns.Define(GridLength.Star, GridLength.Auto)
        };
        fieldContent.Add(nameLabel, column: 0);
        fieldContent.Add(openMark, column: 1);

        var field = new Border
        {
            BackgroundColor = AppColors.Surface,
            Stroke = AppColors.Border,
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Padding = new Thickness(12, 10),
            Content = fieldContent
        };
        field.GestureRecognizers.Add(new TapGestureRecognizer { Command = new Command(async () => await ShowCalculationSourcePopup()) });

        return field;
    }

    private async Task ShowCalculationSourcePopup()
    {
        // The content of this page is shown inside the settings page (SettingsHandlerPage), not by
        // this page itself, so the popup has to be opened on the page that is displayed.
        Page? displayedPage = null;
        for (Element? element = _calculationSourceSection; element is not null && displayedPage is null; element = element.Parent)
        {
            displayedPage = element as Page;
        }

        if (_isCalculationSourcePopupOpen || displayedPage is null)
        {
            return;
        }

        try
        {
            _isCalculationSourcePopupOpen = true;
            var popup = new CalculationSourcePopup(AppResources.Settings_CalculationSource, ViewModel.CalculationSourceOptions);
            await displayedPage.ShowPopupAsync(popup, CalculationSourcePopup.CreatePopupOptions());
        }
        finally
        {
            _isCalculationSourcePopupOpen = false;
        }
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
        _calculationSourceSection.SetBinding(IsVisibleProperty, nameof(SettingsContentPageViewModel.ShowDynamicPrayerTimeProviderPicker), BindingMode.Default);

        _minuteAdjustmentPicker.SetBinding(Picker.ItemsSourceProperty, nameof(SettingsContentPageViewModel.MinuteAdjustments), BindingMode.Default);
        _minuteAdjustmentPicker.SetBinding(Picker.SelectedItemProperty, nameof(SettingsContentPageViewModel.SelectedMinuteAdjustment), BindingMode.TwoWay);

        _isTimeShownCheckBoxLabel.SetBinding(IsVisibleProperty, nameof(SettingsContentPageViewModel.IsTimeShownCheckBoxVisible), BindingMode.Default);
        _isTimeShownCheckBox.SetBinding(CheckBox.IsCheckedProperty, nameof(SettingsContentPageViewModel.IsTimeShown), BindingMode.TwoWay);
        _isTimeShownRow.SetBinding(IsVisibleProperty, nameof(SettingsContentPageViewModel.IsTimeShownCheckBoxVisible), BindingMode.Default);
    }
}