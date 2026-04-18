using System.Collections.ObjectModel;
using System.IO;
using NexusLauncher.Core;
using NexusLauncher.Modules;

namespace NexusLauncher.ViewModels;

public class SetupViewModel : ViewModelBase
{
    private int _maxMemoryMB;
    private int _minMemoryMB;
    private string _javaPath = "";
    private string _javaPathDisplay = "";
    private string _jvmArgs = "";
    private string _gameArgs = "";
    private string _mcFolderPath = "";
    private DownloadSource _downloadSource;
    private int _downloadThreads;
    private NexusLauncher.Core.ThemeMode _themeMode;
    private InstanceIsolationMode _isolationMode;
    private bool _autoSelectJava;
    private bool _showGameLog;
    private ObservableCollection<JavaManager.JavaInfo> _javaList = new();

    public int MaxMemoryMB
    {
        get => _maxMemoryMB;
        set { SetProperty(ref _maxMemoryMB, value); NexConfig.Instance.MaxMemoryMB = value; NexConfig.Instance.Save(); }
    }

    public int MinMemoryMB
    {
        get => _minMemoryMB;
        set { SetProperty(ref _minMemoryMB, value); NexConfig.Instance.MinMemoryMB = value; NexConfig.Instance.Save(); }
    }

    public string JavaPathDisplay
    {
        get => _javaPathDisplay;
        set => SetProperty(ref _javaPathDisplay, value);
    }

    public string JavaPath
    {
        get => _javaPath;
        set
        {
            SetProperty(ref _javaPath, value);
            _javaPathDisplay = value;
            var resolvedPath = ResolveJavaPath(value);
            NexConfig.Instance.JavaPath = resolvedPath;
            NexConfig.Instance.Save();
            JavaManager.ClearCache();
        }
    }

    private static string? ResolveJavaPath(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;

        input = input.Trim();

        if (File.Exists(input))
            return input;

        if (input.EndsWith("javaw.exe", StringComparison.OrdinalIgnoreCase))
            return input;

        if (Directory.Exists(input))
        {
            var exe = Path.Combine(input, "bin", "javaw.exe");
            if (File.Exists(exe)) return exe;

            exe = Path.Combine(input, "javaw.exe");
            if (File.Exists(exe)) return exe;
        }

        if (!input.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            var exe = input + ".exe";
            if (File.Exists(exe)) return exe;
        }

        return input;
    }

    public string JvmArgs
    {
        get => _jvmArgs;
        set { SetProperty(ref _jvmArgs, value); NexConfig.Instance.JvmArgs = value; NexConfig.Instance.Save(); }
    }

    public string GameArgs
    {
        get => _gameArgs;
        set { SetProperty(ref _gameArgs, value); NexConfig.Instance.GameArgs = value; NexConfig.Instance.Save(); }
    }

    public string McFolderPath
    {
        get => _mcFolderPath;
        set { SetProperty(ref _mcFolderPath, value); NexConfig.Instance.McFolderPath = value; NexConfig.Instance.Save(); }
    }

    public DownloadSource DownloadSource
    {
        get => _downloadSource;
        set { SetProperty(ref _downloadSource, value); NexConfig.Instance.DownloadSource = value; NexConfig.Instance.Save(); }
    }

    public int DownloadThreads
    {
        get => _downloadThreads;
        set 
        {
            Console.WriteLine($"DownloadThreads 从 {_downloadThreads} 更改为 {value}");
            if (SetProperty(ref _downloadThreads, value))
            {
                NexConfig.Instance.DownloadThreads = value;
                NexConfig.Instance.Save();
                Console.WriteLine("DownloadThreads 已保存到配置文件");
            }
        }
    }

    public NexusLauncher.Core.ThemeMode ThemeMode
    {
        get => _themeMode;
        set { SetProperty(ref _themeMode, value); NexConfig.Instance.ThemeMode = value; NexConfig.Instance.Save(); ThemeManager.ApplyTheme(value); }
    }

    public InstanceIsolationMode IsolationMode
    {
        get => _isolationMode;
        set { SetProperty(ref _isolationMode, value); NexConfig.Instance.IsolationMode = value; NexConfig.Instance.Save(); }
    }

    public bool AutoSelectJava
    {
        get => _autoSelectJava;
        set { SetProperty(ref _autoSelectJava, value); NexConfig.Instance.AutoSelectJava = value; NexConfig.Instance.Save(); }
    }

    public bool ShowGameLog
    {
        get => _showGameLog;
        set { SetProperty(ref _showGameLog, value); NexConfig.Instance.ShowGameLog = value; NexConfig.Instance.Save(); }
    }

    private bool _isScanning;
    public bool IsScanning
    {
        get => _isScanning;
        set => SetProperty(ref _isScanning, value);
    }

    private string _scanStatusText = "";
    public string ScanStatusText
    {
        get => _scanStatusText;
        set => SetProperty(ref _scanStatusText, value);
    }

    public ObservableCollection<JavaManager.JavaInfo> JavaList
    {
        get => _javaList;
        set => SetProperty(ref _javaList, value);
    }

    public SetupViewModel()
    {
        var config = NexConfig.Instance;
        _maxMemoryMB = config.MaxMemoryMB;
        _minMemoryMB = config.MinMemoryMB;
        _javaPath = config.JavaPath ?? "";
        _javaPathDisplay = _javaPath;
        _jvmArgs = config.JvmArgs ?? "";
        _gameArgs = config.GameArgs ?? "";
        _mcFolderPath = config.McFolderPath ?? "";
        _downloadSource = config.DownloadSource;
        _downloadThreads = config.DownloadThreads;
        _themeMode = config.ThemeMode;
        _isolationMode = config.IsolationMode;
        _autoSelectJava = config.AutoSelectJava;
        _showGameLog = config.ShowGameLog;
        // 调试信息
        Console.WriteLine($"SetupViewModel初始化: DownloadThreads = {_downloadThreads}");
    }

    public async Task ScanJavaAsync()
    {
        if (IsScanning) return;
        IsScanning = true;
        ScanStatusText = "正在扫描 Java...";
        JavaList.Clear();

        try
        {
            JavaManager.ClearCache();
            var list = await Task.Run(() => JavaManager.SearchAll());
            foreach (var java in list)
                JavaList.Add(java);
            ScanStatusText = $"找到 {JavaList.Count} 个 Java 版本";
            NotificationService.Show($"找到 {JavaList.Count} 个 Java 版本", HintType.Success);
        }
        catch (Exception ex)
        {
            ScanStatusText = $"扫描失败: {ex.Message}";
            NotificationService.Show($"Java 扫描失败: {ex.Message}", HintType.Error);
        }
        finally
        {
            IsScanning = false;
        }
    }

    public void ConfirmJavaPath()
    {
        var input = _javaPathDisplay;
        var resolvedPath = ResolveJavaPath(input);

        if (resolvedPath != null && File.Exists(resolvedPath))
        {
            JavaPath = resolvedPath;
            ScanStatusText = $"Java 路径已设置: {resolvedPath}";
        }
        else if (!string.IsNullOrWhiteSpace(input))
        {
            JavaPath = input;
            ScanStatusText = $"警告: 路径不存在 - {input}";
        }
        else
        {
            JavaPath = "";
            ScanStatusText = "";
        }
    }

    public async Task BrowseJavaPathAsync()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Java 可执行文件|javaw.exe;java.exe|All Files|*.*",
            Title = "选择 javaw.exe"
        };

        if (dialog.ShowDialog() == true)
        {
            var path = dialog.FileName;
            ScanStatusText = "正在验证 Java...";
            IsScanning = true;
            try
            {
                var isValid = await Task.Run(() => JavaManager.ValidateJava(path));
                if (isValid)
                {
                    JavaPath = path;
                    ScanStatusText = $"已设置 Java: {path}";
                    NotificationService.Show($"已设置 Java: {path}", HintType.Success);
                }
                else
                {
                    ScanStatusText = "所选文件不是有效的 Java 运行环境";
                    NotificationService.Show("所选文件不是有效的 Java 运行环境", HintType.Error);
                }
            }
            finally
            {
                IsScanning = false;
            }
        }
    }

    public void ResetSettings()
    {
        var config = NexConfig.Instance;
        MaxMemoryMB = 4096;
        MinMemoryMB = 512;
        JavaPath = "";
        JvmArgs = "";
        GameArgs = "";
        DownloadSource = Core.DownloadSource.BMCLAPI;
        DownloadThreads = 64;
        IsolationMode = Core.InstanceIsolationMode.ModOnly;
        AutoSelectJava = true;
        ShowGameLog = false;
        NotificationService.Show("设置已重置", HintType.Info);
    }
}
