using System.Globalization;

namespace StreamInstall.Cli;

/// <summary>Single-line progress bar and log lines on a console, safe to call from several threads.</summary>
internal sealed class ConsoleReporter
{
    private readonly object _gate = new();
    private bool _redirected = Console.IsOutputRedirected;
    private int _lastLength;
    private int _lastReportedPercent = -1;

    public void Log(string message)
    {
        lock (_gate)
        {
            ClearLine();
            Console.WriteLine(message);
        }
    }

    public void Progress(double fraction, string text)
    {
        lock (_gate)
        {
            int percent = (int)Math.Round(Math.Clamp(fraction, 0.0, 1.0) * 100);
            int filled = percent * 30 / 100;
            string bar = new string('#', filled).PadRight(30);
            string status = text.Length > 50 ? text[..50] : text;

            if (_redirected)
            {
                // In a file or pipe a carriage return cannot overwrite the old line, so print only new percents.
                if (percent == _lastReportedPercent)
                {
                    return;
                }

                _lastReportedPercent = percent;
                Console.WriteLine("  [" + bar + "] " + percent.ToString(CultureInfo.InvariantCulture).PadLeft(3) + "%  " + status);
                return;
            }

            string line = "  [" + bar + "] " + percent.ToString(CultureInfo.InvariantCulture).PadLeft(3) + "%  " + status;
            if (line.Length < _lastLength)
            {
                line = line.PadRight(_lastLength);
            }

            Console.Write('\r' + line);
            _lastLength = line.Length;
        }
    }

    public void Finish()
    {
        lock (_gate)
        {
            ClearLine();
        }
    }

    private void ClearLine()
    {
        if (_lastLength > 0)
        {
            Console.Write('\r' + new string(' ', _lastLength) + '\r');
            _lastLength = 0;
        }
    }
}

/// <summary>IProgress that runs the handler right away on the calling thread.</summary>
internal sealed class SyncProgress<T> : IProgress<T>
{
    private readonly Action<T> _handler;

    public SyncProgress(Action<T> handler) => _handler = handler;

    public void Report(T value) => _handler(value);
}
