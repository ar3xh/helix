using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Helix.App.ViewModels;

namespace Helix.App;

public partial class MainWindow : Window
{
    private bool _forceClose;

    public MainWindow()
    {
        InitializeComponent();
    }

    /// <summary>Closes the window without asking (used after opening the elevated copy, or after a cancelled install stops).</summary>
    public void ForceClose()
    {
        _forceClose = true;
        Close();
    }

    private void OnTitleBarMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            return;
        }

        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // Dragging was already released.
        }
    }

    private void OnMinimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    private void OnLogTextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) => LogBox.ScrollToEnd();

    private void OnArchiveCardClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ArchiveItemViewModel item } && DataContext is MainViewModel vm)
        {
            vm.SelectArchiveCommand.Execute(item);
        }
    }

    private void OnFolderDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnSetupDrop(object sender, DragEventArgs e)
    {
        if (DataContext is MainViewModel vm && TryGetFolder(e, out string folder))
        {
            vm.SetupPath = folder;
        }

        e.Handled = true;
    }

    private void OnTargetDrop(object sender, DragEventArgs e)
    {
        if (DataContext is MainViewModel vm && TryGetFolder(e, out string folder))
        {
            vm.TargetPath = folder;
        }

        e.Handled = true;
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        // Closing during an install stops the host process first, then closes the window.
        if (!_forceClose && DataContext is MainViewModel vm && vm.IsInstalling)
        {
            e.Cancel = true;
            vm.RequestCloseDuringInstall();
        }
    }

    private static bool TryGetFolder(DragEventArgs e, out string folder)
    {
        folder = "";
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0 && Directory.Exists(files[0]))
        {
            folder = files[0];
            return true;
        }

        return false;
    }
}
