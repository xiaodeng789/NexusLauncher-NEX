using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq.Expressions;
using System.Windows;
using System.Windows.Input;
using NexusLauncher.Core;
using NexusLauncher.Modules;
using NexusLauncher.ViewModels;
using NexusLauncher.Views;

namespace NexusLauncher.ViewModels;

public class MainViewModel : ViewModelBase
{
    private PageType _currentPage = PageType.Home;
    private object? _currentView;
    private string _windowTitle = "NEX - Nexus Launcher";
    private bool _isLaunching;
    private string _launchProgressText = "";
    private double _launchProgressValue;
    private bool _isLaunchProgressIndeterminate = true;
    private string _notificationText = "";
    private bool _notificationVisible;

    public PageType CurrentPage
    {
        get => _currentPage;
        set { SetProperty(ref _currentPage, value); UpdateCurrentView(); }
    }

    public object? CurrentView
    {
        get => _currentView;
        set => SetProperty(ref _currentView, value);
    }

    public string WindowTitle
    {
        get => _windowTitle;
        set => SetProperty(ref _windowTitle, value);
    }

    public bool IsLaunching
    {
        get => _isLaunching;
        set => SetProperty(ref _isLaunching, value);
    }

    public string LaunchProgressText
    {
        get => _launchProgressText;
        set => SetProperty(ref _launchProgressText, value);
    }

    public double LaunchProgressValue
    {
        get => _launchProgressValue;
        set => SetProperty(ref _launchProgressValue, value);
    }

    public bool IsLaunchProgressIndeterminate
    {
        get => _isLaunchProgressIndeterminate;
        set => SetProperty(ref _isLaunchProgressIndeterminate, value);
    }

    public string NotificationText
    {
        get => _notificationText;
        set => SetProperty(ref _notificationText, value);
    }

    public bool NotificationVisible
    {
        get => _notificationVisible;
        set => SetProperty(ref _notificationVisible, value);
    }

    public ObservableCollection<MinecraftInstance> Instances { get; } = new();

    public ICommand NavigateCommand { get; }

    public MainViewModel()
    {
        NavigateCommand = new RelayCommand<string>(NavigateTo);
        NotificationService.NotificationShown += OnNotificationShown;
        NotificationService.NotificationHidden += OnNotificationHidden;
        GameLauncher.ProgressChanged += OnLaunchProgressChanged;
        LoadInstances();
    }

    private void NavigateTo(string? page)
    {
        if (Enum.TryParse<PageType>(page, out var pageType))
            CurrentPage = pageType;
    }

    private void LoadInstances()
    {
        Instances.Clear();
        foreach (var instance in InstanceManager.GetAll().OrderByDescending(i => i.LastPlayed))
            Instances.Add(instance);
    }

    public void RefreshInstances()
    {
        InstanceManager.Refresh();
        LoadInstances();
    }

    private void UpdateCurrentView()
    {
        // 每次切换到首页时重新加载实例
        if (CurrentPage == PageType.Home)
        {
            RefreshInstances();
        }

        CurrentView = CurrentPage switch
        {
            PageType.Home => new HomeView(new HomeViewModel(Instances)),
            PageType.Download => new DownloadView(new DownloadViewModel()),
            PageType.DownloadManager => new DownloadManagerView(new DownloadManagerViewModel()),
            PageType.Instances => new InstancesView(new InstancesViewModel(Instances)),
            PageType.Setup => new SetupView(new SetupViewModel()),
            PageType.About => new AboutView { DataContext = new AboutViewModel() },
            _ => new HomeView(new HomeViewModel(Instances))
        };

        WindowTitle = $"NEX - Nexus Launcher | {CurrentPage switch
        {
            PageType.Home => "首页",
            PageType.Download => "下载中心",
            PageType.DownloadManager => "下载管理",
            PageType.Instances => "实例管理",
            PageType.Setup => "设置",
            PageType.About => "关于",
            _ => "首页"
        }}";
    }

    private void OnNotificationShown(NotificationItem item)
    {
        RunOnUi(() =>
        {
            NotificationText = item.Message;
            NotificationVisible = true;
        });
    }

    private void OnNotificationHidden()
    {
        RunOnUi(() => NotificationVisible = false);
    }

    private void OnLaunchProgressChanged(LaunchProgress progress)
    {
        RunOnUi(() =>
        {
            LaunchProgressText = $"{progress.Stage} - {progress.Detail}";
            LaunchProgressValue = progress.Progress;
            IsLaunchProgressIndeterminate = progress.IsIndeterminate;
            IsLaunching = !progress.IsCompleted && !progress.IsFailed;
        });
    }
}

public class RelayCommand<T> : ICommand
{
    private readonly Action<T?> _execute;
    private readonly Func<T?, bool>? _canExecute;

    public RelayCommand(Action<T?> execute, Func<T?, bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke((T?)parameter) ?? true;
    public void Execute(object? parameter) => _execute((T?)parameter);
    public event EventHandler? CanExecuteChanged { add { } remove { } }
}
