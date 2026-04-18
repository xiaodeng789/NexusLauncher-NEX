using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace NexusLauncher.Modules.Download
{
    public class DownloadManager
    {
        public static DownloadManager Instance { get; } = new();

        public event Action<DownloadTask>? TaskAdded;
        public event Action<DownloadTask>? TaskRemoved;
        public event Action<DownloadTask>? TaskStatusChanged;
        public event Action<DownloadTask>? TaskProgressChanged;
        public event Action? TaskListChanged;

        public ObservableCollection<DownloadTask> Tasks { get; } = new();

        private int _maxConcurrentDownloads = 10;
        public int MaxConcurrentDownloads
        {
            get => _maxConcurrentDownloads;
            set
            {
                _maxConcurrentDownloads = Math.Max(1, value);
                StartPendingTasks();
            }
        }

        /// <summary>
        /// 下载缓存管理器
        /// </summary>
        public DownloadCacheManager CacheManager { get; private set; }

        private DownloadManager()
        {
            // 初始化缓存目录
            var cacheDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DownloadCache");
            CacheManager = new DownloadCacheManager(cacheDir);
            
            DownloadProviderManager.Instance.ProviderChanged += OnProviderChanged;
            
            // 定期清理过期缓存（7天）
            Task.Run(async () =>
            {
                while (true)
                {
                    await Task.Delay(TimeSpan.FromHours(1));
                    try
                    {
                        CacheManager.CleanExpiredCache(TimeSpan.FromDays(7));
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"清理缓存失败: {ex.Message}");
                    }
                }
            });
            
            // 启动速度监控
            StartSpeedMonitor();
        }

        /// <summary>
        /// 下载统计信息
        /// </summary>
        public class DownloadStatistics
        {
            public int TotalTasks { get; set; }
            public int RunningTasks { get; set; }
            public int CompletedTasks { get; set; }
            public int FailedTasks { get; set; }
            public long TotalDownloadedBytes { get; set; }
            public long CurrentSpeed { get; set; }
            public double AverageSpeed { get; set; }

            public override string ToString()
            {
                return $"下载统计: {RunningTasks} 运行中, {CompletedTasks} 已完成, {FailedTasks} 失败, " +
                       $"总下载: {FormatDataSize(TotalDownloadedBytes)}, " +
                       $"当前速度: {FormatDataSize(CurrentSpeed)}/s, " +
                       $"平均速度: {FormatDataSize((long)AverageSpeed)}/s";
            }

            private string FormatDataSize(long bytes)
            {
                if (bytes < 1024)
                    return $"{bytes} B";
                else if (bytes < 1024 * 1024)
                    return $"{(bytes / 1024.0):F2} KB";
                else if (bytes < 1024 * 1024 * 1024)
                    return $"{(bytes / (1024.0 * 1024.0)):F2} MB";
                else
                    return $"{(bytes / (1024.0 * 1024.0 * 1024.0)):F2} GB";
            }
        }

        public async Task InitializeAsync()
        {
            await DownloadProviderManager.Instance.InitializeAsync();
        }

        /// <summary>
        /// 添加单源下载任务
        /// </summary>
        public DownloadTask AddTask(string url, string filePath, FileIntegrityCheck? integrityCheck = null)
        {
            var task = new DownloadTask(url, filePath, integrityCheck, CacheManager);
            return AddTask(task);
        }

        /// <summary>
        /// 添加多源下载任务（参考 PCL 的多源策略）
        /// </summary>
        public DownloadTask AddTask(List<string> sources, string filePath, FileIntegrityCheck? integrityCheck = null)
        {
            var task = new DownloadTask(sources, filePath, integrityCheck, CacheManager);
            return AddTask(task);
        }

        /// <summary>
        /// 添加已创建的下载任务
        /// </summary>
        public DownloadTask AddTask(DownloadTask task)
        {
            task.StatusChanged += OnTaskStatusChanged;
            task.ProgressChanged += OnTaskProgressChanged;
            Tasks.Add(task);
            TaskAdded?.Invoke(task);
            TaskListChanged?.Invoke();
            StartPendingTasks();
            return task;
        }

        public void RemoveTask(string taskId)
        {
            var task = Tasks.FirstOrDefault(t => t.Id == taskId);
            if (task != null)
            {
                task.Cancel();
                Tasks.Remove(task);
                task.StatusChanged -= OnTaskStatusChanged;
                task.ProgressChanged -= OnTaskProgressChanged;
                task.Dispose();
                TaskRemoved?.Invoke(task);
                TaskListChanged?.Invoke();
            }
        }

        public void CancelAllTasks()
        {
            foreach (var task in Tasks.ToList())
            {
                task.Cancel();
            }
        }

        public void RemoveCompletedTasks()
        {
            var completedTasks = Tasks.Where(t => 
                t.Status == DownloadTaskStatus.Completed || 
                t.Status == DownloadTaskStatus.Failed || 
                t.Status == DownloadTaskStatus.Canceled).ToList();
            
            foreach (var task in completedTasks)
            {
                Tasks.Remove(task);
                task.StatusChanged -= OnTaskStatusChanged;
                task.ProgressChanged -= OnTaskProgressChanged;
                task.Dispose();
                TaskRemoved?.Invoke(task);
            }
            
            if (completedTasks.Count > 0)
            {
                TaskListChanged?.Invoke();
                StartPendingTasks();
            }
        }

        /// <summary>
        /// 获取所有正在运行的任务
        /// </summary>
        public List<DownloadTask> GetRunningTasks()
        {
            return Tasks.Where(t => t.Status == DownloadTaskStatus.Running).ToList();
        }

        /// <summary>
        /// 获取总下载速度
        /// </summary>
        public long GetTotalSpeed()
        {
            return Tasks.Where(t => t.Status == DownloadTaskStatus.Running)
                       .Sum(t => t.Speed);
        }

        /// <summary>
        /// 获取下载统计信息
        /// </summary>
        public DownloadStatistics GetDownloadStatistics()
        {
            var runningTasks = Tasks.Where(t => t.Status == DownloadTaskStatus.Running).ToList();
            var completedTasks = Tasks.Where(t => t.Status == DownloadTaskStatus.Completed).ToList();
            var failedTasks = Tasks.Where(t => t.Status == DownloadTaskStatus.Failed).ToList();
            
            long totalDownloaded = Tasks.Sum(t => t.DownloadedBytes);
            long totalSpeed = GetTotalSpeed();
            
            return new DownloadStatistics
            {
                TotalTasks = Tasks.Count,
                RunningTasks = runningTasks.Count,
                CompletedTasks = completedTasks.Count,
                FailedTasks = failedTasks.Count,
                TotalDownloadedBytes = totalDownloaded,
                CurrentSpeed = totalSpeed,
                AverageSpeed = _speedHistory.Count > 0 ? _speedHistory.Average() : 0
            };
        }

        /// <summary>
        /// 速度历史记录
        /// </summary>
        private readonly List<long> _speedHistory = new();
        private const int SpeedHistorySize = 60; // 1分钟的历史记录

        /// <summary>
        /// 更新速度历史
        /// </summary>
        private void UpdateSpeedHistory()
        {
            long currentSpeed = GetTotalSpeed();
            _speedHistory.Add(currentSpeed);
            
            // 保持历史记录大小
            if (_speedHistory.Count > SpeedHistorySize)
            {
                _speedHistory.RemoveAt(0);
            }
        }

        /// <summary>
        /// 开始速度监控任务
        /// </summary>
        private void StartSpeedMonitor()
        {
            Task.Run(async () =>
            {
                while (true)
                {
                    await Task.Delay(1000); // 每秒更新一次
                    UpdateSpeedHistory();
                }
            });
        }

        private void StartPendingTasks()
        {
            var runningTasks = Tasks.Count(t => t.Status == DownloadTaskStatus.Running);
            var availableSlots = MaxConcurrentDownloads - runningTasks;
            if (availableSlots <= 0) return;

            var pendingTasks = Tasks.Where(t => t.Status == DownloadTaskStatus.Pending)
                                   .Take(availableSlots)
                                   .ToList();
            
            foreach (var task in pendingTasks)
            {
                _ = Task.Run(() => task.StartAsync());
            }
        }

        private void OnTaskStatusChanged(DownloadTask task)
        {
            TaskStatusChanged?.Invoke(task);
            
            if (task.Status == DownloadTaskStatus.Completed || 
                task.Status == DownloadTaskStatus.Failed || 
                task.Status == DownloadTaskStatus.Canceled)
            {
                StartPendingTasks();
            }
        }

        private void OnTaskProgressChanged(DownloadTask task)
        {
            TaskProgressChanged?.Invoke(task);
        }

        private void OnProviderChanged()
        {
            // 当下载提供者变化时，重新开始等待中的任务
            CancelAllTasks();
            StartPendingTasks();
        }
    }
}