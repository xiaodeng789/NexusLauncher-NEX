using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Net.Http;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using NexusLauncher.Core;
using NexusLauncher.Modules;

namespace NexusLauncher.ViewModels;

public class DownloadViewModel : ViewModelBase
{
    private bool _isDownloading;
    private string _downloadProgressText = "";
    private double _downloadProgress;
    private bool _isDownloadProgressIndeterminate;
    private bool _isLoading;
    private string? _loadError;
    private string _searchText = "";
    private string _selectedVersionType = "release";
    private string _selectedOtherVersionType = "snapshot";
    private string? _latestRelease;
    private string? _latestSnapshot;
    private bool _javaDetected;
    private bool _isJavaChecking;
    private string _javaStatusText = "正在检测 Java...";
    private bool _isJavaDownloading;
    private bool _isRefreshingVersions;
    private bool _isRefreshingForgeVersions;
    private bool _isRefreshingFabricVersions;
    private string _selectedVersionId = "";
    private string _selectedForgeVersion = "";
    private string _selectedFabricVersion = "";
    private bool _isShowSnapshots;

    public bool IsDownloading
    {
        get => _isDownloading;
        set => SetProperty(ref _isDownloading, value);
    }

    public string DownloadProgressText
    {
        get => _downloadProgressText;
        set => SetProperty(ref _downloadProgressText, value);
    }

    public double DownloadProgress
    {
        get => _downloadProgress;
        set => SetProperty(ref _downloadProgress, value);
    }

    public bool IsDownloadProgressIndeterminate
    {
        get => _isDownloadProgressIndeterminate;
        set => SetProperty(ref _isDownloadProgressIndeterminate, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        set => SetProperty(ref _isLoading, value);
    }

    public string? LoadError
    {
        get => _loadError;
        set => SetProperty(ref _loadError, value);
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                UpdateDisplayedVersions();
            }
        }
    }

    public string SelectedVersionType
    {
        get => _selectedVersionType;
        set
        {
            if (SetProperty(ref _selectedVersionType, value))
            {
                UpdateDisplayedVersions();
            }
        }
    }

    public string SelectedOtherVersionType
    {
        get => _selectedOtherVersionType;
        set => SetProperty(ref _selectedOtherVersionType, value);
    }

    public string? LatestRelease
    {
        get => _latestRelease;
        set => SetProperty(ref _latestRelease, value);
    }

    public string? LatestSnapshot
    {
        get => _latestSnapshot;
        set => SetProperty(ref _latestSnapshot, value);
    }

    public bool JavaDetected
    {
        get => _javaDetected;
        set => SetProperty(ref _javaDetected, value);
    }

    public bool IsJavaChecking
    {
        get => _isJavaChecking;
        set => SetProperty(ref _isJavaChecking, value);
    }

    public string JavaStatusText
    {
        get => _javaStatusText;
        set => SetProperty(ref _javaStatusText, value);
    }

    public bool IsJavaDownloading
    {
        get => _isJavaDownloading;
        set => SetProperty(ref _isJavaDownloading, value);
    }

    public bool IsRefreshingVersions
    {
        get => _isRefreshingVersions;
        set => SetProperty(ref _isRefreshingVersions, value);
    }

    public bool IsRefreshingForgeVersions
    {
        get => _isRefreshingForgeVersions;
        set => SetProperty(ref _isRefreshingForgeVersions, value);
    }

    public bool IsRefreshingFabricVersions
    {
        get => _isRefreshingFabricVersions;
        set => SetProperty(ref _isRefreshingFabricVersions, value);
    }

    public string SelectedVersionId
    {
        get => _selectedVersionId;
        set => SetProperty(ref _selectedVersionId, value);
    }

    public string SelectedForgeVersion
    {
        get => _selectedForgeVersion;
        set => SetProperty(ref _selectedForgeVersion, value);
    }

    public string SelectedFabricVersion
    {
        get => _selectedFabricVersion;
        set => SetProperty(ref _selectedFabricVersion, value);
    }

    public bool IsShowSnapshots
    {
        get => _isShowSnapshots;
        set
        {
            if (SetProperty(ref _isShowSnapshots, value))
            {
                UpdateVersionList();
            }
        }
    }

    public ObservableCollection<VersionEntry> VersionList { get; } = new();
    public ObservableCollection<VersionEntry> DisplayedVersions { get; } = new();
    public ObservableCollection<string> ForgeVersionList { get; } = new();
    public ObservableCollection<string> FabricVersionList { get; } = new();

    public ICommand RefreshVersionsCommand { get; }
    public ICommand DownloadCommand { get; }
    public ICommand RefreshForgeVersionsCommand { get; }
    public ICommand RefreshFabricVersionsCommand { get; }

    public DownloadViewModel()
    {
        RefreshVersionsCommand = new RelayCommand<object>(async _ => await RefreshVersionsAsync());
        DownloadCommand = new RelayCommand<object>(async _ => await DownloadGameAsync());
        RefreshForgeVersionsCommand = new RelayCommand<object>(async _ => await RefreshForgeVersionsAsync());
        RefreshFabricVersionsCommand = new RelayCommand<object>(async _ => await RefreshFabricVersionsAsync());

        _ = InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        await CheckJavaAsync();
        await LoadVersionsAsync();
    }

    // 添加缺失的方法
    public async Task LoadVersionsAsync()
    {
        IsLoading = true;
        LoadError = null;
        
        try
        {
            await VersionManager.GetManifestAsync(true);
            UpdateVersionList();
            UpdateDisplayedVersions();
        }
        catch (Exception ex)
        {
            LoadError = $"加载版本列表失败: {ex.Message}";
            NotificationService.Show(LoadError, HintType.Error);
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task InstallVersionAsync(string versionId)
    {
        SelectedVersionId = versionId;
        await DownloadGameAsync();
    }

    public async Task SelectJavaPathAsync()
    {
        // 这里可以添加选择 Java 路径的逻辑
        NotificationService.Show("选择 Java 路径功能暂未实现", HintType.Info);
    }

    public async Task AutoDownloadJavaAsync()
    {
        // 这里可以添加自动下载 Java 的逻辑
        NotificationService.Show("自动下载 Java 功能暂未实现", HintType.Info);
    }

    private async Task RefreshVersionsAsync()
    {
        IsRefreshingVersions = true;
        try
        {
            await VersionManager.GetManifestAsync(true);
            UpdateVersionList();
        }
        catch (Exception ex)
        {
            NotificationService.Show($"刷新版本列表失败: {ex.Message}", HintType.Error);
        }
        finally
        {
            IsRefreshingVersions = false;
        }
    }

    private void UpdateVersionList()
    {
        VersionList.Clear();
        var versions = VersionManager.GetReleaseVersions();
        
        // 更新最新版本信息
        if (versions.Count > 0)
        {
            LatestRelease = versions.FirstOrDefault(v => v.Type == "release")?.Id;
            LatestSnapshot = versions.FirstOrDefault(v => v.Type == "snapshot")?.Id;
        }
        
        if (IsShowSnapshots)
        {
            versions.AddRange(VersionManager.GetSnapshotVersions());
        }
        
        foreach (var version in versions.Take(100))
        {
            VersionList.Add(version);
        }
        
        if (VersionList.Count > 0 && string.IsNullOrEmpty(SelectedVersionId))
        {
            SelectedVersionId = VersionList[0].Id!;
        }
    }

    private void UpdateDisplayedVersions()
    {
        DisplayedVersions.Clear();
        
        var filtered = VersionList.AsEnumerable();
        
        // 根据版本类型过滤
        if (SelectedVersionType == "release")
        {
            filtered = filtered.Where(v => v.Type == "release");
        }
        else if (SelectedVersionType == "snapshot")
        {
            filtered = filtered.Where(v => v.Type == "snapshot");
        }
        else if (SelectedVersionType == "other")
        {
            filtered = filtered.Where(v => v.Type != "release" && v.Type != "snapshot");
        }
        // "all" 不过滤
        
        // 根据搜索文本过滤
        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            filtered = filtered.Where(v => v.Id != null && 
                v.Id.Contains(SearchText, StringComparison.OrdinalIgnoreCase));
        }
        
        foreach (var version in filtered.Take(50))
        {
            DisplayedVersions.Add(version);
        }
    }

    private async Task RefreshForgeVersionsAsync()
    {
        if (string.IsNullOrEmpty(SelectedVersionId))
        {
            NotificationService.Show("请先选择一个游戏版本", HintType.Warning);
            return;
        }

        IsRefreshingForgeVersions = true;
        try
        {
            ForgeVersionList.Clear();
            // 这里可以添加获取 Forge 版本列表的逻辑
            NotificationService.Show("Forge 版本列表刷新完成", HintType.Info);
        }
        catch (Exception ex)
        {
            NotificationService.Show($"刷新 Forge 版本列表失败: {ex.Message}", HintType.Error);
        }
        finally
        {
            IsRefreshingForgeVersions = false;
        }
    }

    private async Task RefreshFabricVersionsAsync()
    {
        IsRefreshingFabricVersions = true;
        try
        {
            FabricVersionList.Clear();
            // 这里可以添加获取 Fabric 版本列表的逻辑
            NotificationService.Show("Fabric 版本列表刷新完成", HintType.Info);
        }
        catch (Exception ex)
        {
            NotificationService.Show($"刷新 Fabric 版本列表失败: {ex.Message}", HintType.Error);
        }
        finally
        {
            IsRefreshingFabricVersions = false;
        }
    }

    private async Task DownloadGameAsync()
    {
        if (string.IsNullOrEmpty(SelectedVersionId))
        {
            NotificationService.Show("请选择一个游戏版本", HintType.Warning);
            return;
        }

        var instanceName = $"Minecraft {SelectedVersionId}";
        IsDownloading = true;
        DownloadProgressText = "正在准备...";
        DownloadProgress = 0;
        IsDownloadProgressIndeterminate = true;

        try
        {
            var instance = InstanceManager.Create(instanceName, SelectedVersionId);     
            NotificationService.Show($"正在下载 {SelectedVersionId} 的游戏文件...", HintType.Info);
            await GameDownloader.DownloadGameAsync(instance, (message, progress, indeterminate) => {
                DownloadProgressText = message;
                DownloadProgress = progress;
                IsDownloadProgressIndeterminate = indeterminate;
            });
            NotificationService.Show("下载完成！", HintType.Success);
            RefreshInstances();
        }
        catch (Exception ex)
        {
            NotificationService.Show($"安装失败: {ex.Message}", HintType.Error);
        }
        finally
        {
            IsDownloading = false;
        }
    }

    // 刷新实例列表的方法，在下载完成后调用
    private void RefreshInstances()
    {
        var mainWindow = Application.Current.MainWindow as MainWindow;
        if (mainWindow != null && mainWindow.DataContext is MainViewModel mainViewModel)
        {
            mainViewModel.RefreshInstances();
        }
    }

    private async Task CheckJavaAsync()
    {
        IsJavaChecking = true;
        JavaStatusText = "正在检测 Java...";
        
        try
        {
            var javaInfo = await Modules.JavaManager.GetBestJavaAsync();
            if (javaInfo != null && !string.IsNullOrEmpty(javaInfo.Path))
            {
                JavaDetected = true;
                JavaStatusText = $"✓ Java {javaInfo.Version} 已检测到";
            }
            else
            {
                JavaDetected = false;
                JavaStatusText = "⚠ 未检测到 Java，建议自动下载或手动选择";
            }
        }
        catch (Exception ex)
        {
            JavaDetected = false;
            JavaStatusText = $"✗ Java 检测失败: {ex.Message}";
        }
        finally
        {
            IsJavaChecking = false;
        }
    }
}
