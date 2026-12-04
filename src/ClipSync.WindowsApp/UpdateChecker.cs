using System.Reflection;
using System.Text.Json;

namespace ClipSync.WindowsApp;

/// <summary>
/// Looks up the latest GitHub release and reports it when it is newer than
/// this build. The release workflow stamps the tag into the version
/// (-p:Version), so local builds keep the default 1.0.0 and are skipped.
/// </summary>
internal static class UpdateChecker
{
    private const string LatestReleaseApi = "https://api.github.com/repos/vaz1306011/ClipSync/releases/latest";
    /// <summary>The version of a build made without -p:Version (a local build).</summary>
    internal static readonly Version UnstampedVersion = new(1, 0, 0, 0);

    public static async Task<(string Tag, string Url)?> FindNewerReleaseAsync()
    {
        var current = Assembly.GetExecutingAssembly().GetName().Version;
        if (current is null || current == UnstampedVersion)
            return null;

        return await FetchLatestReleaseAsync() is { } latest && IsNewer(latest.Tag, current) ? latest : null;
    }

    /// <summary>The latest release, or null when GitHub can't be reached.</summary>
    public static async Task<(string Tag, string Url)?> FetchLatestReleaseAsync()
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            // GitHub's API rejects requests without a User-Agent.
            http.DefaultRequestHeaders.UserAgent.ParseAdd("ClipSync-UpdateCheck");
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

            using var doc = JsonDocument.Parse(await http.GetStringAsync(LatestReleaseApi));
            var root = doc.RootElement;
            var tag = root.GetProperty("tag_name").GetString();
            var url = root.GetProperty("html_url").GetString();

            return tag is not null && url is not null ? (tag, url) : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException
                                   or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            // Offline, rate-limited, or no release yet: try again next start.
            return null;
        }
    }

    /// <summary>Whether a release tag such as "v3.1.0" is newer than the installed version.</summary>
    internal static bool IsNewer(string tag, Version installed)
    {
        if (!Version.TryParse(tag.TrimStart('v', 'V'), out var latest))
            return false;

        // Compare as major.minor.patch: tags have three parts, the assembly four.
        return latest > new Version(installed.Major, installed.Minor, Math.Max(installed.Build, 0));
    }
}
