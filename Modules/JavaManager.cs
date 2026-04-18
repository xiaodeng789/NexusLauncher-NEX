using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NexusLauncher.Core;

namespace NexusLauncher.Modules;

public class JavaManager
{
    public class JavaInfo
    {
        public string Path { get; set; } = "";
        public string Version { get; set; } = "";
        public int MajorVersion { get; set; }
        public bool Is64Bit { get; set; }
        public bool IsValid { get; set; }

        public override string ToString() =>
            $"Java {MajorVersion} ({(Is64Bit ? "64-bit" : "32-bit")}) - {Path}";
    }

    private static List<JavaInfo>? _cachedList;
    private static DateTime _lastScan = DateTime.MinValue;

    public static List<JavaInfo> SearchAll()
    {
        return SearchAllAsync().GetAwaiter().GetResult();
    }

    public static async Task<List<JavaInfo>> SearchAllAsync()
    {
        if (_cachedList != null && (DateTime.Now - _lastScan).TotalMinutes < 5)
            return _cachedList;

        var results = new List<JavaInfo>();

        var searchPaths = await Task.Run(() => GetSearchPaths());
        var allCandidates = new List<string>();
        foreach (var path in searchPaths)
        {
            var exe = await Task.Run(() => FindJavaExecutable(path));
            if (exe != null)
                allCandidates.Add(exe);
        }

        allCandidates = allCandidates.Distinct().ToList();
        var probeResults = await Task.WhenAll(allCandidates.Select(ProbeJavaAsync));

        foreach (var info in probeResults)
        {
            if (info != null && info.IsValid)
                results.Add(info);
        }

        _cachedList = results.OrderByDescending(j => j.MajorVersion).ThenByDescending(j => j.Is64Bit).ToList();
        _lastScan = DateTime.Now;
        return _cachedList;
    }

    private static List<string> GetSearchPaths()
    {
        var paths = new List<string>();

        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        paths.Add(Path.Combine(programFiles, "Java"));
        paths.Add(Path.Combine(programFilesX86, "Java"));
        paths.Add(Path.Combine(programFiles, "Eclipse Adoptium"));
        paths.Add(Path.Combine(programFiles, "AdoptOpenJDK"));
        paths.Add(Path.Combine(programFiles, "Microsoft"));
        paths.Add(Path.Combine(programFiles, "Zulu"));
        paths.Add(Path.Combine(localAppData, "Programs", "Eclipse Adoptium"));
        paths.Add(Path.Combine(localAppData, "Programs", "AdoptOpenJDK"));
        paths.Add(Path.Combine(localAppData, "Programs", "Microsoft"));
        paths.Add(Path.Combine(localAppData, "Programs", "Zulu"));
        paths.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Java"));

        var envJavaHome = Environment.GetEnvironmentVariable("JAVA_HOME");
        if (!string.IsNullOrEmpty(envJavaHome))
            paths.Insert(0, envJavaHome);

        var configJava = NexConfig.Instance.JavaPath;
        if (!string.IsNullOrEmpty(configJava))
        {
            if (File.Exists(configJava))
                paths.Insert(0, Path.GetDirectoryName(configJava)!);
            else if (Directory.Exists(configJava))
                paths.Insert(0, configJava);
        }

        paths.AddRange(GetRegistryJavaPaths());

        return paths.Where(Directory.Exists).Distinct().ToList();
    }

    private static List<string> GetRegistryJavaPaths()
    {
        var result = new List<string>();

        var hive64 = RegistryView.Registry64;

        var registryKeys = new (RegistryHive Hive, RegistryView View, string Path)[]
        {
            (RegistryHive.LocalMachine, hive64, @"SOFTWARE\JavaSoft\Java Development Kit"),
            (RegistryHive.LocalMachine, hive64, @"SOFTWARE\JavaSoft\Java Runtime Environment"),
            (RegistryHive.LocalMachine, hive64, @"SOFTWARE\JavaSoft\JDK"),
            (RegistryHive.LocalMachine, hive64, @"SOFTWARE\Eclipse Adoptium\JDK"),
            (RegistryHive.LocalMachine, hive64, @"SOFTWARE\Microsoft\JDK"),
            (RegistryHive.LocalMachine, hive64, @"SOFTWARE\AdoptOpenJDK\JDK"),
            (RegistryHive.CurrentUser, hive64, @"SOFTWARE\JavaSoft\Java Development Kit"),
            (RegistryHive.CurrentUser, hive64, @"SOFTWARE\JavaSoft\Java Runtime Environment"),
        };

        foreach (var (hive, view, path) in registryKeys)
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                using var root = baseKey.OpenSubKey(path);
                if (root == null) continue;

                foreach (var versionName in root.GetSubKeyNames())
                {
                    try
                    {
                        using var versionKey = root.OpenSubKey(versionName);
                        var javaHome = versionKey?.GetValue("JavaHome") as string;
                        if (!string.IsNullOrEmpty(javaHome) && Directory.Exists(javaHome))
                            result.Add(javaHome);
                    }
                    catch { }
                }
            }
            catch { }
        }

        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, hive64);
            using var jreRoot = baseKey.OpenSubKey(@"SOFTWARE\JavaSoft\Java Runtime Environment");
            if (jreRoot != null)
            {
                var currentVersion = jreRoot.GetValue("CurrentVersion") as string;
                if (!string.IsNullOrEmpty(currentVersion))
                {
                    try
                    {
                        using var versionKey = jreRoot.OpenSubKey(currentVersion);
                        var javaHome = versionKey?.GetValue("JavaHome") as string;
                        if (!string.IsNullOrEmpty(javaHome) && Directory.Exists(javaHome))
                            result.Insert(0, javaHome);
                    }
                    catch { }
                }
            }
        }
        catch { }

        return result;
    }

    private static string? FindJavaExecutable(string directory)
    {
        var javaExe = Path.Combine(directory, "bin", "java.exe");
        if (File.Exists(javaExe)) return javaExe;

        javaExe = Path.Combine(directory, "java.exe");
        if (File.Exists(javaExe)) return javaExe;

        var javawExe = Path.Combine(directory, "bin", "javaw.exe");
        if (File.Exists(javawExe)) return javawExe;

        javawExe = Path.Combine(directory, "javaw.exe");
        if (File.Exists(javawExe)) return javawExe;

        if (Directory.Exists(directory))
        {
            try
            {
                foreach (var sub in Directory.GetDirectories(directory))
                {
                    javaExe = Path.Combine(sub, "bin", "java.exe");
                    if (File.Exists(javaExe)) return javaExe;

                    javaExe = Path.Combine(sub, "java.exe");
                    if (File.Exists(javaExe)) return javaExe;

                    javawExe = Path.Combine(sub, "bin", "javaw.exe");
                    if (File.Exists(javawExe)) return javawExe;

                    javawExe = Path.Combine(sub, "javaw.exe");
                    if (File.Exists(javawExe)) return javawExe;
                }
            }
            catch { }
        }

        return null;
    }

    private static string GetProbeJavaExe(string anyJavaExePath)
    {
        if (string.IsNullOrEmpty(anyJavaExePath)) return anyJavaExePath;

        if (anyJavaExePath.EndsWith("javaw.exe", StringComparison.OrdinalIgnoreCase))
        {
            var java = anyJavaExePath[..^9] + "java.exe";
            return File.Exists(java) ? java : anyJavaExePath;
        }

        return anyJavaExePath;
    }

    private static JavaInfo? ProbeJava(string javawPath)
    {
        return ProbeJavaAsync(javawPath).GetAwaiter().GetResult();
    }

    private static async Task<JavaInfo?> ProbeJavaAsync(string javawPath)
    {
        try
        {
            var probeExe = GetProbeJavaExe(javawPath);

            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = probeExe,
                Arguments = "-version",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = System.Diagnostics.Process.Start(startInfo);
            if (process == null) return null;

            var stderrTask = process.StandardError.ReadToEndAsync();
            var stdoutTask = process.StandardOutput.ReadToEndAsync();

            var exited = process.WaitForExit(10000);

            if (!exited)
            {
                try { process.Kill(); } catch { }
                return null;
            }

            var stderr = await stderrTask;
            var stdout = await stdoutTask;

            var output = !string.IsNullOrWhiteSpace(stderr) ? stderr : stdout;
            if (string.IsNullOrWhiteSpace(output)) return null;

            var versionMatch = Regex.Match(output, @"version ""(\d+)\.(\d+)");
            if (!versionMatch.Success) return null;

            var major1 = int.Parse(versionMatch.Groups[1].Value);
            var major2 = int.Parse(versionMatch.Groups[2].Value);
            var majorVersion = major1 == 1 ? major2 : major1;
            var is64Bit = output.Contains("64-Bit");

            return new JavaInfo
            {
                Path = javawPath,
                Version = output.Split('\n')[0].Trim(),
                MajorVersion = majorVersion,
                Is64Bit = is64Bit,
                IsValid = majorVersion >= 8 && majorVersion <= 24
            };
        }
        catch
        {
            return null;
        }
    }

    public static JavaInfo? GetBestJava(int minVersion = 17, int maxVersion = 24)
    {
        return GetBestJavaAsync(minVersion, maxVersion).GetAwaiter().GetResult();
    }

    public static async Task<JavaInfo?> GetBestJavaAsync(int minVersion = 17, int maxVersion = 24)
    {
        var all = await SearchAllAsync();
        return all.FirstOrDefault(j => j.Is64Bit && j.MajorVersion >= minVersion && j.MajorVersion <= maxVersion)
               ?? all.FirstOrDefault(j => j.MajorVersion >= minVersion && j.MajorVersion <= maxVersion)
               ?? all.FirstOrDefault();
    }

    public static bool ValidateJava(string? path)
    {
        return ValidateJavaAsync(path).GetAwaiter().GetResult();
    }

    public static async Task<bool> ValidateJavaAsync(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
        var info = await ProbeJavaAsync(path);
        return info != null && info.IsValid;
    }

    public static void ClearCache()
    {
        _cachedList = null;
        _lastScan = DateTime.MinValue;
    }

    public static async Task<JavaInfo?> AutoDownloadJavaAsync(int majorVersion = 21)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            var javaDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "runtime", $"jdk-{majorVersion}");

            if (Directory.Exists(Path.Combine(javaDir, "bin", "javaw.exe")))
            {
                var existing = ProbeJava(Path.Combine(javaDir, "bin", "javaw.exe"));
                if (existing != null) return existing;
            }

            var apiUrl = $"https://api.adoptium.net/v3/assets/latest/{majorVersion}/hotspot?os=windows&arch=x64&image_type=jdk&jvm_impl=hotspot&vendor=eclipse";
            var response = await http.GetStringAsync(apiUrl);
            var assets = JArray.Parse(response);

            if (assets == null || assets.Count == 0)
            {
                apiUrl = $"https://api.adoptium.net/v3/assets/latest/{majorVersion}/hotspot?os=windows&arch=x64&image_type=jdk";
                response = await http.GetStringAsync(apiUrl);
                assets = JArray.Parse(response);
            }

            if (assets == null || assets.Count == 0) return null;

            var package = assets[0]?["binary"]?["package"]?["link"]?.ToString();
            if (string.IsNullOrEmpty(package)) return null;

            var tempZip = Path.Combine(Path.GetTempPath(), $"jdk{majorVersion}.zip");
            if (!File.Exists(tempZip))
            {
                System.Diagnostics.Debug.WriteLine($"[JavaManager] 📥 开始下载 JDK {majorVersion}...");
                
                // Java 包通常没有 SHA1，不设置完整性检查
                var task = NexusLauncher.Modules.Download.DownloadModule.DownloadFile(package, tempZip, null);
                
                while (task.Status == NexusLauncher.Modules.Download.DownloadTaskStatus.Running || 
                       task.Status == NexusLauncher.Modules.Download.DownloadTaskStatus.Pending)
                {
                    await Task.Delay(500);
                }
                
                if (task.Status != NexusLauncher.Modules.Download.DownloadTaskStatus.Completed)
                {
                    System.Diagnostics.Debug.WriteLine($"[JavaManager] ❌ JDK 下载失败: {task.Error}");
                    return null;
                }
                
                System.Diagnostics.Debug.WriteLine($"[JavaManager] ✅ JDK 下载完成: {tempZip}");
            }

            if (!File.Exists(tempZip)) return null;

            if (Directory.Exists(javaDir))
                Directory.Delete(javaDir, true);
            Directory.CreateDirectory(javaDir);

            ZipFile.ExtractToDirectory(tempZip, javaDir);

            var extractedDirs = Directory.GetDirectories(javaDir);
            if (extractedDirs.Length > 0)
            {
                var innerDir = extractedDirs[0];
                foreach (var file in Directory.GetFiles(innerDir, "*", SearchOption.AllDirectories))
                {
                    var relativePath = file.Substring(innerDir.Length + 1);
                    var destPath = Path.Combine(javaDir, relativePath);
                    var destDir = Path.GetDirectoryName(destPath);
                    if (!string.IsNullOrEmpty(destDir) && !Directory.Exists(destDir))
                        Directory.CreateDirectory(destDir);
                    File.Move(file, destPath, true);
                }

                if (Directory.Exists(innerDir))
                {
                    try { Directory.Delete(innerDir, true); } catch { }
                }
            }

            var javawExe = FindJavaExecutable(javaDir);
            if (javawExe != null)
            {
                var info = ProbeJava(javawExe);
                if (info != null)
                {
                    NexConfig.Instance.JavaPath = javawExe;
                    NexConfig.Instance.Save();
                    ClearCache();
                    return info;
                }
            }

            return null;
        }
        catch (Exception ex)
        {
            NotificationService.Show($"自动下载 Java 失败: {ex.Message}", HintType.Error);
            return null;
        }
    }
}

