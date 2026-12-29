using System.IO;
using System.Windows;
using System.Windows.Threading;
using StreamInstall.App.Services;
using StreamInstall.App.ViewModels;

namespace StreamInstall.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandledException;

        try
        {
            AppArguments args = AppArguments.Parse(e.Args);
            var viewModel = new MainViewModel(new WpfFolderPicker(), args);
            var window = new MainWindow { DataContext = viewModel };
            viewModel.CloseRequested += (_, _) => window.ForceClose();
            MainWindow = window;
            window.Show();
        }
        catch (Exception ex)
        {
            ShowFatalError(ex);
        }
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        WriteErrorLog(e.Exception);
        MessageBox.Show("Unexpected error:\n" + e.Exception.Message, "Stream Install", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    private void ShowFatalError(Exception exception)
    {
        WriteErrorLog(exception);
        MessageBox.Show("Stream Install could not start:\n" + exception.Message, "Stream Install", MessageBoxButton.OK, MessageBoxImage.Error);
        Shutdown(1);
    }

    private static void WriteErrorLog(Exception exception)
    {
        try
        {
            string path = Path.Combine(Path.GetTempPath(), "streaminstall-error.log");
            File.WriteAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine + exception);
        }
        catch (IOException)
        {
            // The message box still shows the error.
        }
    }
}
