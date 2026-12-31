using System.Net;
using System.Text.Json;

namespace Helix.Core.Updates;

/// <summary>
/// A newer release that is available for download. <see cref="SetupUrl"/> points to the
/// <c>Helix-Setup-*.exe</c> asset when the release has one.
/// </summary>
public sealed record UpdateInfo(
    Version Version,
    string Tag,
    string ReleaseUrl,
    string? Notes,
    string? SetupUrl = null,
    string? SetupName = null,
    long SetupSize = 0,
    string? SetupSha256 = null);

/// <summary>
/// Result of an update check: a newer release (<see cref="Update"/>), no newer release, or a
/// failed request (<see cref="Failed"/> is true, for example with no internet connection).
/// </summary>
public sealed record UpdateCheckResult(UpdateInfo? Update, bool Failed)
{
    public static UpdateCheckResult UpToDate { get; } = new(null, false);

    public static UpdateCheckResult Failure { get; } = new(null, true);
}

/// <summary>
/// Checks the latest GitHub release of Helix. The check is quiet: a network error or a bad
/// answer gives null (or a failed result), and the app keeps working.
/// </summary>
public static class UpdateChecker
{
    public const string LatestReleaseUrl = "https://api.github.com/repos/ar3xh/helix/releases/latest";
    public const string ReleasesPageUrl = "https://github.com/ar3xh/helix/releases";
    public const string SetupAssetPrefix = "Helix-Setup-";

    /// <summary>Returns the latest release when it is newer than <paramref name="currentVersion"/>.</summary>
    public static async Task<UpdateInfo?> CheckAsync(Version currentVersion, CancellationToken cancellationToken = default)
    {
        UpdateCheckResult result = await CheckDetailedAsync(currentVersion, cancellationToken).ConfigureAwait(false);
        return result.Update;
    }

    /// <summary>
    /// Like <see cref="CheckAsync"/>, but it also tells a failed request apart from "no newer
    /// version", so a manual check can show the right message.
    /// </summary>
    public static async Task<UpdateCheckResult> CheckDetailedAsync(Version currentVersion, CancellationToken cancellationToken = default)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Helix/" + Normalize(currentVersion).ToString(3));
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            using HttpResponseMessage response = await http.GetAsync(LatestReleaseUrl, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                // The repository has no published release yet:
                // there is nothing newer to install.
                return UpdateCheckResult.UpToDate;
            }

            if (!response.IsSuccessStatusCode)
            {
                return UpdateCheckResult.Failure;
            }

            string json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return new UpdateCheckResult(ParseLatestRelease(json, currentVersion), false);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or JsonException)
        {
            return UpdateCheckResult.Failure;
        }
    }

    /// <summary>
    /// Reads the answer of the GitHub "latest release" API and returns it when it is newer than
    /// <paramref name="currentVersion"/>. Drafts, pre-releases and unreadable answers give null.
    /// </summary>
    public static UpdateInfo? ParseLatestRelease(string json, Version currentVersion)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }

        using (document)
        {
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (IsTrue(root, "draft") || IsTrue(root, "prerelease"))
            {
                return null;
            }

            string? tag = GetString(root, "tag_name");
            string? url = GetString(root, "html_url");
            if (tag is null || url is null)
            {
                return null;
            }

            Version? latest = ParseTag(tag);
            if (latest is null || !IsNewer(latest, currentVersion))
            {
                return null;
            }

            string? setupUrl = null;
            string? setupName = null;
            long setupSize = 0;
            string? setupSha256 = null;
            if (root.TryGetProperty("assets", out JsonElement assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement asset in assets.EnumerateArray())
                {
                    if (asset.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    string? name = GetString(asset, "name");
                    string? downloadUrl = GetString(asset, "browser_download_url");
                    if (name is null || downloadUrl is null || !IsSetupAssetName(name))
                    {
                        continue;
                    }

                    setupName = name;
                    setupUrl = downloadUrl;
                    if (asset.TryGetProperty("size", out JsonElement sizeValue) && sizeValue.TryGetInt64(out long size))
                    {
                        setupSize = size;
                    }

                    setupSha256 = ParseSha256Digest(GetString(asset, "digest"));
                    break;
                }
            }

            return new UpdateInfo(latest, tag, url, GetString(root, "body"), setupUrl, setupName, setupSize, setupSha256);
        }
    }

    /// <summary>True when <paramref name="name"/> is a setup file attached to a release.</summary>
    public static bool IsSetupAssetName(string name) =>
        name.StartsWith(SetupAssetPrefix, StringComparison.OrdinalIgnoreCase)
        && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Reads a GitHub asset digest such as "sha256:ab12..." into 64 lowercase hex characters.
    /// Other values give null.
    /// </summary>
    public static string? ParseSha256Digest(string? digest)
    {
        if (string.IsNullOrWhiteSpace(digest))
        {
            return null;
        }

        string text = digest.Trim();
        const string prefix = "sha256:";
        if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            text = text[prefix.Length..];
        }

        if (text.Length != 64)
        {
            return null;
        }

        foreach (char c in text)
        {
            if (!Uri.IsHexDigit(c))
            {
                return null;
            }
        }

        return text.ToLowerInvariant();
    }

    /// <summary>Reads a release tag such as "v1.2.0" or "1.2.0" into a version.</summary>
    public static Version? ParseTag(string tag)
    {
        string text = tag.Trim();
        if (text.StartsWith('v') || text.StartsWith('V'))
        {
            text = text[1..];
        }

        int cut = text.IndexOfAny(new[] { '-', '+', ' ' });
        if (cut >= 0)
        {
            text = text[..cut];
        }

        return Version.TryParse(text, out Version? version) ? Normalize(version) : null;
    }

    /// <summary>True when <paramref name="latest"/> is newer than <paramref name="current"/>.</summary>
    public static bool IsNewer(Version latest, Version current) => Normalize(latest) > Normalize(current);

    private static Version Normalize(Version version) =>
        new(version.Major, version.Minor, Math.Max(0, version.Build));

    private static bool IsTrue(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.True;

    private static string? GetString(JsonElement root, string name) =>
        root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
