using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;
using Shiny.Maui.Controls.FloatingPanel;
using Shiny.Maui.Controls.Pickers;

namespace Shiny.Maui.Controls.Cells;

public class TimePickerCell : CellBase
{
    Label valueLabel = default!;
    FloatingPanel.FloatingPanel? panel;

    public static readonly BindableProperty TimeProperty = BindableProperty.Create(
        nameof(Time), typeof(TimeSpan), typeof(TimePickerCell), TimeSpan.Zero,
        BindingMode.TwoWay,
        propertyChanged: (b, o, n) => ((TimePickerCell)b).UpdateDisplayText());

    public static readonly BindableProperty FormatProperty = BindableProperty.Create(
        nameof(Format), typeof(string), typeof(TimePickerCell), "t",
        propertyChanged: (b, o, n) => ((TimePickerCell)b).UpdateDisplayText());

    public static readonly BindableProperty ValueTextColorProperty = BindableProperty.Create(
        nameof(ValueTextColor), typeof(Color), typeof(TimePickerCell), null,
        propertyChanged: (b, o, n) => ((TimePickerCell)b).UpdateValueColor());

    public static readonly BindableProperty MinuteIntervalProperty = BindableProperty.Create(
        nameof(MinuteInterval), typeof(int), typeof(TimePickerCell), 1);

    public static readonly BindableProperty Use24HourProperty = BindableProperty.Create(
        nameof(Use24Hour), typeof(bool), typeof(TimePickerCell), false);

    public TimeSpan Time
    {
        get => (TimeSpan)GetValue(TimeProperty);
        set => SetValue(TimeProperty, value);
    }

    public string Format
    {
        get => (string)GetValue(FormatProperty);
        set => SetValue(FormatProperty, value);
    }

    public Color? ValueTextColor
    {
        get => (Color?)GetValue(ValueTextColorProperty);
        set => SetValue(ValueTextColorProperty, value);
    }

    public int MinuteInterval
    {
        get => (int)GetValue(MinuteIntervalProperty);
        set => SetValue(MinuteIntervalProperty, value);
    }

    public bool Use24Hour
    {
        get => (bool)GetValue(Use24HourProperty);
        set => SetValue(Use24HourProperty, value);
    }

    protected override View? CreateAccessoryView()
    {
        valueLabel = new Label
        {
            VerticalOptions = LayoutOptions.Center,
            HorizontalOptions = LayoutOptions.End
        };
        UpdateDisplayText();
        return valueLabel;
    }

    protected override bool ShouldKeepSelection() => true;

    protected override void OnTapped()
    {
        var overlayHost = PickerHelper.FindOverlayHost(this);
        if (overlayHost == null) return;

        if (panel != null && panel.IsOpen)
            return;

        var content = BuildTimePickerContent();

        if (panel == null)
        {
            panel = new FloatingPanel.FloatingPanel
            {
                FitContent = true,
                HasBackdrop = true,
                CloseOnBackdropTap = true,
                ShowHandle = false,
                IsLocked = true,
                PanelCornerRadius = 16
            };
            panel.Closed += (_, _) => ClearSelectionHighlight();
            overlayHost.Children.Add(panel);
        }

        panel.PanelContent = content;
        panel.IsOpen = true;
    }

    View BuildTimePickerContent()
    {
        var currentTime = Time;
        var selectedHour = currentTime.Hours;
        var selectedMinute = currentTime.Minutes;
        var interval = Math.Max(1, MinuteInterval);

        var hourPicker = new Picker { Title = "Hour", HorizontalOptions = LayoutOptions.Fill };
        var minutePicker = new Picker { Title = "Minute", HorizontalOptions = LayoutOptions.Fill };
        var ampmPicker = new Picker { Title = "AM/PM", HorizontalOptions = LayoutOptions.Fill };

        if (Use24Hour)
        {
            for (var h = 0; h < 24; h++)
                hourPicker.Items.Add(h.ToString("D2"));
            hourPicker.SelectedIndex = selectedHour;
        }
        else
        {
            for (var h = 1; h <= 12; h++)
                hourPicker.Items.Add(h.ToString());

            ampmPicker.Items.Add("AM");
            ampmPicker.Items.Add("PM");

            var displayHour = selectedHour % 12;
            if (displayHour == 0) displayHour = 12;
            hourPicker.SelectedIndex = displayHour - 1;
            ampmPicker.SelectedIndex = selectedHour >= 12 ? 1 : 0;
        }

        for (var m = 0; m < 60; m += interval)
            minutePicker.Items.Add(m.ToString("D2"));

        var minuteIndex = selectedMinute / interval;
        if (minuteIndex < minutePicker.Items.Count)
            minutePicker.SelectedIndex = minuteIndex;

        var pickerGrid = new Grid { ColumnSpacing = 8, HorizontalOptions = LayoutOptions.Fill };

        if (Use24Hour)
        {
            pickerGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            pickerGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            pickerGrid.Add(hourPicker, 0);
            pickerGrid.Add(minutePicker, 1);
        }
        else
        {
            pickerGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            pickerGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            pickerGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            pickerGrid.Add(hourPicker, 0);
            pickerGrid.Add(minutePicker, 1);
            pickerGrid.Add(ampmPicker, 2);
        }

        var doneButton = new Button { Text = "Done", HorizontalOptions = LayoutOptions.Fill };
        doneButton.Clicked += (_, _) =>
        {
            var hour = hourPicker.SelectedIndex;
            if (!Use24Hour)
            {
                hour = hourPicker.SelectedIndex + 1;
                if (hour == 12) hour = 0;
                if (ampmPicker.SelectedIndex == 1) hour += 12;
            }

            var minute = minutePicker.SelectedIndex * interval;
            Time = new TimeSpan(hour, minute, 0);
            panel!.IsOpen = false;
        };

        var cancelButton = new Button
        {
            Text = "Cancel",
            BackgroundColor = Colors.Gray,
            TextColor = Colors.White,
            HorizontalOptions = LayoutOptions.Fill
        };
        cancelButton.Clicked += (_, _) =>
        {
            panel!.IsOpen = false;
        };

        var buttonGrid = new Grid
        {
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Star)
            },
            ColumnSpacing = 10
        };
        buttonGrid.Add(cancelButton, 0);
        buttonGrid.Add(doneButton, 1);

        return new VerticalStackLayout
        {
            Padding = new Thickness(20),
            Spacing = 16,
            Children =
            {
                new Label
                {
                    Text = "Select Time",
                    FontSize = 18,
                    FontAttributes = FontAttributes.Bold,
                    HorizontalTextAlignment = TextAlignment.Center
                },
                pickerGrid,
                buttonGrid
            }
        };
    }

    void UpdateDisplayText()
    {
        if (valueLabel == null) return;
        var dt = DateTime.Today.Add(Time);
        valueLabel.Text = dt.ToString(Format);
    }

    void UpdateValueColor()
    {
        var color = ValueTextColor ?? ParentTableView?.CellValueTextColor;
        if (color != null)
            valueLabel.TextColor = color;
        else
            valueLabel.ClearValue(Label.TextColorProperty);
    }
}
