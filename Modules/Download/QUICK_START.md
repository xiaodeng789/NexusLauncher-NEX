# 🚀 NexusLauncher 增强下载器 - 快速开始

## ⚡ 5分钟上手

### 1️⃣ 基础下载（带校验）

```csharp
using NexusLauncher.Modules.Download;

// 创建完整性校验
var check = new FileIntegrityCheck("SHA-1", "abc123def456...", 15728640);

// 添加下载任务
var task = DownloadManager.Instance.AddTask(
    "https://example.com/file.jar", 
    @"C:\Minecraft\file.jar", 
    check
);

// 监听进度
task.ProgressChanged += t => {
    Console.WriteLine($"进度: {t.Progress:P0} | 速度: {FileValidator.FormatBytes(t.Speed)}/s");
};

// 开始下载
await Task.Run(() => task.StartAsync());

// 检查结果
if (task.Status == DownloadTaskStatus.Completed) {
    Console.WriteLine("✓ 下载成功！");
} else {
    Console.WriteLine($"✗ 下载失败: {task.Error}");
}
```

---

### 2️⃣ 多源下载（推荐）

```csharp
// 准备多个下载源
var sources = new List<string> {
    "https://official.minecraft.net/file.jar",      // 官方源
    "https://bmclapi2.bangbang93.com/file.jar",     // BMCLAPI
    "https://download.mcbbs.net/file.jar"           // MCBBS
};

var check = new FileIntegrityCheck("SHA-1", sha1, size);
var task = DownloadManager.Instance.AddTask(sources, path, check);

// 自动故障转移，无需额外代码！
await Task.Run(() => task.StartAsync());
```

---

### 3️⃣ 批量下载

```csharp
// 设置并发数
DownloadManager.Instance.MaxConcurrentDownloads = 8;

// 批量添加任务
var tasks = new List<DownloadTask>();
foreach (var file in files) {
    var check = new FileIntegrityCheck("SHA-1", file.Sha1, file.Size);
    var task = DownloadManager.Instance.AddTask(file.Url, file.Path, check);
    tasks.Add(task);
}

// 监控整体进度
while (tasks.Any(t => t.Status is DownloadTaskStatus.Pending or DownloadTaskStatus.Running)) {
    await Task.Delay(500);
    
    var completed = tasks.Count(t => t.Status == DownloadTaskStatus.Completed);
    var totalSpeed = DownloadManager.Instance.GetTotalSpeed();
    
    Console.WriteLine($"\r完成: {completed}/{tasks.Count} | 总速度: {FileValidator.FormatBytes(totalSpeed)}/s");
}

// 清理已完成的任务
DownloadManager.Instance.RemoveCompletedTasks();
```

---

## 🎯 实际应用场景

### 场景1: 下载游戏客户端

```csharp
public async Task DownloadGameClient(string versionId, string versionFolder)
{
    // 从版本JSON获取信息
    var clientUrl = "https://piston-data.mojang.com/v1/objects/xxx/client.jar";
    var clientSha1 = "abc123...";
    var clientSize = 15728640L;
    
    // 准备多源
    var sources = new List<string> {
        clientUrl,
        $"https://bmclapi2.bangbang93.com/version/{versionId}/client"
    };
    
    var path = Path.Combine(versionFolder, $"{versionId}.jar");
    var check = new FileIntegrityCheck("SHA-1", clientSha1, clientSize);
    
    // 下载
    var task = DownloadManager.Instance.AddTask(sources, path, check);
    
    task.ProgressChanged += t => {
        UpdateProgressUI(t.Progress, t.Speed);
    };
    
    await Task.Run(() => task.StartAsync());
    
    if (task.Status != DownloadTaskStatus.Completed) {
        throw new Exception($"客户端下载失败: {task.Error}");
    }
}
```

---

### 场景2: 下载库文件

```csharp
public async Task DownloadLibraries(List<LibraryInfo> libraries)
{
    // 库文件通常较小，提高并发
    DownloadManager.Instance.MaxConcurrentDownloads = 16;
    
    var tasks = new List<Task>();
    
    foreach (var lib in libraries) {
        // 构造本地路径
        var localPath = GetLibraryPath(lib.Name);
        
        // 跳过已存在的文件
        if (FileValidator.ValidateFile(localPath, lib.Sha1, lib.Size)) {
            continue;
        }
        
        // 准备多源
        var sources = new List<string> {
            lib.OfficialUrl,
            lib.BmclApiUrl
        };
        
        var check = new FileIntegrityCheck("SHA-1", lib.Sha1, lib.Size);
        var task = DownloadManager.Instance.AddTask(sources, localPath, check);
        
        tasks.Add(Task.Run(() => task.StartAsync()));
    }
    
    // 等待所有下载完成
    await Task.WhenAll(tasks);
    
    // 检查是否有失败的
    var failedTasks = DownloadManager.Instance.Tasks
        .Where(t => t.Status == DownloadTaskStatus.Failed)
        .ToList();
    
    if (failedTasks.Any()) {
        Console.WriteLine($"{failedTasks.Count} 个库文件下载失败");
    }
}
```

---

### 场景3: 下载 Mod

```csharp
public async Task DownloadMod(string modUrl, string modPath, string sha1, long size)
{
    var check = new FileIntegrityCheck("SHA-1", sha1, size);
    var task = DownloadManager.Instance.AddTask(modUrl, modPath, check);
    
    // 显示详细进度
    task.ProgressChanged += t => {
        progressBar.Value = t.Progress * 100;
        lblSpeed.Content = $"{FileValidator.FormatBytes(t.Speed)}/s";
        lblSize.Content = $"{FileValidator.FormatBytes(t.DownloadedBytes)} / {FileValidator.FormatBytes(t.TotalBytes)}";
    };
    
    await Task.Run(() => task.StartAsync());
    
    return task.Status == DownloadTaskStatus.Completed;
}
```

---

## 🔧 高级功能

### 断点续传

```csharp
// 自动支持！无需额外配置
// 如果下载中断，重新开始会自动从断点继续

var task = DownloadManager.Instance.AddTask(url, path, check);
await Task.Run(() => task.StartAsync());

// 如果中断...
task.Cancel();

// 重新开始 - 自动续传
var task2 = DownloadManager.Instance.AddTask(url, path, check);
await Task.Run(() => task2.StartAsync());
```

---

### 缓存管理

```csharp
// 查看缓存目录
var cacheDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DownloadCache");

// 手动清理过期缓存（超过7天）
DownloadManager.Instance.CacheManager.CleanExpiredCache(TimeSpan.FromDays(7));

// 缓存自动工作 - 相同哈希的文件会被复用
// 第一次下载：实际下载并缓存
// 第二次下载：从缓存复制（秒级完成）
```

---

### 自定义重试策略

```csharp
// 修改默认重试次数（在 DownloadTask.cs 中）
private const int MaxRetries = 5;  // 改为5次
private const int RetryDelayMs = 1000;  // 改为1秒延迟
```

---

## 📊 监控和调试

### 查看所有运行中的任务

```csharp
var runningTasks = DownloadManager.Instance.GetRunningTasks();
Console.WriteLine($"当前运行 {runningTasks.Count} 个下载任务");

foreach (var task in runningTasks) {
    Console.WriteLine($"  - {Path.GetFileName(task.FilePath)}");
    Console.WriteLine($"    进度: {task.Progress:P0}");
    Console.WriteLine($"    速度: {FileValidator.FormatBytes(task.Speed)}/s");
    Console.WriteLine($"    当前源: {task.CurrentSource}");
    Console.WriteLine($"    重试次数: {task.RetryCount}");
}
```

---

### 获取总下载速度

```csharp
var totalSpeed = DownloadManager.Instance.GetTotalSpeed();
Console.WriteLine($"总下载速度: {FileValidator.FormatBytes(totalSpeed)}/s");
```

---

## ⚠️ 常见问题

### Q: 如何禁用缓存？
A: 目前缓存是自动的，但可以不清理让它自然过期。未来版本会添加开关。

### Q: 多源下载如何选择最优源？
A: 按列表顺序尝试，第一个成功的即为最优源。可以手动排序（最快的放前面）。

### Q: 下载失败怎么办？
A: 检查 `task.Error` 属性获取错误信息。多源下载会自动尝试其他源。

### Q: 如何限制下载速度？
A: 目前不支持限速。可以通过减少并发数间接控制：
```csharp
DownloadManager.Instance.MaxConcurrentDownloads = 2;  // 降低并发
```

---

## 🎓 下一步

1. **阅读完整文档**: `README_Enhanced_Downloader.md`
2. **查看示例**: `DownloadEnhancementExamples.cs`
3. **运行测试**: `DownloadQuickTest.RunAllTests()`
4. **集成到项目**: 替换 `GameDownloader.cs` 中的下载逻辑

---

## 💬 需要帮助？

- 查看 `ENHANCEMENT_SUMMARY.md` 了解设计细节
- 参考 HMCL 和 PCL 的源码
- 提交 Issue 或 PR

---

**祝使用愉快！** 🎉
