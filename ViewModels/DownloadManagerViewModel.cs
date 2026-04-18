using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using NexusLauncher.Core;
using NexusLauncher.Modules.Download;

namespace NexusLauncher.ViewModels;

public class DownloadManagerViewModel : ViewModelBase
{
    private int _runningCount;
    private int _pendingCount;
    private string _totalSpeedText = "0 B/s";
    private int _maxConcurrentDownloads;
    private bool _hasTasks;

    public ObservableCollection<DownloadTaskItem> DownloadTasks { get; } = new();

    public int RunningCount
    {
        get => _runningCount;
        set => SetProperty(ref _runningCount, value);
    }

    public int PendingCount
    {
        get => _pendingCount;
        set => SetProperty(ref _pendingCount, value);
    }

    public string TotalSpeedText
    {
        get => _totalSpeedText;
        set => SetProperty(ref _totalSpeedText, value);
    }

    public int MaxConcurrentDownloads
    {
        get => _maxConcurrentDownloads;
        set
        {
            if (SetProperty(ref _maxConcurrentDownloads, value))
            {
                Modules.Download.DownloadManager.Instance.MaxConcurrentDownloads = value;
            }
        }
    }

    public bool HasTasks
    {
        get => _hasTasks;
        set => SetProperty(ref _hasTasks, value);
    }

    public DownloadManagerViewModel()
    {
        // 初始化并发数
        MaxConcurrentDownloads = Modules.Download.DownloadManager.Instance.MaxConcurrentDownloads;

        // 订阅下载管理器事件
        var manager = Modules.Download.DownloadManager.Instance;
        manager.TaskAdded += OnTaskAdded;
        manager.TaskRemoved += OnTaskRemoved;
        manager.TaskStatusChanged += OnTaskStatusChanged;
        manager.TaskProgressChanged += OnTaskProgressChanged;
        manager.TaskListChanged += OnTaskListChanged;

        // 加载现有任务
        LoadExistingTasks();

        // 启动定时器更新统计信息
        var timer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(500)
        };
        timer.Tick += (s, e) => UpdateStatistics();
        timer.Start();
    }

    private void LoadExistingTasks()
    {
        var manager = Modules.Download.DownloadManager.Instance;
        foreach (var task in manager.Tasks)
        {
            AddTaskItem(task);
        }
        UpdateStatistics();
    }

    private void AddTaskItem(Modules.Download.DownloadTask task)
    {
        var item = new DownloadTaskItem(task);
        DownloadTasks.Add(item);
        UpdateStatistics();
    }

    private void RemoveTaskItem(string taskId)
    {
        var item = DownloadTasks.FirstOrDefault(t => t.Id == taskId);
        if (item != null)
        {
            DownloadTasks.Remove(item);
            UpdateStatistics();
        }
    }

    private void OnTaskAdded(Modules.Download.DownloadTask task)
    {
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            AddTaskItem(task);
        });
    }

    private void OnTaskRemoved(Modules.Download.DownloadTask task)
    {
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            RemoveTaskItem(task.Id);
        });
    }

    private void OnTaskStatusChanged(Modules.Download.DownloadTask task)
    {
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            var item = DownloadTasks.FirstOrDefault(t => t.Id == task.Id);
            item?.Refresh();
            UpdateStatistics();
        });
    }

    private void OnTaskProgressChanged(Modules.Download.DownloadTask task)
    {
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            var item = DownloadTasks.FirstOrDefault(t => t.Id == task.Id);
            item?.Refresh();
        });
    }

    private void OnTaskListChanged()
    {
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            UpdateStatistics();
        });
    }

    private void UpdateStatistics()
    {
        var manager = Modules.Download.DownloadManager.Instance;
        
        RunningCount = manager.Tasks.Count(t => t.Status == DownloadTaskStatus.Running);
        PendingCount = manager.Tasks.Count(t => t.Status == DownloadTaskStatus.Pending);
        TotalSpeedText = Core.FileValidator.FormatBytes(manager.GetTotalSpeed()) + "/s";
        HasTasks = DownloadTasks.Count > 0;
    }

    public void CancelTask(string taskId)
    {
        var task = Modules.Download.DownloadManager.Instance.Tasks.FirstOrDefault(t => t.Id == taskId);
        task?.Cancel();
    }

    public void RetryTask(string taskId)
    {
        var oldTask = Modules.Download.DownloadManager.Instance.Tasks.FirstOrDefault(t => t.Id == taskId);
        if (oldTask == null) return;

        // 移除旧任务
        Modules.Download.DownloadManager.Instance.RemoveTask(taskId);

        // 创建新任务（使用相同的源和配置）
        var newTask = new Modules.Download.DownloadTask(
            oldTask.Sources,
            oldTask.FilePath,
            oldTask.IntegrityCheck,
            Modules.Download.DownloadManager.Instance.CacheManager
        );

        Modules.Download.DownloadManager.Instance.AddTask(newTask);
    }

    public void RemoveTask(string taskId)
    {
        Modules.Download.DownloadManager.Instance.RemoveTask(taskId);
    }

    public void PauseAllTasks()
    {
        var manager = Modules.Download.DownloadManager.Instance;
        foreach (var task in manager.Tasks.Where(t => t.Status == DownloadTaskStatus.Running).ToList())
        {
            task.Cancel();
        }
    }

    public void ClearCompletedTasks()
    {
        Modules.Download.DownloadManager.Instance.RemoveCompletedTasks();
    }

    public void ClearAllTasks()
    {
        var manager = Modules.Download.DownloadManager.Instance;
        foreach (var task in manager.Tasks.ToList())
        {
            task.Cancel();
            manager.RemoveTask(task.Id);
        }
    }
}

/// <summary>
/// 下载任务显示项
/// </summary>
public class DownloadTaskItem : INotifyPropertyChanged
{
    private readonly Modules.Download.DownloadTask _task;

    public string Id => _task.Id;
    public string FileName => System.IO.Path.GetFileName(_task.FilePath);
    public DownloadTaskStatus Status => _task.Status;
    public double Progress => _task.Progress;
    public long Speed => _task.Speed;
    public long DownloadedBytes => _task.DownloadedBytes;
    public long TotalBytes => _task.TotalBytes;
    public string? Error => _task.Error;
    public int RetryCount => _task.RetryCount;
    public string? CurrentSource => _task.CurrentSource;

    public string StatusText => _task.Status switch
    {
        DownloadTaskStatus.Pending => "等待中",
        DownloadTaskStatus.Running => "下载中",
        DownloadTaskStatus.Canceling => "取消中",
        DownloadTaskStatus.Canceled => "已取消",
        DownloadTaskStatus.Completed => "已完成",
        DownloadTaskStatus.Failed => "失败",
        _ => "未知"
    };

    public string SpeedText => Core.FileValidator.FormatBytes(_task.Speed) + "/s";

    public string ProgressDetail => _task.TotalBytes > 0
        ? $"{Core.FileValidator.FormatBytes(_task.DownloadedBytes)} / {Core.FileValidator.FormatBytes(_task.TotalBytes)}"
        : Core.FileValidator.FormatBytes(_task.DownloadedBytes);

    public bool CanCancel => _task.Status == DownloadTaskStatus.Running || _task.Status == DownloadTaskStatus.Pending;
    public bool CanRetry => _task.Status == DownloadTaskStatus.Failed || _task.Status == DownloadTaskStatus.Canceled;

    public DownloadTaskItem(Modules.Download.DownloadTask task)
    {
        _task = task;
    }

    public void Refresh()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Status)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StatusText)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Progress)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Speed)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SpeedText)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DownloadedBytes)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TotalBytes)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ProgressDetail)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Error)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(RetryCount)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanCancel)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanRetry)));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
