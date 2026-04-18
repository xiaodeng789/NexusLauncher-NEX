using System.IO;
using Newtonsoft.Json;

namespace NexusLauncher.Core;

public class NexConfig
{
    private static NexConfig? _instance;
    private static readonly string ConfigPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "NexConfig.json");

    public static NexConfig Instance => _instance ??= LoadOrCreate();

    public ThemeMode ThemeMode { get; set; } = ThemeMode.Dark;
    public double WindowWidth { get; set; } = 1100;
    public double WindowHeight { get; set; } = 650;
    public double WindowLeft { get; set; } = -1;
    public double WindowTop { get; set; } = -1;
    public string? McFolderPath { get; set; }
    public string? JavaPath { get; set; }
    public int MaxMemoryMB { get; set; } = 4096;
    public int MinMemoryMB { get; set; } = 512;
    public string? JvmArgs { get; set; }
    public string? GameArgs { get; set; }
    public DownloadSource DownloadSource { get; set; } = DownloadSource.BMCLAPI;
    public int DownloadThreads { get; set; } = 16;
    public LoginType LastLoginType { get; set; } = LoginType.Offline;
    public string? LastPlayerName { get; set; }
    public string? AccessToken { get; set; }
    public string? RefreshToken { get; set; }
    public string? Uuid { get; set; }
    public InstanceIsolationMode IsolationMode { get; set; } = InstanceIsolationMode.ModOnly;
    public bool AutoSelectJava { get; set; } = true;
    public bool ShowGameLog { get; set; } = false;
    public bool CheckUpdateOnStart { get; set; } = true;
    public string? AuthServerUrl { get; set; }
    public int LaunchCount { get; set; } = 0;
    public bool EnableAnimation { get; set; } = true;
    public double AccentHue { get; set; } = 200;

    private static NexConfig LoadOrCreate()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                var json = File.ReadAllText(ConfigPath);
                var config = JsonConvert.DeserializeObject<NexConfig>(json) ?? new NexConfig();
                // 调试信息
                Console.WriteLine($"配置已从: {ConfigPath} 加载");
                Console.WriteLine($"DownloadThreads: {config.DownloadThreads}");
                return config;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"加载配置失败: {ex.Message}");
        }

        var newConfig = new NexConfig();
        newConfig.Save();
        Console.WriteLine("创建新配置并保存");
        return newConfig;
    }

    public void Save()
    {
        try
        {
            var json = JsonConvert.SerializeObject(this, Formatting.Indented);
            File.WriteAllText(ConfigPath, json);
            // 调试信息
            Console.WriteLine($"配置已保存到: {ConfigPath}");
            Console.WriteLine($"DownloadThreads: {DownloadThreads}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"保存配置失败: {ex.Message}");
        }
    }
}
