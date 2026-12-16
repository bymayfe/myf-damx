using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace DivAcerManagerMax;

/// <summary>Looks for a newer release of this project on GitHub.</summary>
public static class UpdateChecker
{
    public const string ProjectUrl = "https://github.com/bymayfe/myf-damx";
    public const string ReleasesUrl = ProjectUrl + "/releases/latest";
    private const string ApiUrl = "https://api.github.com/repos/bymayfe/myf-damx/releases/latest";

    public static Version Current { get; } =
        Normalize(typeof(UpdateChecker).Assembly.GetName().Version ?? new Version(0, 0, 0));

    /// <returns>The newer version, or null when this one is the latest.</returns>
    public static async Task<Version?> FindNewerAsync()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("myf-damx");
        using var json = JsonDocument.Parse(await http.GetStringAsync(ApiUrl));

        var tag = json.RootElement.GetProperty("tag_name").GetString() ?? "";
        if (!Version.TryParse(tag.TrimStart('v'), out var latest))
            throw new FormatException($"Unexpected release tag: {tag}");

        latest = Normalize(latest);
        return latest > Current ? latest : null;
    }

    private static Version Normalize(Version v)
    {
        return new Version(v.Major, v.Minor, Math.Max(v.Build, 0));
    }
}
