using System;
using System.Net.Http;
using Newtonsoft.Json;
using System.Reflection;
using System.Threading.Tasks;

namespace NexusLauncher.Modules;

public class AppVersionInfo
{
    [JsonProperty("version")]
    public string? Version { get; set; }

    [JsonProperty("releaseDate")]
    public string? ReleaseDate { get; set; }

    [JsonProperty("downloadUrl")]
    public string? DownloadUrl { get; set; }

    [JsonProperty("changelog")]
    public string? Changelog { get; set; }
}

public class AppVersionChecker
{
    private static readonly HttpClient _http = new()
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    private const string VERSION_CHECK_URL = "https://api.example.com/nexuslauncher/version";
    private const bool USE_MOCK_DATA = true; // 用于测试的模拟数据标志

    public static string GetCurrentVersion()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var version = assembly.GetName().Version;
        return version?.ToString() ?? "1.0.0.0";
    }

    public static async Task<AppVersionInfo?> CheckForUpdatesAsync()
    {
        try
        {
            if (USE_MOCK_DATA)
            {
                // 返回模拟数据，用于测试
                await Task.Delay(1000); // 模拟网络延迟
                return new AppVersionInfo
                {
                    Version = "1.1.0.0",
                    ReleaseDate = "2026-04-07",
                    DownloadUrl = "https://example.com/nexuslauncher/download",
                    Changelog = "- 新增版本检查功能\n- 优化用户界面\n- 修复已知问题"
                };
            }

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var response = await _http.GetStringAsync(VERSION_CHECK_URL, cts.Token);
            var versionInfo = JsonConvert.DeserializeObject<AppVersionInfo>(response);
            return versionInfo;
        }
        catch (HttpRequestException ex)
        {
            throw new Exception($"网络请求失败: {ex.Message}");
        }
        catch (OperationCanceledException)
        {
            throw new TimeoutException("请求超时（10秒），请检查网络连接");
        }
        catch (Exception ex)
        {
            throw new Exception($"检查更新失败: {ex.Message}");
        }
    }

    public static bool IsNewVersionAvailable(string currentVersion, string latestVersion)
    {
        try
        {
            var current = Version.Parse(currentVersion);
            var latest = Version.Parse(latestVersion);
            return latest > current;
        }
        catch
        {
            return false;
        }
    }
}