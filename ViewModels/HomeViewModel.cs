using System.Collections.ObjectModel;
using System.Windows;
using NexusLauncher.Core;
using NexusLauncher.Modules;

namespace NexusLauncher.ViewModels;

public class HomeViewModel : ViewModelBase
{
    private MinecraftInstance? _selectedInstance;
    private string _playerName = "";
    private LoginType _loginType = LoginType.Offline;
    private bool _isMicrosoftLoggingIn;
    private string _loginStatus = "";

    public MinecraftInstance? SelectedInstance
    {
        get => _selectedInstance;
        set => SetProperty(ref _selectedInstance, value);
    }

    public string PlayerName
    {
        get => _playerName;
        set => SetProperty(ref _playerName, value);
    }

    public LoginType LoginType
    {
        get => _loginType;
        set => SetProperty(ref _loginType, value);
    }

    public bool IsMicrosoftLoggingIn
    {
        get => _isMicrosoftLoggingIn;
        set => SetProperty(ref _isMicrosoftLoggingIn, value);
    }

    public string LoginStatus
    {
        get => _loginStatus;
        set => SetProperty(ref _loginStatus, value);
    }

    public ObservableCollection<MinecraftInstance> Instances { get; }

    public HomeViewModel(ObservableCollection<MinecraftInstance> instances)
    {
        Instances = instances;
        PlayerName = NexConfig.Instance.LastPlayerName ?? "Steve";
        LoginType = NexConfig.Instance.LastLoginType;
    }

    public async Task LaunchGameAsync()
    {
        if (SelectedInstance == null)
        {
            NotificationService.Show("请先选择一个游戏实例", HintType.Warning);
            return;
        }

        if (string.IsNullOrWhiteSpace(PlayerName))
        {
            NotificationService.Show("请输入玩家名称", HintType.Warning);
            return;
        }

        NexConfig.Instance.LastPlayerName = PlayerName;
        NexConfig.Instance.LastLoginType = LoginType;
        NexConfig.Instance.Save();

        var options = new LaunchOptions
        {
            Instance = SelectedInstance,
            PlayerName = PlayerName,
            PlayerUuid = NexConfig.Instance.Uuid,
            AccessToken = NexConfig.Instance.AccessToken,
            ServerIp = SelectedInstance.ServerIp,
            MemoryMB = SelectedInstance.CustomMemoryMB ?? NexConfig.Instance.MaxMemoryMB,
            JavaPath = SelectedInstance.CustomJavaPath ?? NexConfig.Instance.JavaPath,
            ExtraJvmArgs = SelectedInstance.CustomJvmArgs ?? NexConfig.Instance.JvmArgs,
            ExtraGameArgs = SelectedInstance.CustomGameArgs ?? NexConfig.Instance.GameArgs
        };

        await GameLauncher.LaunchAsync(options);
    }

    public async Task MicrosoftLoginAsync()
    {
        IsMicrosoftLoggingIn = true;
        LoginStatus = "正在打开微软登录...";

        var result = await AuthService.MicrosoftLoginAsync();

        IsMicrosoftLoggingIn = false;

        if (result.IsSuccess)
        {
            PlayerName = result.PlayerName ?? "";
            NexConfig.Instance.AccessToken = result.AccessToken;
            NexConfig.Instance.RefreshToken = result.RefreshToken;
            NexConfig.Instance.Uuid = result.Uuid;
            NexConfig.Instance.LastLoginType = Core.LoginType.Microsoft;
            NexConfig.Instance.Save();
            LoginStatus = $"已登录: {result.PlayerName}";
            NotificationService.Show($"欢迎回来, {result.PlayerName}!", HintType.Success);
        }
        else
        {
            LoginStatus = $"登录失败: {result.Error}";
            NotificationService.Show($"微软登录失败: {result.Error}", HintType.Error);
        }
    }

    public void OfflineLogin()
    {
        if (string.IsNullOrWhiteSpace(PlayerName))
        {
            NotificationService.Show("请输入玩家名称", HintType.Warning);
            return;
        }

        var result = AuthService.CreateOfflineAccount(PlayerName);
        NexConfig.Instance.Uuid = result.Uuid;
        NexConfig.Instance.LastLoginType = Core.LoginType.Offline;
        NexConfig.Instance.Save();
        LoginStatus = $"离线模式: {PlayerName}";
        NotificationService.Show($"已切换到离线模式: {PlayerName}", HintType.Info);
    }
}
