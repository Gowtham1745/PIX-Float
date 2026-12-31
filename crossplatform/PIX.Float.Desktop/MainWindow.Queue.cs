using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace PIX.Float.Desktop;

// Queue: add, remove, reorder and auto-play the next file
public partial class MainWindow
{
    private sealed record QueueItem(string Path)
    {
        public override string ToString() => System.IO.Path.GetFileName(Path);
    }

    private readonly ObservableCollection<QueueItem> _queue = new();
    private QueueItem? _current;

    // Adds files to the queue and plays the first of them
    private void OpenFiles(IReadOnlyList<string> paths)
    {
        QueueItem? first = null;
        foreach (var path in paths)
        {
            var item = new QueueItem(path);
            _queue.Add(item);
            first ??= item;
        }
        if (first != null) PlayItem(first);
    }

    private void PlayItem(QueueItem item)
    {
        _current = item;
        QueueList.SelectedItem = item;
        Load(item.Path);
    }

    private void Move(int step)
    {
        if (_current == null) return;
        var index = _queue.IndexOf(_current) + step;
        if (index >= 0 && index < _queue.Count) PlayItem(_queue[index]);
    }

    private void PlayNext() => Move(1);

    private void Reorder(int step)
    {
        var from = QueueList.SelectedIndex;
        var to = from + step;
        if (from < 0 || to < 0 || to >= _queue.Count) return;
        _queue.Move(from, to);
        QueueList.SelectedIndex = to;
    }

    private void Next_Click(object? sender, RoutedEventArgs e) => PlayNext();
    private void Previous_Click(object? sender, RoutedEventArgs e) => Move(-1);
    private void Up_Click(object? sender, RoutedEventArgs e) => Reorder(-1);
    private void Down_Click(object? sender, RoutedEventArgs e) => Reorder(1);
    private void Clear_Click(object? sender, RoutedEventArgs e) => _queue.Clear();
    private void Queue_Toggled(object? sender, RoutedEventArgs e) => QueuePanel.IsVisible = QueueButton.IsChecked == true;

    private async void Add_Click(object? sender, RoutedEventArgs e)
    {
        foreach (var path in await PickFiles("Add to queue", true)) _queue.Add(new QueueItem(path));
    }

    private void Remove_Click(object? sender, RoutedEventArgs e)
    {
        if (QueueList.SelectedIndex >= 0) _queue.RemoveAt(QueueList.SelectedIndex);
    }

    private void Queue_DoubleTapped(object? sender, TappedEventArgs e)
    {
        if (QueueList.SelectedItem is QueueItem item) PlayItem(item);
    }
}
