using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Helix.App.Services;
using Helix.App.ViewModels;
using Helix.Core.Diagnostics;

namespace Helix.App;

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
            ReportError("Helix could not start.", ex);
            Shutdown(1);
        }
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        ReportError("Helix hit an unexpected error.", e.Exception);
        e.Handled = true;
    }

    /// <summary>
    /// Saves the error to %TEMP%\helix-error.log and offers to open a GitHub issue with the
    /// details. The user sees the GitHub form and decides whether to submit it.
    /// </summary>
    private static void ReportError(string message, Exception exception)
    {
        WriteErrorLog(exception);
        MessageBoxResult answer = MessageBox.Show(
            message + "\n" + exception.Message + "\n\nDo you want to open a GitHub issue with the error details?",
            "Helix",
            MessageBoxButton.YesNo,
            MessageBoxImage.Error);
        if (answer != MessageBoxResult.Yes)
        {
            return;
        }

        string version = typeof(App).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        try
        {
            Process.Start(new ProcessStartInfo(CrashReport.BuildIssueUrl(version, exception)) { UseShellExecute = true });
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException)
        {
            // The error log stays in the temp folder.
        }
    }

    private static void WriteErrorLog(Exception exception)
    {
        try
        {
            string path = Path.Combine(Path.GetTempPath(), "helix-error.log");
            File.WriteAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine + exception);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The message box still shows the error.
        }
    }
}
