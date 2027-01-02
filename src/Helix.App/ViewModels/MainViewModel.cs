using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Helix.App.Services;
using Helix.Core;
using Helix.Core.Archive;
using Helix.Core.Install;
using Helix.Core.Platform;
using Helix.Core.Updates;
using Helix.Core.Util;

namespace Helix.App.ViewModels;

/// <summary>State and actions of the main window.</summary>
public sealed class MainViewModel : ObservableObject
{
    private static readonly Brush MutedBrush = Freeze("#94A3B8");
    private static readonly Brush SuccessBrush = Freeze("#34D399");
    private static readonly Brush WarningBrush = Freeze("#FBBF24");
    private static readonly Brush DangerBrush = Freeze("#F87171");
    private static readonly Brush RunningBrush = Freeze("#7DD3FC");

    private readonly Dispatcher _dispatcher;
    private readonly IFolderPicker _folderPicker;
    private readonly bool _noElevate;
    private readonly bool _startedElevated;
    private readonly StringBuilder _log = new();
    private readonly IReadOnlyList<string> _preferredOrder;
    private CancellationTokenSource? _planCts;
    private CancellationTokenSource? _installCts;

    private string _setupPath;
    private string _targetPath;
    private string _planSummary = "Pick the folder that has setup.exe and the .bin archives.";
    private Brush _planSummaryBrush = MutedBrush;
    private string _planTitle = "Install plan";
    private bool _hasArchives;
    private bool _planReady;
    private bool _isInstalling;
    private double _progressPercent;
    private string _progressDetail = "Ready when you are.";
    private string _statusText = "Ready";
    private Brush _statusBrush = MutedBrush;
    private string _installedText = "0 B";
    private string _freedText = "0 B";
    private string _filesText = "0";
    private string _freeSpaceText = "Pick the install folder";
    private string _logText = "";
    private bool _keepSetup;
    private bool _verifyHashes = true;
    private int _runFiles;
    private long _runInstalledBytes;
    private long _runFreedBytes;
    private bool _updateAvailable;
    private string _updateText = "";
    private string _updateDetailText = "";
    private string _updateButtonText = "Update now";
    private string _updateUrl = "";
    private UpdateInfo? _updateInfo;
    private bool _updateCanInstall;
    private bool _updating;
    private string _statusNote = "";

    public MainViewModel(IFolderPicker folderPicker, AppArguments args)
    {
        _folderPicker = folderPicker;
        _dispatcher = Dispatcher.CurrentDispatcher;
        _noElevate = args.NoElevate;
        _startedElevated = args.Elevated;
        _keepSetup = args.KeepSetup;
        _verifyHashes = args.Verify;
        _setupPath = args.Setup ?? "";
        _targetPath = args.Target ?? "";
        _preferredOrder = args.Order;

        BrowseSetupCommand = new RelayCommand(BrowseSetup, () => !IsInstalling);
        SelectArchiveCommand = new ParameterRelayCommand<ArchiveItemViewModel>(SelectArchive, item => !IsInstalling && item is not null && Archives.IndexOf(item) > 0);
        BrowseTargetCommand = new RelayCommand(BrowseTarget, () => !IsInstalling);
        InstallCommand = new AsyncRelayCommand(InstallAsync, () => CanInstall);
        CancelCommand = new RelayCommand(CancelInstall, () => IsInstalling);
        UpdateCommand = new AsyncRelayCommand(RunUpdateAsync, () => !_updating && !IsInstalling);
        CheckUpdatesCommand = new AsyncRelayCommand(() => CheckForUpdatesAsync(manual: true));
        DismissUpdateCommand = new RelayCommand(() => UpdateAvailable = false);

        AdminNote = Elevation.IsAdministrator()
            ? "Running with administrator rights. The extraction codecs work."
            : _noElevate
                ? "Administrator rights are off (--no-elevate). Extraction can fail if Windows blocks the codecs."
                : "Windows will ask for administrator rights when the install starts. The codecs need them.";

        AppendLog("Helix " + VersionText + " ready.");
        UpdateFreeSpace();
        if (_setupPath.Length > 0 || _targetPath.Length > 0)
        {
            _ = RefreshPlanAsync();
        }

        _ = CheckForUpdatesAsync(manual: false);
    }

    public event EventHandler? CloseRequested;

    public string VersionText => "v" + (Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0");

    public string AdminNote { get; }

    public ObservableCollection<ArchiveItemViewModel> Archives { get; } = new();

    public RelayCommand BrowseSetupCommand { get; }

    public RelayCommand BrowseTargetCommand { get; }

    public ParameterRelayCommand<ArchiveItemViewModel> SelectArchiveCommand { get; }

    public AsyncRelayCommand InstallCommand { get; }

    public RelayCommand CancelCommand { get; }

    public AsyncRelayCommand UpdateCommand { get; }

    public AsyncRelayCommand CheckUpdatesCommand { get; }

    public RelayCommand DismissUpdateCommand { get; }

    public bool CloseWhenStopped { get; set; }

    public bool UpdateAvailable
    {
        get => _updateAvailable;
        private set
        {
            if (SetProperty(ref _updateAvailable, value))
            {
                OnPropertyChanged(nameof(UpdateVisibility));
            }
        }
    }

    public Visibility UpdateVisibility => UpdateAvailable ? Visibility.Visible : Visibility.Collapsed;

    public string UpdateText
    {
        get => _updateText;
        private set => SetProperty(ref _updateText, value);
    }

    public string UpdateDetailText
    {
        get => _updateDetailText;
        private set => SetProperty(ref _updateDetailText, value);
    }

    public string UpdateButtonText
    {
        get => _updateButtonText;
        private set => SetProperty(ref _updateButtonText, value);
    }

    /// <summary>Short message in the footer: result of a manual update check or an update step.</summary>
    public string StatusNote
    {
        get => _statusNote;
        private set
        {
            if (SetProperty(ref _statusNote, value))
            {
                OnPropertyChanged(nameof(StatusNoteVisibility));
            }
        }
    }

    public Visibility StatusNoteVisibility => _statusNote.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

    public string SetupPath
    {
        get => _setupPath;
        set
        {
            if (SetProperty(ref _setupPath, value))
            {
                OnPathsChanged();
            }
        }
    }

    public string TargetPath
    {
        get => _targetPath;
        set
        {
            if (SetProperty(ref _targetPath, value))
            {
                OnPathsChanged();
            }
        }
    }

    public string PlanTitle
    {
        get => _planTitle;
        private set => SetProperty(ref _planTitle, value);
    }

    public string PlanSummary
    {
        get => _planSummary;
        private set => SetProperty(ref _planSummary, value);
    }

    public Brush PlanSummaryBrush
    {
        get => _planSummaryBrush;
        private set => SetProperty(ref _planSummaryBrush, value);
    }

    public bool HasArchives
    {
        get => _hasArchives;
        private set
        {
            if (SetProperty(ref _hasArchives, value))
            {
                OnPropertyChanged(nameof(EmptyPlanVisibility));
                OnPropertyChanged(nameof(ArchivesVisibility));
            }
        }
    }

    public Visibility EmptyPlanVisibility => HasArchives ? Visibility.Collapsed : Visibility.Visible;

    public Visibility ArchivesVisibility => HasArchives ? Visibility.Visible : Visibility.Collapsed;

    public bool IsInstalling
    {
        get => _isInstalling;
        private set
        {
            if (!SetProperty(ref _isInstalling, value))
            {
                return;
            }

            OnPropertyChanged(nameof(IsIdle));
            OnPropertyChanged(nameof(CanInstall));
            OnPropertyChanged(nameof(InstallButtonText));
            OnPropertyChanged(nameof(CancelVisibility));
            OnPropertyChanged(nameof(InstallingVisibility));
            InstallCommand.RaiseCanExecuteChanged();
            CancelCommand.RaiseCanExecuteChanged();
            BrowseSetupCommand.RaiseCanExecuteChanged();
            BrowseTargetCommand.RaiseCanExecuteChanged();
            UpdateCommand.RaiseCanExecuteChanged();
            SelectArchiveCommand.RaiseCanExecuteChanged();
        }
    }

    public bool IsIdle => !_isInstalling;

    public bool CanInstall => !_isInstalling && _planReady && SetupPath.Trim().Length > 0 && TargetPath.Trim().Length > 0;

    public string InstallButtonText => _isInstalling ? "Installing ..." : "Install and free space";

    public Visibility CancelVisibility => _isInstalling ? Visibility.Visible : Visibility.Collapsed;

    public Visibility InstallingVisibility => _isInstalling ? Visibility.Visible : Visibility.Collapsed;

    public double ProgressPercent
    {
        get => _progressPercent;
        private set
        {
            if (SetProperty(ref _progressPercent, value))
            {
                OnPropertyChanged(nameof(PercentText));
            }
        }
    }

    public string PercentText => string.Create(CultureInfo.InvariantCulture, $"{_progressPercent:0}%");

    public string ProgressDetail
    {
        get => _progressDetail;
        private set => SetProperty(ref _progressDetail, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public Brush StatusBrush
    {
        get => _statusBrush;
        private set => SetProperty(ref _statusBrush, value);
    }

    public string InstalledText
    {
        get => _installedText;
        private set => SetProperty(ref _installedText, value);
    }

    public string FreedText
    {
        get => _freedText;
        private set => SetProperty(ref _freedText, value);
    }

    public string FilesText
    {
        get => _filesText;
        private set => SetProperty(ref _filesText, value);
    }

    public string FreeSpaceText
    {
        get => _freeSpaceText;
        private set => SetProperty(ref _freeSpaceText, value);
    }

    public string LogText
    {
        get => _logText;
        private set => SetProperty(ref _logText, value);
    }

    public bool VerifyHashes
    {
        get => _verifyHashes;
        set => SetProperty(ref _verifyHashes, value);
    }

    public bool KeepSetup
    {
        get => _keepSetup;
        set => SetProperty(ref _keepSetup, value);
    }

    /// <summary>Called when the window is closed during an install: stop the host, then close.</summary>
    public void RequestCloseDuringInstall()
    {
        CloseWhenStopped = true;
        CancelInstall();
    }

    private void SelectArchive(ArchiveItemViewModel? item)
    {
        if (item is null || IsInstalling)
        {
            return;
        }

        int index = Archives.IndexOf(item);
        if (index <= 0)
        {
            return;
        }

        Archives.Move(index, 0);
        UpdateArchiveIndexes();
    }

    private void UpdateArchiveIndexes()
    {
        for (int i = 0; i < Archives.Count; i++)
        {
            Archives[i].SetIndex(i);
            Archives[i].SetSelected(i == 0);
        }

        SelectArchiveCommand.RaiseCanExecuteChanged();
    }

    private void ApplyPreferredOrder()
    {
        if (_preferredOrder.Count == 0)
        {
            return;
        }

        var ordered = Archives
            .OrderBy(a => PreferredIndex(a.Name))
            .ToList();
        for (int i = 0; i < ordered.Count; i++)
        {
            int oldIndex = Archives.IndexOf(ordered[i]);
            if (oldIndex != i)
            {
                Archives.Move(oldIndex, i);
            }
        }
    }

    private int PreferredIndex(string name)
    {
        for (int i = 0; i < _preferredOrder.Count; i++)
        {
            if (_preferredOrder[i].Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return int.MaxValue;
    }

    private void BrowseSetup()
    {
        string? folder = _folderPicker.PickFolder("Pick the setup folder (setup.exe and .bin archives)", SetupPath);
        if (folder is not null)
        {
            SetupPath = folder;
        }
    }

    private void BrowseTarget()
    {
        string? folder = _folderPicker.PickFolder("Pick the install folder", TargetPath);
        if (folder is not null)
        {
            TargetPath = folder;
        }
    }

    private void OnPathsChanged()
    {
        _planReady = false;
        OnPropertyChanged(nameof(CanInstall));
        InstallCommand.RaiseCanExecuteChanged();
        UpdateFreeSpace();
        _ = RefreshPlanAsync();
    }

    private async Task RefreshPlanAsync()
    {
        _planCts?.Cancel();
        _planCts?.Dispose();
        var cts = new CancellationTokenSource();
        _planCts = cts;
        CancellationToken token = cts.Token;

        string setup = SetupPath.Trim();
        string target = TargetPath.Trim();
        Archives.Clear();
        HasArchives = false;
        _planReady = false;
        OnPropertyChanged(nameof(CanInstall));
        InstallCommand.RaiseCanExecuteChanged();

        if (setup.Length == 0)
        {
            PlanTitle = "Install plan";
            SetPlanSummary("Pick the folder that has setup.exe and the .bin archives.", MutedBrush);
            return;
        }

        if (!Directory.Exists(setup))
        {
            PlanTitle = "Install plan";
            SetPlanSummary("Setup folder not found: " + setup, WarningBrush);
            return;
        }

        try
        {
            await Task.Delay(120, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        IReadOnlyList<ArchiveInfo>? archives = null;
        string? error = null;
        var notes = new List<string>();
        try
        {
            archives = await Task.Run(
                () => new Installer(
                    new InstallOptions { SetupDirectory = setup, TargetDirectory = target.Length > 0 ? target : setup },
                    log: notes.Add).Plan(),
                token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (InstallException ex)
        {
            error = ex.Message;
        }
        catch (Exception ex)
        {
            error = ex.Message;
        }

        if (token.IsCancellationRequested)
        {
            return;
        }

        if (error is not null || archives is null)
        {
            PlanTitle = "Install plan";
            SetPlanSummary(error ?? "Could not read the setup folder.", WarningBrush);
            return;
        }

        int index = 0;
        foreach (ArchiveInfo archive in archives)
        {
            Archives.Add(new ArchiveItemViewModel(archive, index++));
        }

        ApplyPreferredOrder();
        UpdateArchiveIndexes();
        HasArchives = Archives.Count > 0;
        PlanTitle = Archives.Count == 1 ? "Install plan \u00b7 1 archive" : $"Install plan \u00b7 {Archives.Count} archives";
        _planReady = Archives.Count > 0;
        UpdatePlanSummary(archives, target);
        OnPropertyChanged(nameof(CanInstall));
        InstallCommand.RaiseCanExecuteChanged();
    }

    private void UpdatePlanSummary(IReadOnlyList<ArchiveInfo> archives, string target)
    {
        int unknownCount = archives.Count(a => a.TotalBytes is null);
        if (unknownCount > 0)
        {
            SetPlanSummary($"Unpacked size is unknown for {unknownCount} archive(s). Extraction still works.", MutedBrush);
            return;
        }

        long unpacked = archives.Sum(a => a.TotalBytes ?? 0);
        long bins = archives.Sum(a => a.SizeBytes);
        if (target.Length == 0)
        {
            SetPlanSummary($"{HumanSize.Format(unpacked)} to unpack. Pick the install folder to check free space.", MutedBrush);
            return;
        }

        long? free = TryGetFreeSpace(target);
        if (free is null)
        {
            SetPlanSummary($"{HumanSize.Format(unpacked)} to unpack from {HumanSize.Format(bins)} of archives.", MutedBrush);
            return;
        }

        long needed = unpacked + Installer.SafetyMarginBytes;
        if (free.Value + bins >= needed)
        {
            SetPlanSummary(
                $"{HumanSize.Format(unpacked)} to unpack. After deleting the archives the drive has {HumanSize.Format(free.Value + bins)} free: enough space.",
                SuccessBrush);
        }
        else
        {
            SetPlanSummary(
                $"Not enough space: {HumanSize.Format(free.Value + bins)} free after deleting the archives, but the install needs {HumanSize.Format(needed)} (with a 400 MB safety margin).",
                DangerBrush);
        }
    }

    private async Task InstallAsync()
    {
        if (IsInstalling)
        {
            return;
        }

        string setup = SetupPath.Trim();
        string target = TargetPath.Trim();
        if (setup.Length == 0 || target.Length == 0)
        {
            return;
        }

        // The codecs need administrator rights: open a new, elevated window for the install.
        if (!Elevation.IsAdministrator() && !_noElevate && !_startedElevated)
        {
            var args = new List<string> { "--elevated", "--setup", setup, "--target", target };
            if (Archives.Count > 0)
            {
                args.Add("--order");
                args.Add(string.Join(",", Archives.Select(a => a.Name)));
            }

            if (KeepSetup)
            {
                args.Add("--keep-setup");
            }

            if (!VerifyHashes)
            {
                args.Add("--no-verify");
            }

            if (Elevation.TryStartElevated(args))
            {
                CloseRequested?.Invoke(this, EventArgs.Empty);
                return;
            }

            AppendLog("ERROR: Administrator rights were not granted. The codecs need them.");
            SetStatus("Administrator rights are required", WarningBrush);
            return;
        }

        _installCts?.Dispose();
        _installCts = new CancellationTokenSource();
        CancellationToken token = _installCts.Token;
        CloseWhenStopped = false;

        _log.Clear();
        LogText = "";
        AppendLog("Installing from " + setup);
        AppendLog("Target folder: " + target);
        foreach (ArchiveItemViewModel item in Archives)
        {
            item.Reset();
        }

        ProgressPercent = 0;
        ProgressDetail = "Reading setup.exe ...";
        _runFiles = 0;
        _runInstalledBytes = 0;
        _runFreedBytes = 0;
        InstalledText = "0 B";
        FreedText = "0 B";
        FilesText = "0";
        SetStatus("Installing", RunningBrush);
        IsInstalling = true;

        var options = new InstallOptions
        {
            SetupDirectory = setup,
            TargetDirectory = target,
            KeepSetup = KeepSetup,
            Verify = VerifyHashes,
            PreferredOrder = Archives.Select(a => a.Name).ToList(),
        };
        var installer = new Installer(options, log: line => _dispatcher.BeginInvoke(() => AppendLog(line)));
        var progress = new Progress<InstallProgress>(OnProgress);
        InstallResult? result = null;
        try
        {
            result = await installer.RunAsync(progress, ev => _dispatcher.BeginInvoke(() => OnInstallEvent(ev)), token);
        }
        catch (Exception ex)
        {
            AppendLog("ERROR: " + ex.Message);
        }
        finally
        {
            IsInstalling = false;
        }

        if (result is null)
        {
            WriteLogFile();
            foreach (ArchiveItemViewModel item in Archives)
            {
                item.MarkStopped();
            }

            SetStatus("Install did not finish", DangerBrush);
            return;
        }

        InstalledText = HumanSize.Format(result.InstalledBytes);
        FreedText = HumanSize.Format(result.FreedBytes);
        FilesText = result.FilesInstalled.ToString("N0", CultureInfo.InvariantCulture);

        if (result.Outcome == InstallOutcome.Success)
        {
            ProgressPercent = 100;
            ProgressDetail = "All archives are installed and removed.";
            SetStatus("Install finished", SuccessBrush);
            _planReady = false;
            SetPlanSummary("All archives are installed. The setup files were removed, so the space is free.", SuccessBrush);
            OnPropertyChanged(nameof(CanInstall));
            InstallCommand.RaiseCanExecuteChanged();
        }
        else
        {
            foreach (ArchiveItemViewModel item in Archives)
            {
                item.MarkStopped();
            }

            SetStatus(
                result.Outcome == InstallOutcome.Cancelled ? "Stopped \u00b7 archive kept" : "Install did not finish",
                result.Outcome == InstallOutcome.Cancelled ? WarningBrush : DangerBrush);
        }

        UpdateFreeSpace();
        WriteLogFile();
        if (CloseWhenStopped)
        {
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void CancelInstall()
    {
        _installCts?.Cancel();
        ProgressDetail = "Stopping ...";
        SetStatus("Stopping", WarningBrush);
    }

    private void OnProgress(InstallProgress progress)
    {
        ProgressPercent = progress.Fraction * 100.0;
        if (progress.Status.Length > 0)
        {
            ProgressDetail = progress.Status;
        }
    }

    private void OnInstallEvent(InstallEvent ev)
    {
        ArchiveItemViewModel? item = ev.ArchiveName is null
            ? null
            : Archives.FirstOrDefault(a => a.Name == ev.ArchiveName);
        switch (ev.Kind)
        {
            case InstallEventKind.ArchiveStarted:
                item?.BeginExtract();
                ProgressDetail = "Extracting " + ev.ArchiveName + " ...";
                break;
            case InstallEventKind.ArchiveChecking:
                item?.BeginCheck(ev.ArchiveFraction);
                break;
            case InstallEventKind.ArchiveProgress:
                item?.SetFraction(ev.ArchiveFraction);
                break;
            case InstallEventKind.ArchiveCompleted:
                item?.Complete(ev.FileCount);
                AddRunProgress(item, ev.FileCount);
                break;
            case InstallEventKind.ArchiveSkipped:
                item?.AlreadyInstalled(ev.FileCount);
                AddRunProgress(item, ev.FileCount);
                break;
            case InstallEventKind.ArchiveDeleted:
                item?.MarkDeleted(ev.FreedBytes);
                _runFreedBytes += ev.FreedBytes;
                FreedText = HumanSize.Format(_runFreedBytes);
                break;
            case InstallEventKind.ArchiveFailed:
                item?.Fail();
                break;
        }
    }

    private void AddRunProgress(ArchiveItemViewModel? item, int fileCount)
    {
        _runFiles += fileCount;
        _runInstalledBytes += item?.Archive.TotalBytes ?? 0;
        FilesText = _runFiles.ToString("N0", CultureInfo.InvariantCulture);
        InstalledText = HumanSize.Format(_runInstalledBytes);
    }

    private async Task CheckForUpdatesAsync(bool manual)
    {
        if (manual)
        {
            StatusNote = "Checking for updates ...";
            AppendLog("Checking for updates ...");
        }

        Version current = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
        UpdateCheckResult result = await UpdateChecker.CheckDetailedAsync(current);
        ApplyUpdateCheck(result, current, manual);
    }

    private void ApplyUpdateCheck(UpdateCheckResult result, Version current, bool manual)
    {
        if (result.Failed)
        {
            if (manual)
            {
                StatusNote = "Could not check for updates. Check your internet connection.";
                AppendLog("Update check failed: GitHub did not answer.");
            }

            return;
        }

        if (result.Update is null)
        {
            if (manual)
            {
                StatusNote = "Helix v" + current.ToString(3) + " is the latest version.";
                AppendLog("Update check: Helix v" + current.ToString(3) + " is the latest version.");
            }

            return;
        }

        UpdateInfo info = result.Update;
        _updateInfo = info;
        _updateUrl = info.ReleaseUrl;
        _updateCanInstall = info.SetupUrl is not null;
        UpdateText = $"Helix {info.Version.ToString(3)} is available";
        UpdateDetailText = _updateCanInstall
            ? "Download the new setup and install it now."
            : "Open the release page to get the new version.";
        UpdateButtonText = _updateCanInstall ? "Update now" : "Open release page";
        UpdateAvailable = true;
        if (manual)
        {
            StatusNote = "A new version is available.";
        }

        AppendLog($"Update available: Helix {info.Version.ToString(3)}");
    }

    /// <summary>Update button: downloads the release setup and starts it, or opens the release page.</summary>
    private async Task RunUpdateAsync()
    {
        if (_updating)
        {
            return;
        }

        if (!_updateCanInstall || _updateInfo is null)
        {
            OpenUpdate();
            return;
        }

        UpdateInfo info = _updateInfo;
        _updating = true;
        UpdateCommand.RaiseCanExecuteChanged();
        UpdateText = $"Helix {info.Version.ToString(3)} is available";
        UpdateDetailText = "Downloading the setup ...";
        UpdateButtonText = "Updating ...";
        StatusNote = "Downloading update ...";
        AppendLog("Downloading update " + (info.SetupName ?? info.Tag) + " ...");

        string setupPath;
        try
        {
            var progress = new Progress<double>(fraction =>
            {
                string percent = fraction.ToString("0%", CultureInfo.InvariantCulture);
                UpdateDetailText = "Downloading the setup ... " + percent;
                StatusNote = "Downloading update ... " + percent;
            });
            setupPath = await UpdateDownloader.DownloadAsync(info, UpdateDownloader.GetDownloadDirectory(), progress);
        }
        catch (Exception e) when (e is UpdateDownloadException or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            AppendLog("ERROR: " + e.Message);
            UpdateDetailText = e.Message;
            UpdateButtonText = "Try again";
            StatusNote = "Update did not finish.";
            _updating = false;
            UpdateCommand.RaiseCanExecuteChanged();
            return;
        }

        AppendLog("Update downloaded: " + setupPath);
        UpdateDetailText = "Starting the setup. Helix closes and starts again.";
        UpdateButtonText = "Updating ...";
        StatusNote = "Starting the update setup ...";
        try
        {
            // The setup needs administrator rights, so Windows shows the UAC prompt here.
            Process.Start(new ProcessStartInfo(setupPath)
            {
                UseShellExecute = true,
                Arguments = "/SILENT /SUPPRESSMSGBOXES /NORESTART /FORCECLOSEAPPLICATIONS",
            });
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            AppendLog("ERROR: Could not start the update setup: " + e.Message);
            UpdateDetailText = "Could not start the setup. Open the release page to install it by hand.";
            UpdateButtonText = "Open release page";
            StatusNote = "Update did not start.";
            _updateCanInstall = false;
            _updating = false;
            UpdateCommand.RaiseCanExecuteChanged();
            return;
        }

        AppendLog("Helix closes so the setup can replace it. Helix starts again when the update is done.");
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OpenUpdate()
    {
        string url = _updateUrl.Length > 0 ? _updateUrl : UpdateChecker.ReleasesPageUrl;
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            AppendLog("Could not open the release page: " + e.Message);
        }
    }

    private void WriteLogFile()
    {
        // Keep the activity log on disk: the next run clears the window log, the file stays.
        try
        {
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "helix-last-run.log"), LogText);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    private void AppendLog(string message)
    {
        _log.Append('[').Append(DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture)).Append("] ").AppendLine(message);
        LogText = _log.ToString();
    }

    private void SetStatus(string text, Brush brush)
    {
        StatusText = text;
        StatusBrush = brush;
    }

    private void SetPlanSummary(string text, Brush brush)
    {
        PlanSummary = text;
        PlanSummaryBrush = brush;
    }

    private void UpdateFreeSpace()
    {
        string target = TargetPath.Trim();
        long? free = target.Length == 0 ? null : TryGetFreeSpace(target);
        if (free is null)
        {
            FreeSpaceText = "Pick the install folder";
            return;
        }

        string root = Path.GetPathRoot(Path.GetFullPath(target))?.TrimEnd('\\') ?? "";
        FreeSpaceText = $"{root} \u00b7 {HumanSize.Format(free.Value)} free";
    }

    private static long? TryGetFreeSpace(string directory)
    {
        try
        {
            string full = Path.GetFullPath(directory);
            string? root = Path.GetPathRoot(full);
            if (string.IsNullOrEmpty(root))
            {
                return null;
            }

            return new DriveInfo(root).AvailableFreeSpace;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static Brush Freeze(string color)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(color)!;
        brush.Freeze();
        return brush;
    }
}
