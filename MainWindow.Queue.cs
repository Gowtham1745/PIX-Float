using Microsoft.Win32;
using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace PIX.Float;

// Local media queue: add, remove, reorder, auto-play next, and Ctrl+Alt+N/P support.
public partial class MainWindow
{
    private sealed class QueueItem
    {
        public string FilePath { get; }
        public string DisplayName { get; }
        public bool IsCurrent { get; set; }

        public QueueItem(string path)
        {
            FilePath = path;
            DisplayName = Path.GetFileName(path);
        }

        public override string ToString() => IsCurrent ? "▶ " + DisplayName : DisplayName;
    }

    private readonly ObservableCollection<QueueItem> _localQueue = new();
    private int _localQueueIndex = -1;
    private bool _queueUiReady;
    private Border? _queuePanel;
    private ListBox? _queueList;
    private bool _loadingFromQueue;

    private void InitQueueUi()
    {
        if (_queueUiReady) return;
        _queueUiReady = true;

        var queueButton = new Button
        {
            Content = "Queue",
            Width = 68,
            Height = 30,
            ToolTip = "Local video queue",
            Margin = new Thickness(0, 0, 8, 0),
            Style = (Style)FindResource("ControlButton")
        };
        queueButton.Click += (_, _) => ToggleQueuePanel();
        (AlwaysOnTopToggle.Parent as Panel)?.Children.Insert(0, queueButton);

        BuildQueuePanel();
    }

    private void BuildQueuePanel()
    {
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var closeBtn = new Button
        {
            Content = "✕",
            Width = 26,
            Height = 26,
            ToolTip = "Close queue",
            Style = (Style)FindResource("ControlButton")
        };
        closeBtn.Click += (_, _) => { if (_queuePanel != null) _queuePanel.Visibility = Visibility.Collapsed; };
        DockPanel.SetDock(closeBtn, Dock.Right);
        header.Children.Add(closeBtn);
        header.Children.Add(new TextBlock
        {
            Text = "Local Queue",
            FontWeight = FontWeights.SemiBold,
            FontSize = 14,
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center
        });

        _queueList = new ListBox
        {
            ItemsSource = _localQueue,
            Background = new SolidColorBrush(Color.FromArgb(180, 18, 24, 36)),
            Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            MinHeight = 160,
            Margin = new Thickness(0, 0, 0, 8)
        };
        _queueList.MouseDoubleClick += (_, _) =>
        {
            if (_queueList.SelectedIndex >= 0) PlayQueueIndex(_queueList.SelectedIndex);
        };
        _queueList.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Delete) { RemoveSelectedFromQueue(); e.Handled = true; }
            else if (e.Key == Key.Enter && _queueList.SelectedIndex >= 0) { PlayQueueIndex(_queueList.SelectedIndex); e.Handled = true; }
        };

        var controls = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Left };
        Button MakeBtn(string text, string tip, Action click)
        {
            var b = new Button
            {
                Content = text,
                Height = 28,
                MinWidth = 48,
                Padding = new Thickness(8, 0, 8, 0),
                Margin = new Thickness(0, 0, 4, 4),
                ToolTip = tip,
                Style = (Style)FindResource("ControlButton")
            };
            b.Click += (_, _) => click();
            return b;
        }

        controls.Children.Add(MakeBtn("+ Add", "Add files to queue", AddFilesToQueue));
        controls.Children.Add(MakeBtn("Remove", "Remove selected item", RemoveSelectedFromQueue));
        controls.Children.Add(MakeBtn("▲", "Move up", () => MoveSelectedInQueue(-1)));
        controls.Children.Add(MakeBtn("▼", "Move down", () => MoveSelectedInQueue(1)));
        controls.Children.Add(MakeBtn("Clear", "Clear queue", ClearQueue));

        var layout = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(controls, Dock.Bottom);
        layout.Children.Add(header);
        layout.Children.Add(controls);
        layout.Children.Add(_queueList);

        _queuePanel = new Border
        {
            Width = 300,
            MaxHeight = 460,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 8, 8, 8),
            Padding = new Thickness(12),
            CornerRadius = new CornerRadius(10),
            Background = new SolidColorBrush(Color.FromArgb(235, 11, 14, 20)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(80, 255, 255, 255)),
            BorderThickness = new Thickness(1),
            Visibility = Visibility.Collapsed,
            Child = layout
        };

        Grid.SetRow(_queuePanel, 1);
        Panel.SetZIndex(_queuePanel, 25);
        RootGrid.Children.Add(_queuePanel);
    }

    private void ToggleQueuePanel()
    {
        if (_queuePanel == null) return;
        _queuePanel.Visibility = _queuePanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
    }

    private void CloseQueuePanel()
    {
        if (_queuePanel != null) _queuePanel.Visibility = Visibility.Collapsed;
    }

    private void AddFilesToQueue()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Add media to PIX Float queue",
            Filter = "Media files|*.mp4;*.m4v;*.wmv;*.avi;*.mov;*.mkv;*.mp3;*.wav;*.wma;*.m4a;*.aac;*.flac;*.ogg|All files|*.*",
            Multiselect = true
        };
        if (dialog.ShowDialog() != true) return;

        var startIdx = _localQueue.Count;
        foreach (var file in dialog.FileNames)
        {
            if (File.Exists(file)) _localQueue.Add(new QueueItem(file));
        }

        // If nothing is currently loaded, start playing the first newly added file.
        if (VideoPlayer.Source == null && _localQueue.Count > startIdx)
            PlayQueueIndex(startIdx);
    }

    private void RemoveSelectedFromQueue()
    {
        if (_queueList == null || _queueList.SelectedIndex < 0) return;
        var idx = _queueList.SelectedIndex;
        _localQueue.RemoveAt(idx);

        if (idx == _localQueueIndex)
            _localQueueIndex = -1;
        else if (idx < _localQueueIndex)
            _localQueueIndex--;

        if (_localQueue.Count > 0)
            _queueList.SelectedIndex = Math.Min(idx, _localQueue.Count - 1);
        RefreshQueueLabels();
    }

    private void MoveSelectedInQueue(int delta)
    {
        if (_queueList == null) return;
        var idx = _queueList.SelectedIndex;
        var target = idx + delta;
        if (idx < 0 || target < 0 || target >= _localQueue.Count) return;

        _localQueue.Move(idx, target);
        if (_localQueueIndex == idx) _localQueueIndex = target;
        else if (_localQueueIndex == target) _localQueueIndex = idx;

        _queueList.SelectedIndex = target;
        RefreshQueueLabels();
    }

    private void ClearQueue()
    {
        _localQueue.Clear();
        _localQueueIndex = -1;
    }

    private void PlayQueueIndex(int index)
    {
        if (index < 0 || index >= _localQueue.Count) return;
        if (_youTube != null && _youTube.IsVisible) _youTube.Leave();

        _localQueueIndex = index;
        _loadingFromQueue = true;
        try
        {
            LoadMedia(_localQueue[index].FilePath);
        }
        finally
        {
            _loadingFromQueue = false;
        }
        RefreshQueueLabels();
    }

    private void SyncQueueWithManualLoad(string path)
    {
        if (_loadingFromQueue) return;

        var existing = -1;
        for (var i = 0; i < _localQueue.Count; i++)
        {
            if (string.Equals(_localQueue[i].FilePath, path, StringComparison.OrdinalIgnoreCase))
            {
                existing = i;
                break;
            }
        }
        _localQueueIndex = existing;
        RefreshQueueLabels();
    }

    private void RefreshQueueLabels()
    {
        for (var i = 0; i < _localQueue.Count; i++)
            _localQueue[i].IsCurrent = i == _localQueueIndex;
        _queueList?.Items.Refresh();
    }

    private bool TryAutoPlayNextInQueue()
    {
        if (_isQuickHidden || _localQueue.Count == 0 || _localQueueIndex < 0) return false;
        var next = _localQueueIndex + 1;
        if (next >= 0 && next < _localQueue.Count)
        {
            PlayQueueIndex(next);
            return true;
        }
        return false;
    }

    partial void OnGlobalNext()
    {
        if (_localQueue.Count == 0) return;
        var next = _localQueueIndex + 1;
        if (next >= 0 && next < _localQueue.Count) PlayQueueIndex(next);
    }

    partial void OnGlobalPrevious()
    {
        if (_localQueue.Count == 0) return;
        var prev = _localQueueIndex - 1;
        if (prev >= 0 && prev < _localQueue.Count) PlayQueueIndex(prev);
        else if (VideoPlayer.Source != null) { VideoPlayer.Position = TimeSpan.Zero; SetTimeline(0); }
    }
}
