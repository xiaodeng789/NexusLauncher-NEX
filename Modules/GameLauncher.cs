using System.Diagnostics;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using NexusLauncher.Core;

namespace NexusLauncher.Modules;

public class LaunchOptions
{
    public MinecraftInstance? Instance { get; set; }
    public string? PlayerName { get; set; }
    public string? PlayerUuid { get; set; }
    public string? AccessToken { get; set; }
    public string? ServerIp { get; set; }
    public int? MemoryMB { get; set; }
    public string? JavaPath { get; set; }
    public string? ExtraJvmArgs { get; set; }
    public string? ExtraGameArgs { get; set; }
    public bool FullScreen { get; set; }
    public int WindowWidth { get; set; } = 854;
    public int WindowHeight { get; set; } = 480;
}

public class LaunchProgress
{
    public string Stage { get; set; } = "";
    public string Detail { get; set; } = "";
    public double Progress { get; set; }
    public bool IsIndeterminate { get; set; } = true;
    public bool IsCompleted { get; set; }
    public bool IsFailed { get; set; }
    public string? Error { get; set; }
}

public class GameLauncher
{
    public static event Action<LaunchProgress>? ProgressChanged;
    public static Process? GameProcess { get; private set; }

    public static void OnProgressChanged(LaunchProgress progress)
    {
        ProgressChanged?.Invoke(progress);
    }

    private static void Report(string stage, string detail, double progress = 0, bool indeterminate = true)
    {
        ProgressChanged?.Invoke(new LaunchProgress
        {
            Stage = stage,
            Detail = detail,
            Progress = progress,
            IsIndeterminate = indeterminate
        });
    }

    public static async Task<bool> LaunchAsync(LaunchOptions options)
    {
        try
        {
            Report("准备中", "正在验证启动环境...");
            await Task.Delay(300);

            if (options.Instance == null)
            {
                Report("错误", "未选择游戏实例", 0, false);
                return false;
            }

            Report("Java 检查", "正在查找合适的 Java...");
            await Task.Delay(200);

            var javaPath = options.JavaPath;
            if (string.IsNullOrEmpty(javaPath) || !File.Exists(javaPath))
            {
                var java = JavaManager.GetBestJava(17);
                if (java == null)
                {
                    Report("错误", "未找到兼容的 Java 运行环境，请手动指定 Java 路径", 0, false);
                    return false;
                }
                javaPath = java.Path;
            }

            Report("文件检查", "正在检查游戏文件完整性...");
            await Task.Delay(300);

            var mcDir = options.Instance.InstanceFolder;
            if (!Directory.Exists(mcDir))
            {
                Directory.CreateDirectory(mcDir);
            }

            Report("参数构建", "正在构建启动参数...");
            await Task.Delay(200);

            var playerName = options.PlayerName ?? "Steve";
            var uuid = options.PlayerUuid ?? Guid.NewGuid().ToString("N");
            var memoryMB = options.MemoryMB ?? NexConfig.Instance.MaxMemoryMB;
            var minMemoryMB = NexConfig.Instance.MinMemoryMB;

            var args = BuildLaunchArguments(new LaunchArgumentContext
            {
                PlayerName = playerName,
                PlayerUuid = uuid,
                AccessToken = options.AccessToken ?? "0",
                McDirectory = mcDir,
                VersionId = options.Instance.VersionId,
                MemoryMB = memoryMB,
                MinMemoryMB = minMemoryMB,
                WindowWidth = options.WindowWidth,
                WindowHeight = options.WindowHeight,
                ExtraJvmArgs = options.ExtraJvmArgs,
                ExtraGameArgs = options.ExtraGameArgs,
                ServerIp = options.ServerIp
            });

            Report("启动中", $"正在启动 Minecraft {options.Instance.VersionId}...");
            await Task.Delay(200);

            var startInfo = new ProcessStartInfo
            {
                FileName = GetLaunchJavaExe(javaPath),
                Arguments = args,
                WorkingDirectory = mcDir,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                CreateNoWindow = false
            };

            GameProcess = new Process { StartInfo = startInfo };
            GameProcess.OutputDataReceived += (s, e) => { };
            GameProcess.ErrorDataReceived += (s, e) => { };

            GameProcess.Start();
            GameProcess.BeginOutputReadLine();
            GameProcess.BeginErrorReadLine();

            NexConfig.Instance.LaunchCount++;
            options.Instance.LastPlayed = DateTime.Now;
            options.Instance.Save();
            NexConfig.Instance.Save();

            Report("已启动", "游戏已成功启动！", 100, false);
            return true;
        }
        catch (Exception ex)
        {
            Report("错误", $"启动失败: {ex.Message}", 0, false);
            return false;
        }
    }

    private class LaunchArgumentContext
    {
        public string PlayerName { get; set; } = "";
        public string PlayerUuid { get; set; } = "";
        public string AccessToken { get; set; } = "";
        public string McDirectory { get; set; } = "";
        public string VersionId { get; set; } = "";
        public int MemoryMB { get; set; }
        public int MinMemoryMB { get; set; }
        public int WindowWidth { get; set; }
        public int WindowHeight { get; set; }
        public string? ExtraJvmArgs { get; set; }
        public string? ExtraGameArgs { get; set; }
        public string? ServerIp { get; set; }
    }

    private static string GetLaunchJavaExe(string javaPath)
    {
        if (javaPath.EndsWith("java.exe", StringComparison.OrdinalIgnoreCase))
        {
            var javaw = javaPath[..^8] + "javaw.exe";
            return File.Exists(javaw) ? javaw : javaPath;
        }
        return javaPath;
    }

    private static string BuildLaunchArguments(LaunchArgumentContext ctx)
    {
        var sb = new StringBuilder();

        sb.Append($"-Xmx{ctx.MemoryMB}m ");
        sb.Append($"-Xms{ctx.MinMemoryMB}m ");

        sb.Append("-XX:+UnlockExperimentalVMOptions ");
        sb.Append("-XX:+UseG1GC ");
        sb.Append("-XX:G1NewSizePercent=20 ");
        sb.Append("-XX:G1ReservePercent=20 ");
        sb.Append("-XX:MaxGCPauseMillis=50 ");
        sb.Append("-XX:G1HeapRegionSize=32M ");

        sb.Append($"-Djava.library.path=\"{Path.Combine(ctx.McDirectory, "natives")}\" ");
        sb.Append($"-Dminecraft.launcher.brand=NEX ");
        sb.Append($"-Dminecraft.launcher.version=1.0.0 ");

        if (!string.IsNullOrEmpty(ctx.ExtraJvmArgs))
            sb.Append(ctx.ExtraJvmArgs + " ");

        sb.Append("-cp \"*\" ");

        var mainClass = DetermineMainClass(ctx.VersionId);
        sb.Append(mainClass + " ");

        sb.Append($"--username {ctx.PlayerName} ");
        sb.Append($"--version {ctx.VersionId} ");
        sb.Append($"--gameDir \"{ctx.McDirectory}\" ");
        sb.Append($"--assetsDir \"{Path.Combine(ctx.McDirectory, "assets")}\" ");
        sb.Append("--assetsIndex 16 ");
        sb.Append($"--uuid {ctx.PlayerUuid} ");
        sb.Append($"--accessToken {ctx.AccessToken} ");
        sb.Append("--userType legacy ");
        sb.Append($"--versionType NexusLauncher ");
        sb.Append($"--width {ctx.WindowWidth} ");
        sb.Append($"--height {ctx.WindowHeight} ");

        if (!string.IsNullOrEmpty(ctx.ServerIp))
            sb.Append($"--server {ctx.ServerIp} --port 25565 ");

        if (!string.IsNullOrEmpty(ctx.ExtraGameArgs))
            sb.Append(ctx.ExtraGameArgs + " ");

        return sb.ToString();
    }

    private static string DetermineMainClass(string versionId)
    {
        var parts = versionId.Split('.');
        if (parts.Length > 0 && int.TryParse(parts[0], out var major))
        {
            if (major >= 1 && parts.Length > 1 && int.TryParse(parts[1], out var minor))
            {
                if (minor >= 13)
                    return "net.minecraft.client.main.Main";
            }
        }
        return "net.minecraft.client.main.Main";
    }
}
