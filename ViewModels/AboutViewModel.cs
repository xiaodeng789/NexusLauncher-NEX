using System.Diagnostics;
using System.Windows.Input;
using NexusLauncher.Core;
using NexusLauncher.Modules;

namespace NexusLauncher.ViewModels;

public class AboutViewModel : ViewModelBase
{
    public ICommand OpenPrivacyPolicyCommand { get; }
    public ICommand OpenDisclaimerCommand { get; }
    public ICommand OpenUserAgreementCommand { get; }
    public ICommand CheckForUpdatesCommand { get; }

    private string _currentVersion;
    public string CurrentVersion
    {
        get => _currentVersion;
        set => SetProperty(ref _currentVersion, value);
    }

    private string _versionStatus = "点击检查更新";
    public string VersionStatus
    {
        get => _versionStatus;
        set => SetProperty(ref _versionStatus, value);
    }

    private bool _isCheckingForUpdates;
    public bool IsCheckingForUpdates
    {
        get => _isCheckingForUpdates;
        set => SetProperty(ref _isCheckingForUpdates, value);
    }

    public AboutViewModel()
    {
        CurrentVersion = AppVersionChecker.GetCurrentVersion();
        OpenPrivacyPolicyCommand = new RelayCommand<string>(_ => OpenUrl("https://rcn7ohso42ql.feishu.cn/wiki/FHYpwQfJhiM1fDkSkyccQNNPnye?from=from_copylink"));
        OpenDisclaimerCommand = new RelayCommand<string>(_ => OpenUrl("https://rcn7ohso42ql.feishu.cn/wiki/KiQIwujLJieDFmkUBaPcFny3nHd?from=from_copylink"));
        OpenUserAgreementCommand = new RelayCommand<string>(_ => OpenUrl("https://rcn7ohso42ql.feishu.cn/wiki/NceuwL5TXixnockWVEQcOY7Vnib?from=from_copylink"));
        CheckForUpdatesCommand = new RelayCommand<string>(_ => CheckForUpdatesAsync());
    }

    private async void CheckForUpdatesAsync()
    {
        try
        {
            IsCheckingForUpdates = true;
            VersionStatus = "检查更新中...";

            var versionInfo = await AppVersionChecker.CheckForUpdatesAsync();
            if (versionInfo?.Version != null)
            {
                if (AppVersionChecker.IsNewVersionAvailable(CurrentVersion, versionInfo.Version))
                {
                    VersionStatus = $"发现新版本: {versionInfo.Version}";
                    // 这里可以添加打开下载链接的逻辑
                }
                else
                {
                    VersionStatus = "当前已是最新版本";
                }
            }
            else
            {
                VersionStatus = "检查更新失败";
            }
        }
        catch (Exception ex)
        {
            VersionStatus = $"检查更新失败: {ex.Message}";
        }
        finally
        {
            IsCheckingForUpdates = false;
        }
    }

    private void OpenUrl(string url)
    {
        try
        {
            var processStartInfo = new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            };
            Process.Start(processStartInfo);
        }
        catch (System.Exception ex)
        {
            System.Console.WriteLine($"打开链接失败: {ex.Message}");
        }
    }
}