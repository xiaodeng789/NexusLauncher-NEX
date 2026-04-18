using System.IO;
using System.Text.Json;
using Newtonsoft.Json;
using NexusLauncher.Core;

namespace NexusLauncher.Modules;

public class MinecraftInstance
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "";
    public string VersionId { get; set; } = "";
    public string? LoaderType { get; set; }
    public string? LoaderVersion { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime LastPlayed { get; set; }
    public int PlayTime { get; set; }
    public bool IsFavorite { get; set; }
    public string? IconPath { get; set; }
    public string? ServerIp { get; set; }
    public int? CustomMemoryMB { get; set; }
    public string? CustomJavaPath { get; set; }
    public string? CustomJvmArgs { get; set; }
    public string? CustomGameArgs { get; set; }
    public string? Notes { get; set; }

    [JsonIgnore]
    public string InstanceFolder => Path.Combine(InstanceManager.InstancesDir, Id);

    [JsonIgnore]
    public string VersionFolder => Path.Combine(InstanceFolder, "versions", VersionId);

    [JsonIgnore]
    public string ModsFolder => Path.Combine(InstanceFolder, "mods");

    [JsonIgnore]
    public string ConfigFolder => Path.Combine(InstanceFolder, "config");

    [JsonIgnore]
    public string SavesFolder => Path.Combine(InstanceFolder, "saves");

    [JsonIgnore]
    public string ResourcePacksFolder => Path.Combine(InstanceFolder, "resourcepacks");

    [JsonIgnore]
    public string ScreenshotsFolder => Path.Combine(InstanceFolder, "screenshots");

    public void Save()
    {
        var json = JsonConvert.SerializeObject(this, Formatting.Indented);
        File.WriteAllText(Path.Combine(InstanceFolder, "instance.json"), json);
    }
}

public class InstanceManager
{
    public static string InstancesDir
    {
        get
        {
            if (!string.IsNullOrEmpty(NexConfig.Instance.McFolderPath))
            {
                return Path.Combine(NexConfig.Instance.McFolderPath, "instances");
            }
            
            // 尝试从常见的 Minecraft 目录位置查找
            string[] commonPaths = {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), ".minecraft"), // 优先检查桌面
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".minecraft"),
                AppDomain.CurrentDomain.BaseDirectory
            };
            
            // 先检查是否有实例目录存在
            foreach (var path in commonPaths)
            {
                string instancesPath = Path.Combine(path, "instances");
                if (Directory.Exists(instancesPath))
                {
                    return instancesPath;
                }
            }
            
            // 如果没有实例目录存在，检查是否有 .minecraft 目录
            foreach (var path in commonPaths)
            {
                if (Directory.Exists(path) && Path.GetFileName(path).Equals(".minecraft", StringComparison.OrdinalIgnoreCase))
                {
                    return Path.Combine(path, "instances");
                }
            }
            
            // 默认使用当前目录下的 .minecraft/instances
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".minecraft", "instances");
        }
    }

    private static List<MinecraftInstance>? _instances;

    public static List<MinecraftInstance> GetAll()
    {
        if (_instances != null) return _instances;

        _instances = new List<MinecraftInstance>();

        if (!Directory.Exists(InstancesDir))
            Directory.CreateDirectory(InstancesDir);

        foreach (var dir in Directory.GetDirectories(InstancesDir))
        {
            var jsonFile = Path.Combine(dir, "instance.json");
            if (File.Exists(jsonFile))
            {
                try
                {
                    var json = File.ReadAllText(jsonFile);
                    var instance = JsonConvert.DeserializeObject<MinecraftInstance>(json);
                    if (instance != null)
                        _instances.Add(instance);
                }
                catch { }
            }
        }

        return _instances;
    }

    public static MinecraftInstance Create(string name, string versionId, string? loaderType = null, string? loaderVersion = null)
    {
        var instance = new MinecraftInstance
        {
            Name = name,
            VersionId = versionId,
            LoaderType = loaderType,
            LoaderVersion = loaderVersion
        };

        Directory.CreateDirectory(instance.InstanceFolder);
        Directory.CreateDirectory(instance.ModsFolder);
        Directory.CreateDirectory(instance.ConfigFolder);
        Directory.CreateDirectory(instance.SavesFolder);
        Directory.CreateDirectory(instance.ResourcePacksFolder);
        Directory.CreateDirectory(instance.ScreenshotsFolder);

        instance.Save();
        _instances?.Add(instance);

        return instance;
    }

    public static async Task DeleteAsync(string instanceId)
    {
        var instance = GetAll().FirstOrDefault(i => i.Id == instanceId);
        if (instance == null) return;

        if (Directory.Exists(instance.InstanceFolder))
        {
            // 异步删除大文件夹，避免阻塞 UI 线程
            await Task.Run(() =>
            {
                try
                {
                    DeleteDirectory(instance.InstanceFolder);
                }
                catch (Exception ex)
                {
                    // 记录错误但不抛出，避免崩溃
                    System.Diagnostics.Debug.WriteLine($"删除实例文件夹失败: {ex.Message}");
                    throw;
                }
            });
        }

        _instances?.Remove(instance);
    }

    /// <summary>
    /// 递归删除目录，处理文件被占用的情况
    /// </summary>
    private static void DeleteDirectory(string path)
    {
        if (!Directory.Exists(path)) return;

        // 先删除所有文件
        foreach (var file in Directory.GetFiles(path))
        {
            try
            {
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"删除文件失败 {file}: {ex.Message}");
            }
        }

        // 递归删除子目录
        foreach (var dir in Directory.GetDirectories(path))
        {
            DeleteDirectory(dir);
        }

        // 删除空目录
        try
        {
            Directory.Delete(path, false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"删除目录失败 {path}: {ex.Message}");
        }
    }

    [Obsolete("请使用 DeleteAsync 方法")]
    public static void Delete(string instanceId)
    {
        _ = DeleteAsync(instanceId);
    }

    public static MinecraftInstance? GetById(string id) => GetAll().FirstOrDefault(i => i.Id == id);

    public static void Refresh() 
    {
        _instances = null;
    }
}
