using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Helix.Core.Archive;
using Helix.Core.Util;

namespace Helix.App.ViewModels;

public enum ArchiveStatus
{
    Waiting,
    Extracting,
    Checked,
    Skipped,
    Deleted,
    Failed,
    Kept,
}

/// <summary>One archive card in the install plan list.</summary>
public sealed class ArchiveItemViewModel : ObservableObject
{
    private static readonly Brush WaitingBrush = Freeze("#94A3B8");
    private static readonly Brush WaitingBadge = Freeze("#1E293B");
    private static readonly Brush WorkingBrush = Freeze("#7DD3FC");
    private static readonly Brush WorkingBadge = Freeze("#0C2A44");
    private static readonly Brush CheckedBrush = Freeze("#A7F3D0");
    private static readonly Brush CheckedBadge = Freeze("#0C3328");
    private static readonly Brush DeletedBrush = Freeze("#34D399");
    private static readonly Brush DeletedBadge = Freeze("#0E3B2E");
    private static readonly Brush FailedBrush = Freeze("#FCA5A5");
    private static readonly Brush FailedBadge = Freeze("#3F1D1D");

    private string _indexText;
    private bool _isSelected;
    private ArchiveStatus _status = ArchiveStatus.Waiting;
    private double _fraction;
    private string _statusText = "Waiting";
    private Brush _statusBrush = WaitingBrush;
    private Brush _badgeBrush = WaitingBadge;
    private Visibility _progressVisibility = Visibility.Collapsed;

    public ArchiveItemViewModel(ArchiveInfo archive, int index)
    {
        Archive = archive;
        _indexText = (index + 1).ToString("00", CultureInfo.InvariantCulture);
        Name = archive.Name;
        string unpacked = archive.TotalBytes is long total
            ? HumanSize.Format(total) + " unpacked"
            : "unpacked size unknown";
        string count = archive.Entries is null
            ? ""
            : archive.Entries.Count == 1
                ? "1 file"
                : string.Create(CultureInfo.InvariantCulture, $"{archive.Entries.Count:N0} files");
        MetaText = string.Join("  \u00b7  ", new[] { HumanSize.Format(archive.SizeBytes) + " archive", unpacked, count }.Where(s => s.Length > 0));
    }

    public ArchiveInfo Archive { get; }

    public string IndexText
    {
        get => _indexText;
        private set => SetProperty(ref _indexText, value);
    }

    public string Name { get; }

    public string MetaText { get; }

    /// <summary>True for the archive that the user selected to extract first.</summary>
    public bool IsSelected
    {
        get => _isSelected;
        private set => SetProperty(ref _isSelected, value);
    }

    public void SetSelected(bool selected) => IsSelected = selected;

    public ArchiveStatus Status => _status;

    public double Fraction
    {
        get => _fraction;
        private set => SetProperty(ref _fraction, value);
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

    public Brush BadgeBrush
    {
        get => _badgeBrush;
        private set => SetProperty(ref _badgeBrush, value);
    }

    public Visibility ProgressVisibility
    {
        get => _progressVisibility;
        private set => SetProperty(ref _progressVisibility, value);
    }

    public void Reset()
    {
        _status = ArchiveStatus.Waiting;
        Fraction = 0;
        StatusText = "Waiting";
        StatusBrush = WaitingBrush;
        BadgeBrush = WaitingBadge;
        ProgressVisibility = Visibility.Collapsed;
    }

    /// <summary>Updates the position number shown on the card after the user moves it.</summary>
    public void SetIndex(int index)
    {
        IndexText = (index + 1).ToString("00", CultureInfo.InvariantCulture);
    }

    public void BeginExtract()
    {
        _status = ArchiveStatus.Extracting;
        Fraction = 0;
        StatusText = "Extracting";
        StatusBrush = WorkingBrush;
        BadgeBrush = WorkingBadge;
        ProgressVisibility = Visibility.Visible;
    }

    public void BeginCheck(double archiveFraction)
    {
        _status = ArchiveStatus.Checked;
        Fraction = Math.Clamp(archiveFraction, 0.0, 1.0) * 100.0;
        StatusText = "Checking";
        StatusBrush = WorkingBrush;
        BadgeBrush = WorkingBadge;
        ProgressVisibility = Visibility.Visible;
    }

    public void SetFraction(double archiveFraction)
    {
        double percent = Math.Clamp(archiveFraction, 0.0, 1.0) * 100.0;
        if (Math.Abs(percent - _fraction) < 0.05 && percent < 100.0)
        {
            return;
        }

        Fraction = percent;
    }

    public void Complete(int fileCount)
    {
        _status = ArchiveStatus.Checked;
        Fraction = 100;
        StatusText = fileCount <= 0
            ? "Extracted"
            : fileCount == 1
                ? "Checked \u00b7 1 file"
                : string.Create(CultureInfo.InvariantCulture, $"Checked \u00b7 {fileCount:N0} files");
        StatusBrush = CheckedBrush;
        BadgeBrush = CheckedBadge;
        ProgressVisibility = Visibility.Collapsed;
    }

    /// <summary>The files of this archive were already complete in the game folder: no extraction was needed.</summary>
    public void AlreadyInstalled(int fileCount)
    {
        _status = ArchiveStatus.Skipped;
        Fraction = 100;
        StatusText = fileCount == 1
            ? "Already in place \u00b7 1 file"
            : string.Create(CultureInfo.InvariantCulture, $"Already in place \u00b7 {fileCount:N0} files");
        StatusBrush = DeletedBrush;
        BadgeBrush = DeletedBadge;
        ProgressVisibility = Visibility.Collapsed;
    }

    public void MarkDeleted(long freedBytes)
    {
        _status = ArchiveStatus.Deleted;
        Fraction = 100;
        StatusText = "Deleted \u00b7 " + HumanSize.Format(freedBytes) + " freed";
        StatusBrush = DeletedBrush;
        BadgeBrush = DeletedBadge;
        ProgressVisibility = Visibility.Collapsed;
    }

    public void Fail()
    {
        _status = ArchiveStatus.Failed;
        StatusText = "Kept \u00b7 not deleted";
        StatusBrush = FailedBrush;
        BadgeBrush = FailedBadge;
        ProgressVisibility = Visibility.Collapsed;
    }

    public void MarkStopped()
    {
        if (_status == ArchiveStatus.Extracting)
        {
            _status = ArchiveStatus.Kept;
            StatusText = "Kept \u00b7 not deleted";
            StatusBrush = WaitingBrush;
            BadgeBrush = WaitingBadge;
            ProgressVisibility = Visibility.Collapsed;
        }
        else if (_status == ArchiveStatus.Waiting)
        {
            StatusText = "Not started";
        }
    }

    private static Brush Freeze(string color)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(color)!;
        brush.Freeze();
        return brush;
    }
}
