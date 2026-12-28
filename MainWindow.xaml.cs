using Microsoft.Win32;
using System.Windows;

namespace PIX.Float;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private void SelectVideo_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select a video for PIX Float",
            Filter = "Video files|*.mp4;*.m4v;*.wmv;*.avi;*.mov;*.mkv|All files|*.*",
            Multiselect = false
        };

        if (dialog.ShowDialog() == true)
        {
            SelectedFileText.Text =
                System.IO.Path.GetFileName(dialog.FileName);
        }
    }
}
