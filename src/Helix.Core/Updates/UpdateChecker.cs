using System.Text.Json;

namespace Helix.Core.Updates;

/// <summary>A newer release that is available for download.</summary>
public sealed record UpdateInfo(Version Version, string Tag, string ReleaseUrl, string? Notes);

/// <summary>
/// Checks the latest GitHub release of Helix. The check is quiet: a network error or a bad
/// answer returns null, and the app keeps working.
/// </summary>
public static class UpdateChecker
{
    public const string LatestReleaseUrl = "https://api.github.com/repos/ar3xh/helix/releases/latest";
    public const string ReleasesPageUrl = "https://github.com/ar3xh/helix/releases";

    /// <summary>Returns the latest release when it is newer than <paramref name="currentVersion"/>.</summary>
    public static async Task<UpdateInfo?> CheckAsync(Version currentVersion, CancellationToken cancellationToken = default)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Helix/" + Normalize(currentVersion).ToString(3));
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            using HttpResponseMessage response = await http.GetAsync(LatestReleaseUrl, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            string json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return ParseLatestRelease(json, currentVersion);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or JsonException)
        {
            return null;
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

            return new UpdateInfo(latest, tag, url, GetString(root, "body"));
        }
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
