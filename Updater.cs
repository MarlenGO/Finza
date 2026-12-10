using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;

namespace Finza;

// Обновления из релизов GitHub
static class Updater
{
    const string Repo = "MarlenGO/Finza";
    static readonly HttpClient http = MakeClient();

    public class Release
    {
        public Version Version;
        public string Notes;
        public string MsiUrl;
        public string MsiName;
    }

    public static Version Current
    {
        get
        {
            var v = typeof(Updater).Assembly.GetName().Version ?? new Version(0, 0, 0);
            return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
        }
    }

    public static string CurrentText => Current.ToString(3);

    public static bool AutoCheck => Db.GetSetting("update_check", "1") == "1";

    static HttpClient MakeClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Finza-Updater");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }

    // Новее текущей или null
    public static async Task<Release> CheckAsync()
    {
        string json = await http.GetStringAsync($"https://api.github.com/repos/{Repo}/releases/latest");
        Db.SetSetting("update_last", DateTime.Now.ToString("o"));
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        string tag = root.GetProperty("tag_name").GetString() ?? "";
        if (!Version.TryParse(tag.TrimStart('v', 'V'), out var version))
            return null;
        version = new Version(version.Major, version.Minor, Math.Max(0, version.Build));
        if (version <= Current)
            return null;

        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            string name = asset.GetProperty("name").GetString() ?? "";
            if (!name.EndsWith(".msi", StringComparison.OrdinalIgnoreCase))
                continue;
            return new Release
            {
                Version = version,
                Notes = root.TryGetProperty("body", out var body) ? body.GetString() ?? "" : "",
                MsiUrl = asset.GetProperty("browser_download_url").GetString(),
                MsiName = name
            };
        }
        return null;
    }

    // Пора проверять сами
    public static bool Due()
    {
        if (!AutoCheck)
            return false;
        string last = Db.GetSetting("update_last");
        return last == null || !DateTime.TryParse(last, out var when) || DateTime.Now - when > TimeSpan.FromHours(20);
    }

    public static async Task<string> DownloadAsync(Release release)
    {
        string dir = Path.Combine(Path.GetTempPath(), "Finza-update");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, Path.GetFileName(release.MsiName));
        using (var response = await http.GetAsync(release.MsiUrl, HttpCompletionOption.ResponseHeadersRead))
        {
            response.EnsureSuccessStatusCode();
            using var file = File.Create(path);
            await response.Content.CopyToAsync(file);
        }
        return path;
    }

    // Установщик сам запустит Finza
    public static void StartInstall(string msi)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = "msiexec.exe",
            Arguments = $"/i \"{msi}\" /passive /norestart",
            UseShellExecute = false
        });
    }
}
