using System.Security.Cryptography;

namespace Helix.Core.Updates;

/// <summary>The update setup could not be downloaded or does not match its checksum.</summary>
public sealed class UpdateDownloadException : Exception
{
    public UpdateDownloadException(string message)
        : base(message)
    {
    }

    public UpdateDownloadException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>Downloads the setup file of a newer release and checks its SHA-256 hash.</summary>
public static class UpdateDownloader
{
    private const string FilePrefix = "Helix-Setup-";

    /// <summary>The folder that holds downloaded update setups.</summary>
    public static string GetDownloadDirectory() => Path.Combine(Path.GetTempPath(), "helix-update");

    /// <summary>
    /// Downloads the release setup into <paramref name="directory"/> and returns its path. The
    /// file is checked against the SHA-256 digest of the release asset when GitHub gives one.
    /// </summary>
    public static async Task<string> DownloadAsync(
        UpdateInfo info,
        string directory,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Helix/" + info.Version.ToString(3));
        return await DownloadAsync(info, directory, http, progress, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Same as <see cref="DownloadAsync(UpdateInfo, string, IProgress{double}?, CancellationToken)"/>, with a given HTTP client.</summary>
    public static async Task<string> DownloadAsync(
        UpdateInfo info,
        string directory,
        HttpClient http,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (info.SetupUrl is null || info.SetupName is null)
        {
            throw new UpdateDownloadException("This release has no setup file. Open the release page to download it.");
        }

        if (!UpdateChecker.IsSetupAssetName(info.SetupName))
        {
            throw new UpdateDownloadException("This release has an unexpected setup file name. Open the release page to download it.");
        }

        string destination = Path.Combine(directory, info.SetupName);
        string partial = destination + ".part";
        try
        {
            Directory.CreateDirectory(directory);
            CleanOldSetups(directory, destination);

            using HttpResponseMessage response = await http
                .GetAsync(info.SetupUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            long total = response.Content.Headers.ContentLength ?? info.SetupSize;
            await using Stream input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using var output = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            byte[] buffer = new byte[81920];
            long done = 0;
            int read;
            while ((read = await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                hash.AppendData(buffer, 0, read);
                done += read;
                if (total > 0)
                {
                    progress?.Report(Math.Clamp((double)done / total, 0.0, 1.0));
                }
            }

            await output.FlushAsync(cancellationToken).ConfigureAwait(false);
            string actual = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
            if (info.SetupSha256 is not null && !string.Equals(actual, info.SetupSha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new UpdateDownloadException("The downloaded setup file is damaged (SHA-256 does not match). Try again.");
            }

            output.Close();
            File.Move(partial, destination, overwrite: true);
            progress?.Report(1.0);
            return destination;
        }
        catch (UpdateDownloadException)
        {
            throw;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            throw new UpdateDownloadException("Could not download the update: " + e.Message, e);
        }
        finally
        {
            try
            {
                if (File.Exists(partial))
                {
                    File.Delete(partial);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // A left-over .part file is removed by the next download.
            }
        }
    }

    private static void CleanOldSetups(string directory, string keepPath)
    {
        try
        {
            foreach (string file in Directory.EnumerateFiles(directory, FilePrefix + "*.exe"))
            {
                if (!string.Equals(file, keepPath, StringComparison.OrdinalIgnoreCase))
                {
                    File.Delete(file);
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Old downloads in the temp folder do not stop an update.
        }
    }
}
