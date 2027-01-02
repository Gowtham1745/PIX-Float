using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PIX.Float;

// Minimal Settings button and dark overlay panel matching the existing TopBar and Queue styling.
public partial class MainWindow
{
    private bool _settingsUiReady;
    private bool _syncingSettingsUi;
    private Border? _settingsPanel;
    private CheckBox? _settingsTopMostBox;
    private Slider? _settingsVolumeSlider;
    private Slider? _settingsFadeSlider;
    private TextBlock? _settingsVolumeText;
    private TextBlock? _settingsFadeText;
    private TextBlock? _settingsStatusText;

    private void InitSettingsUi()
    {
        if (_settingsUiReady) return;
        _settingsUiReady = true;

        var settingsButton = new Button
        {
            Content = "Settings",
            Width = 74,
            Height = 30,
            ToolTip = "Settings",
            Margin = new Thickness(0, 0, 8, 0),
            Style = (Style)FindResource("ControlButton")
        };
        settingsButton.Click += (_, _) => ToggleSettingsPanel();
        (AlwaysOnTopToggle.Parent as Panel)?.Children.Insert(0, settingsButton);

        BuildSettingsPanel();
    }

    private void BuildSettingsPanel()
    {
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
        var closeBtn = new Button
        {
            Content = "✕",
            Width = 26,
            Height = 26,
            ToolTip = "Close settings",
            Style = (Style)FindResource("ControlButton")
        };
        closeBtn.Click += (_, _) => CloseSettingsPanel();
        DockPanel.SetDock(closeBtn, Dock.Right);
        header.Children.Add(closeBtn);
        header.Children.Add(new TextBlock
        {
            Text = "Settings",
            FontWeight = FontWeights.SemiBold,
            FontSize = 15,
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center
        });

        _settingsTopMostBox = new CheckBox
        {
            Content = "Always on top",
            Foreground = Brushes.White,
            Margin = new Thickness(0, 0, 0, 14)
        };
        _settingsTopMostBox.Checked += (_, _) => { if (!_syncingSettingsUi) IsAlwaysOnTop = true; };
        _settingsTopMostBox.Unchecked += (_, _) => { if (!_syncingSettingsUi) IsAlwaysOnTop = false; };

        var volumeHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        _settingsVolumeText = new TextBlock { Foreground = (Brush)FindResource("Brush.TextSecondary"), FontSize = 12 };
        DockPanel.SetDock(_settingsVolumeText, Dock.Right);
        volumeHeader.Children.Add(_settingsVolumeText);
        volumeHeader.Children.Add(new TextBlock { Text = "Volume", Foreground = Brushes.White, FontSize = 12 });

        _settingsVolumeSlider = new Slider
        {
            Minimum = 0,
            Maximum = 100,
            Style = (Style)FindResource("ModernSlider"),
            IsMoveToPointEnabled = true,
            Margin = new Thickness(0, 0, 0, 12)
        };
        _settingsVolumeSlider.ValueChanged += (_, e) =>
        {
            if (_settingsVolumeText != null) _settingsVolumeText.Text = $"{(int)Math.Round(e.NewValue)}%";
            if (!_syncingSettingsUi) VolumeSlider.Value = e.NewValue;
        };

        var fadeHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        _settingsFadeText = new TextBlock { Foreground = (Brush)FindResource("Brush.TextSecondary"), FontSize = 12 };
        DockPanel.SetDock(_settingsFadeText, Dock.Right);
        fadeHeader.Children.Add(_settingsFadeText);
        fadeHeader.Children.Add(new TextBlock { Text = "Fade (opacity)", Foreground = Brushes.White, FontSize = 12 });

        _settingsFadeSlider = new Slider
        {
            Minimum = 10,
            Maximum = 100,
            Style = (Style)FindResource("ModernSlider"),
            IsMoveToPointEnabled = true,
            Margin = new Thickness(0, 0, 0, 12)
        };
        _settingsFadeSlider.ValueChanged += (_, e) =>
        {
            if (_settingsFadeText != null) _settingsFadeText.Text = $"{(int)Math.Round(e.NewValue)}%";
            if (!_syncingSettingsUi) FadeSlider.Value = e.NewValue;
        };

        var fileNote = new TextBlock
        {
            Text = "Saved in %LocalAppData%\\PIXFloat\\settings.json",
            Foreground = (Brush)FindResource("Brush.TextMuted"),
            FontSize = 11,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10)
        };

        _settingsStatusText = new TextBlock
        {
            Foreground = (Brush)FindResource("Brush.Success"),
            FontSize = 11,
            Margin = new Thickness(0, 0, 0, 8),
            Text = ""
        };

        var actions = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        Button MakeBtn(string text, string tip, Action click)
        {
            var b = new Button
            {
                Content = text,
                Height = 28,
                Padding = new Thickness(10, 0, 10, 0),
                Margin = new Thickness(0, 0, 6, 4),
                ToolTip = tip,
                Style = (Style)FindResource("ControlButton")
            };
            b.Click += (_, _) => click();
            return b;
        }

        actions.Children.Add(MakeBtn("Save", "Save settings now", () =>
        {
            SaveAppSettings();
            if (_settingsStatusText != null) _settingsStatusText.Text = "Settings saved.";
        }));
        actions.Children.Add(MakeBtn("Reset defaults", "Reset always-on-top, volume and fade", () =>
        {
            IsAlwaysOnTop = false;
            VolumeSlider.Value = 100;
            FadeSlider.Value = 100;
            SyncSettingsPanel();
            SaveAppSettings();
            if (_settingsStatusText != null) _settingsStatusText.Text = "Defaults restored.";
        }));
        actions.Children.Add(MakeBtn("← Home", "Return to PIX Float Home", ReturnToHome));

        var stack = new StackPanel();
        stack.Children.Add(header);
        stack.Children.Add(_settingsTopMostBox);
        stack.Children.Add(volumeHeader);
        stack.Children.Add(_settingsVolumeSlider);
        stack.Children.Add(fadeHeader);
        stack.Children.Add(_settingsFadeSlider);
        stack.Children.Add(fileNote);
        stack.Children.Add(_settingsStatusText);
        stack.Children.Add(actions);

        _settingsPanel = new Border
        {
            Width = 320,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 8, 8, 8),
            Padding = new Thickness(16),
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(Color.FromArgb(240, 11, 14, 20)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(80, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            Visibility = Visibility.Collapsed,
            Child = stack
        };

        Grid.SetRow(_settingsPanel, 1);
        Panel.SetZIndex(_settingsPanel, 26);
        RootGrid.Children.Add(_settingsPanel);
    }

    private void SyncSettingsPanel()
    {
        _syncingSettingsUi = true;
        try
        {
            if (_settingsTopMostBox != null) _settingsTopMostBox.IsChecked = IsAlwaysOnTop;
            var vol = _isMuted ? _volumeBeforeMute : VolumeSlider.Value;
            if (_settingsVolumeSlider != null) _settingsVolumeSlider.Value = vol;
            if (_settingsVolumeText != null) _settingsVolumeText.Text = $"{(int)Math.Round(vol)}%";
            if (_settingsFadeSlider != null) _settingsFadeSlider.Value = FadeSlider.Value;
            if (_settingsFadeText != null) _settingsFadeText.Text = $"{(int)Math.Round(FadeSlider.Value)}%";
            if (_settingsStatusText != null) _settingsStatusText.Text = "";
        }
        finally
        {
            _syncingSettingsUi = false;
        }
    }

    private void ToggleSettingsPanel()
    {
        if (_settingsPanel == null) return;
        if (_settingsPanel.Visibility == Visibility.Visible)
        {
            CloseSettingsPanel();
        }
        else
        {
            CloseQueuePanel();
            SyncSettingsPanel();
            _settingsPanel.Visibility = Visibility.Visible;
        }
    }

    private void CloseSettingsPanel()
    {
        if (_settingsPanel != null) _settingsPanel.Visibility = Visibility.Collapsed;
    }
}
