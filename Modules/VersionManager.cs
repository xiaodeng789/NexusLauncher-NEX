using System.IO;
using System.Net.Http;
using Newtonsoft.Json;
using NexusLauncher.Core;

namespace NexusLauncher.Modules;

public class VersionManifest
{
    [JsonProperty("latest")]
    public LatestVersions? Latest { get; set; }

    [JsonProperty("versions")]
    public List<VersionEntry>? Versions { get; set; }
}

public class LatestVersions
{
    [JsonProperty("release")]
    public string? Release { get; set; }

    [JsonProperty("snapshot")]
    public string? Snapshot { get; set; }
}

public class VersionEntry
{
    [JsonProperty("id")]
    public string? Id { get; set; }

    [JsonProperty("type")]
    public string? Type { get; set; }

    [JsonProperty("url")]
    public string? Url { get; set; }

    [JsonProperty("time")]
    public DateTime Time { get; set; }

    [JsonProperty("releaseTime")]
    public DateTime ReleaseTime { get; set; }
}

public class VersionManager
{
    private static readonly HttpClient _http = new(new HttpClientHandler
    {
        AllowAutoRedirect = true,
        MaxAutomaticRedirections = 5
    })
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    private static VersionManifest? _manifest;
    private static DateTime _lastFetch = DateTime.MinValue;

    private static string GetManifestUrl()
    {
        return NexConfig.Instance.DownloadSource switch
        {
            DownloadSource.BMCLAPI => "https://bmclapi2.bangbang93.com/mc/game/version_manifest_v2.json",
            DownloadSource.Official => "https://piston-meta.mojang.com/mc/game/version_manifest_v2.json",
            _ => "https://bmclapi2.bangbang93.com/mc/game/version_manifest_v2.json"
        };
    }

    public static async Task<VersionManifest?> GetManifestAsync(bool forceRefresh = false)
    {
        if (_manifest != null && !forceRefresh && (DateTime.Now - _lastFetch).TotalHours < 1)
            return _manifest;

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            var response = await _http.GetStringAsync(GetManifestUrl(), cts.Token);
            _manifest = JsonConvert.DeserializeObject<VersionManifest>(response);
            _lastFetch = DateTime.Now;
            return _manifest;
        }
        catch (HttpRequestException ex)
        {
            throw new Exception($"网络请求失败: {ex.Message}");
        }
        catch (OperationCanceledException)
        {
            throw new TimeoutException("请求超时（8秒），请检查网络连接或尝试切换下载源");
        }
        catch (Exception ex)
        {
            throw new Exception($"获取版本清单失败: {ex.Message}");
        }
    }

    public static List<VersionEntry> GetReleaseVersions()
    {
        return _manifest?.Versions?.Where(v => v.Type == "release").OrderByDescending(v => v.ReleaseTime).ToList() ?? new();
    }

    public static List<VersionEntry> GetSnapshotVersions()
    {
        return _manifest?.Versions?.Where(v => v.Type == "snapshot").OrderByDescending(v => v.ReleaseTime).ToList() ?? new();
    }

    public static List<VersionEntry> GetOldVersions()
    {
        // 远古版：通常是指 1.0 之前的版本
        return _manifest?.Versions?.Where(v => IsOldVersion(v.Id)).OrderByDescending(v => v.ReleaseTime).ToList() ?? new();
    }

    public static List<VersionEntry> GetFoolVersions()
    {
        // 愚人节版：根据版本号特征识别
        return _manifest?.Versions?.Where(v => IsFoolVersion(v.Id, v.ReleaseTime)).OrderByDescending(v => v.ReleaseTime).ToList() ?? new();
    }

    public static List<VersionEntry> GetAllVersions()
    {
        return _manifest?.Versions?.OrderByDescending(v => v.ReleaseTime).ToList() ?? new();
    }

    private static bool IsOldVersion(string? versionId)
    {
        if (string.IsNullOrEmpty(versionId)) return false;
        
        // 匹配远古版格式，如 "inf-20100618", "c0.30", "rd-132211" 等
        return versionId.StartsWith("inf-") || 
               versionId.StartsWith("c") || 
               versionId.StartsWith("rd-") ||
               versionId.StartsWith("a") ||
               versionId.StartsWith("b") ||
               versionId.Equals("classic") ||
               versionId.Equals("indev") ||
               versionId.Equals("infdev") ||
               versionId.Equals("alpha") ||
               versionId.Equals("beta");
    }

    private static bool IsFoolVersion(string? versionId, DateTime releaseTime)
    {
        if (string.IsNullOrEmpty(versionId)) return false;
        
        // 检查发布日期是否为4月1日
        if (releaseTime.Month == 4 && releaseTime.Day == 1)
        {
            return true;
        }
        
        // 特定的愚人节版本
        var foolVersions = new List<string>
        {
            "2.0",
            "15w14a",
            "1.rv-pre1",
            "3d shareware v1.34",
            "20w14inf",
            "20w14∞",
            "22w13oneblockatatime",
            "23w13a_or_b",
            "24w14potato",
            "25w14craftmine"
        };
        
        return foolVersions.Contains(versionId);
    }

    public static async Task<string?> GetVersionDetailJsonAsync(string versionId)
    {
        var entry = _manifest?.Versions?.FirstOrDefault(v => v.Id == versionId);
        if (entry?.Url == null) return null;

        try
        {
            var url = GetMirrorUrl(entry.Url);
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            return await _http.GetStringAsync(url, cts.Token);
        }
        catch
        {
            return null;
        }
    }

    private static string GetMirrorUrl(string originalUrl)
    {
        if (NexConfig.Instance.DownloadSource == DownloadSource.BMCLAPI)
        {
            return originalUrl
                .Replace("https://piston-meta.mojang.com", "https://bmclapi2.bangbang93.com")
                .Replace("https://launchermeta.mojang.com", "https://bmclapi2.bangbang93.com");
        }
        return originalUrl;
    }
}
