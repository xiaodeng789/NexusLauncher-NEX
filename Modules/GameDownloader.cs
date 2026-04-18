using System.IO;
using System.Net.Http;
using System.Text;
using System.Windows;
using Newtonsoft.Json;
using NexusLauncher.Core;

namespace NexusLauncher.Modules;

public class McVersionJson
{
    [JsonProperty("id")] public string? Id { get; set; }
    [JsonProperty("type")] public string? Type { get; set; }
    [JsonProperty("mainClass")] public string? MainClass { get; set; }
    [JsonProperty("minecraftArguments")] public string? MinecraftArguments { get; set; }
    [JsonProperty("arguments")] public McArguments? Arguments { get; set; }
    [JsonProperty("libraries")] public List<McLibrary>? Libraries { get; set; }
    [JsonProperty("assetIndex")] public McAssetIndex? AssetIndex { get; set; }
    [JsonProperty("downloads")] public McDownloads? Downloads { get; set; }
    [JsonProperty("javaVersion")] public McJavaVersion? JavaVersion { get; set; }
    [JsonProperty("releaseTime")] public DateTime ReleaseTime { get; set; }
}

public class McArguments
{
    [JsonProperty("game")] public List<object>? Game { get; set; }
    [JsonProperty("jvm")] public List<object>? Jvm { get; set; }
}

public class McLibrary
{
    [JsonProperty("name")] public string? Name { get; set; }
    [JsonProperty("downloads")] public McLibraryDownloads? Downloads { get; set; }
    [JsonProperty("natives")] public Dictionary<string, string>? Natives { get; set; }
    [JsonProperty("rules")] public List<McRule>? Rules { get; set; }

    public bool IsAllowed()
    {
        if (Rules == null || Rules.Count == 0)
            return true;

        foreach (var rule in Rules)
        {
            if (rule.Action == "allow")
            {
                if (rule.Os == null)
                    return true;
                if (rule.Os.Name == "windows" && Environment.OSVersion.Platform == PlatformID.Win32NT)
                    return true;
                if (rule.Os.Name == "osx" && Environment.OSVersion.Platform == PlatformID.MacOSX)
                    return true;
                if (rule.Os.Name == "linux" && Environment.OSVersion.Platform == PlatformID.Unix)
                    return true;
            }
            else if (rule.Action == "disallow")
            {
                if (rule.Os == null)
                    return false;
                if (rule.Os.Name == "windows" && Environment.OSVersion.Platform == PlatformID.Win32NT)
                    return false;
                if (rule.Os.Name == "osx" && Environment.OSVersion.Platform == PlatformID.MacOSX)
                    return false;
                if (rule.Os.Name == "linux" && Environment.OSVersion.Platform == PlatformID.Unix)
                    return false;
            }
        }

        return true;
    }
}

public class McLibraryDownloads
{
    [JsonProperty("artifact")] public McArtifact? Artifact { get; set; }
    [JsonProperty("classifiers")] public Dictionary<string, McArtifact>? Classifiers { get; set; }
}

public class McArtifact
{
    [JsonProperty("path")] public string? Path { get; set; }
    [JsonProperty("url")] public string? Url { get; set; }
    [JsonProperty("sha1")] public string? Sha1 { get; set; }
    [JsonProperty("size")] public long Size { get; set; }
}

public class McRule
{
    [JsonProperty("action")] public string? Action { get; set; }
    [JsonProperty("os")] public McOs? Os { get; set; }
}

public class McOs
{
    [JsonProperty("name")] public string? Name { get; set; }
}

public class McAssetIndex
{
    [JsonProperty("id")] public string? Id { get; set; }
    [JsonProperty("url")] public string? Url { get; set; }
    [JsonProperty("sha1")] public string? Sha1 { get; set; }
    [JsonProperty("size")] public long Size { get; set; }
}

public class McDownloads
{
    [JsonProperty("client")] public McArtifact? Client { get; set; }
    [JsonProperty("server")] public McArtifact? Server { get; set; }
}

public class McJavaVersion
{
    [JsonProperty("component")] public string? Component { get; set; }
    [JsonProperty("majorVersion")] public int MajorVersion { get; set; }
}

public class GameDownloader
{
    private static readonly HttpClient _http = new()
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    public static async Task DownloadGameAsync(MinecraftInstance instance, Action<string, int, bool> reportProgress)
    {
        try
        {
            reportProgress("正在初始化下载...", 0, true);

            // 初始化下载模块
            await NexusLauncher.Modules.Download.DownloadModule.InitializeAsync();

            // 测试镜像速度
            reportProgress("正在测试镜像速度...", 2, true);
            try
            {
                await NexusLauncher.Modules.Download.DownloadModule.TestMirrorsAsync((id, speed, latency) => { });
            }
            catch { }

            var versionJson = await VersionManager.GetVersionDetailJsonAsync(instance.VersionId);
            if (string.IsNullOrEmpty(versionJson))
            {
                reportProgress("无法获取版本详细信息，请检查网络连接", 100, false);
                return;
            }

            var version = JsonConvert.DeserializeObject<McVersionJson>(versionJson);
            if (version == null)
            {
                reportProgress("版本信息解析失败", 100, false);
                return;
            }

            Directory.CreateDirectory(instance.VersionFolder);
            File.WriteAllText(Path.Combine(instance.VersionFolder, $"{instance.VersionId}.json"), versionJson);

            reportProgress("正在解析下载文件列表...", 5, true);

            var downloadList = new List<(string Url, string Path, string Name, string? Sha1, long Size)>();

            var clientJar = version.Downloads?.Client;
            if (clientJar != null && !string.IsNullOrEmpty(clientJar.Url))
            {
                var url = NexusLauncher.Modules.Download.DownloadModule.GetCurrentProvider().InjectUrl(clientJar.Url);
                var path = Path.Combine(instance.VersionFolder, $"{instance.VersionId}.jar");
                downloadList.Add((url, path, $"{instance.VersionId}.jar", clientJar.Sha1, clientJar.Size));
            }

            if (version.Libraries != null)
            {
                foreach (var lib in version.Libraries)
                {
                    try
                    {
                        if (!lib.IsAllowed()) continue;

                        var artifact = lib.Downloads?.Artifact;
                        if (artifact != null && !string.IsNullOrEmpty(artifact.Url) && !string.IsNullOrEmpty(artifact.Path))
                        {
                            var url = NexusLauncher.Modules.Download.DownloadModule.GetCurrentProvider().InjectUrl(artifact.Url);
                            var path = Path.Combine(instance.InstanceFolder, "libraries", artifact.Path);
                            downloadList.Add((url, path, artifact.Path, artifact.Sha1, artifact.Size));
                        }

                        if (lib.Natives != null && lib.Downloads?.Classifiers != null)
                        {
                            string? nativeKey = null;
                            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
                                nativeKey = "windows";
                            else if (Environment.OSVersion.Platform == PlatformID.MacOSX)
                                nativeKey = "osx";
                            else if (Environment.OSVersion.Platform == PlatformID.Unix)
                                nativeKey = "linux";

                            if (!string.IsNullOrEmpty(nativeKey) && lib.Natives.TryGetValue(nativeKey, out var nativeName))
                            {
                                string classifierKey = "natives-" + nativeKey;
                                if (lib.Downloads.Classifiers.TryGetValue(classifierKey, out var nativeArtifact))
                                {
                                    if (!string.IsNullOrEmpty(nativeArtifact.Url) && !string.IsNullOrEmpty(nativeArtifact.Path))
                                    {
                                        var url = NexusLauncher.Modules.Download.DownloadModule.GetCurrentProvider().InjectUrl(nativeArtifact.Url);
                                        var path = Path.Combine(instance.InstanceFolder, "libraries", nativeArtifact.Path);
                                        downloadList.Add((url, path, nativeArtifact.Path, nativeArtifact.Sha1, nativeArtifact.Size));
                                    }
                                }
                            }
                        }
                    }
                    catch { }
                }
            }

            var assetIndex = version.AssetIndex;
            if (assetIndex != null && !string.IsNullOrEmpty(assetIndex.Url))
            {
                try
                {
                    var assetIndexUrl = NexusLauncher.Modules.Download.DownloadModule.GetCurrentProvider().InjectUrl(assetIndex.Url);
                    var assetsDir = Path.Combine(instance.InstanceFolder, "assets");
                    var indexPath = Path.Combine(assetsDir, "indexes", $"{assetIndex.Id}.json");

                    if (!File.Exists(indexPath))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(indexPath)!);
                        
                        // 构建资源索引的完整性检查
                        NexusLauncher.Modules.Download.FileIntegrityCheck? integrityCheck = null;
                        if (!string.IsNullOrEmpty(assetIndex.Sha1) && assetIndex.Size > 0)
                        {
                            integrityCheck = new NexusLauncher.Modules.Download.FileIntegrityCheck("SHA1", assetIndex.Sha1, assetIndex.Size);
                        }
                        else if (!string.IsNullOrEmpty(assetIndex.Sha1))
                        {
                            integrityCheck = new NexusLauncher.Modules.Download.FileIntegrityCheck("SHA1", assetIndex.Sha1, null);
                        }
                        
                        System.Diagnostics.Debug.WriteLine($"[GameDownloader] 📥 下载资源索引: {assetIndex.Id}");
                        var task = NexusLauncher.Modules.Download.DownloadModule.DownloadFile(assetIndexUrl, indexPath, integrityCheck);
                        while (task.Status == NexusLauncher.Modules.Download.DownloadTaskStatus.Running || task.Status == NexusLauncher.Modules.Download.DownloadTaskStatus.Pending)
                        {
                            await Task.Delay(500);
                        }
                        
                        if (task.Status == NexusLauncher.Modules.Download.DownloadTaskStatus.Completed)
                        {
                            System.Diagnostics.Debug.WriteLine($"[GameDownloader] ✅ 资源索引下载完成: {assetIndex.Id}");
                        }
                        else
                        {
                            System.Diagnostics.Debug.WriteLine($"[GameDownloader] ⚠️ 资源索引下载失败: {task.Error}");
                        }
                    }

                    if (File.Exists(indexPath))
                    {
                        var indexContent = File.ReadAllText(indexPath);
                        var indexJson = JsonConvert.DeserializeObject<Dictionary<string, object>>(indexContent);
                        if (indexJson != null && indexJson.TryGetValue("objects", out var objectsObj))
                        {
                            var objects = objectsObj as Newtonsoft.Json.Linq.JObject;
                            if (objects != null)
                            {
                                foreach (var obj in objects)
                                {
                                    var hash = obj.Value["hash"]?.ToString() ?? "";
                                    if (hash.Length < 2) continue;
                                    var prefix = hash.Substring(0, 2);
                                    var objPath = Path.Combine(assetsDir, "objects", prefix, hash);
                                    var objUrl = NexusLauncher.Modules.Download.DownloadModule.GetCurrentProvider().InjectUrl(
                                        $"https://resources.download.minecraft.net/{prefix}/{hash}");
                                    downloadList.Add((objUrl, objPath, $"assets/{prefix}/{hash.Substring(0, 8)}...", hash, Convert.ToInt64(obj.Value["size"] ?? 0)));
                                }
                            }
                        }
                    }
                }
                catch { }
            }

            if (downloadList.Count == 0)
            {
                reportProgress("没有文件需要下载", 100, false);
                return;
            }

            reportProgress($"准备下载 {downloadList.Count} 个文件", 10, true);

            int completed = 0;
            foreach (var file in downloadList)
            {
                try
                {
                    reportProgress($"正在下载: {file.Name}", (int)((completed / (double)downloadList.Count) * 80) + 10, true);

                    Directory.CreateDirectory(Path.GetDirectoryName(file.Path)!);

                    // 构建完整性检查信息（参考 PCL 和 HMCL）
                    // 只有当 SHA1 和 Size 都有值时才进行严格验证
                    NexusLauncher.Modules.Download.FileIntegrityCheck? integrityCheck = null;
                    if (!string.IsNullOrEmpty(file.Sha1) && file.Size > 0)
                    {
                        integrityCheck = new NexusLauncher.Modules.Download.FileIntegrityCheck("SHA1", file.Sha1, file.Size);
                    }
                    else if (!string.IsNullOrEmpty(file.Sha1))
                    {
                        // 只有 SHA1，没有 Size
                        integrityCheck = new NexusLauncher.Modules.Download.FileIntegrityCheck("SHA1", file.Sha1, null);
                    }
                    else if (file.Size > 0)
                    {
                        // 只有 Size，没有 SHA1
                        integrityCheck = new NexusLauncher.Modules.Download.FileIntegrityCheck("SHA1", "", file.Size);
                    }

                    System.Diagnostics.Debug.WriteLine($"[GameDownloader] 📥 开始下载 [{completed + 1}/{downloadList.Count}]: {file.Name}");
                    System.Diagnostics.Debug.WriteLine($"  - URL: {file.Url}");
                    System.Diagnostics.Debug.WriteLine($"  - Path: {file.Path}");
                    System.Diagnostics.Debug.WriteLine($"  - Size: {file.Size} bytes");
                    System.Diagnostics.Debug.WriteLine($"  - SHA1: {file.Sha1 ?? "N/A"}");

                    var task = NexusLauncher.Modules.Download.DownloadModule.DownloadFile(
                        file.Url, 
                        file.Path, 
                        integrityCheck);
                    
                    while (task.Status == NexusLauncher.Modules.Download.DownloadTaskStatus.Running || 
                           task.Status == NexusLauncher.Modules.Download.DownloadTaskStatus.Pending)
                    {
                        await Task.Delay(500);
                    }

                    if (task.Status == NexusLauncher.Modules.Download.DownloadTaskStatus.Completed)
                    {
                        completed++;
                        System.Diagnostics.Debug.WriteLine($"[GameDownloader] ✅ 下载完成 [{completed}/{downloadList.Count}]: {file.Name}");
                    }
                    else
                    {
                        var errorMsg = task.Error ?? "未知错误";
                        reportProgress($"下载失败: {file.Name} - {errorMsg}", 100, false);
                        System.Diagnostics.Debug.WriteLine($"[GameDownloader] ❌ 下载失败 [{file.Name}]");
                        System.Diagnostics.Debug.WriteLine($"  - 状态: {task.Status}");
                        System.Diagnostics.Debug.WriteLine($"  - 错误: {errorMsg}");
                        System.Diagnostics.Debug.WriteLine($"  - URL: {file.Url}");
                        System.Diagnostics.Debug.WriteLine($"  - 已下载: {task.DownloadedBytes} / {task.TotalBytes} bytes");
                        return;
                    }
                }
                catch (Exception ex)
                {
                    reportProgress($"下载错误: {ex.Message}", 100, false);
                    System.Diagnostics.Debug.WriteLine($"[GameDownloader] ❌ 下载异常 [{file.Name}]: {ex}");
                    return;
                }
            }

            reportProgress("下载完成", 100, false);
        }
        catch (Exception ex)
        {
            reportProgress($"下载过程中发生错误: {ex.Message}", 100, false);
        }
    }
}
