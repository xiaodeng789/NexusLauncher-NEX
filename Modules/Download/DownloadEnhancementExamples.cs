using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NexusLauncher.Modules.Download;

/// <summary>
/// 增强版下载器使用示例
/// </summary>
public class DownloadEnhancementExamples
{
    /// <summary>
    /// 示例1: 基础单源下载（带完整性校验）
    /// </summary>
    public static async Task Example1_BasicDownload()
    {
        var url = "https://example.com/file.jar";
        var filePath = @"C:\Minecraft\versions\1.20.1\1.20.1.jar";
        
        // 创建完整性校验（SHA-1）
        var integrityCheck = new FileIntegrityCheck("SHA-1", "abc123def456...", 15728640);
        
        // 添加下载任务
        var task = DownloadManager.Instance.AddTask(url, filePath, integrityCheck);
        
        // 订阅事件
        task.StatusChanged += t => 
        {
            Console.WriteLine($"状态变更: {t.Status}");
        };
        
        task.ProgressChanged += t =>
        {
            Console.WriteLine($"进度: {t.Progress:P2}, 速度: {Core.FileValidator.FormatBytes(t.Speed)}/s");
        };
        
        // 等待完成
        while (task.Status == DownloadTaskStatus.Pending || task.Status == DownloadTaskStatus.Running)
        {
            await Task.Delay(100);
        }
        
        if (task.Status == DownloadTaskStatus.Completed)
        {
            Console.WriteLine("下载成功！");
        }
        else
        {
            Console.WriteLine($"下载失败: {task.Error}");
        }
    }

    /// <summary>
    /// 示例2: 多源下载（参考 PCL 的多源策略）
    /// </summary>
    public static async Task Example2_MultiSourceDownload()
    {
        var sources = new List<string>
        {
            "https://bmclapi2.bangbang93.com/maven/net/minecraft/client/1.20.1/client-1.20.1.jar",
            "https://download.mcbbs.net/maven/net/minecraft/client/1.20.1/client-1.20.1.jar",
            "https://libraries.minecraft.net/net/minecraft/client/1.20.1/client-1.20.1.jar"
        };
        
        var filePath = @"C:\Minecraft\libraries\net\minecraft\client\1.20.1\client-1.20.1.jar";
        var integrityCheck = new FileIntegrityCheck("SHA-1", "expected_sha1_hash", 15728640);
        
        // 添加多源下载任务
        var task = DownloadManager.Instance.AddTask(sources, filePath, integrityCheck);
        
        // 下载会自动尝试每个源，直到成功或全部失败
        while (task.Status == DownloadTaskStatus.Pending || task.Status == DownloadTaskStatus.Running)
        {
            await Task.Delay(100);
            Console.WriteLine($"当前源: {task.CurrentSource}");
        }
        
        Console.WriteLine($"最终状态: {task.Status}");
    }

    /// <summary>
    /// 示例3: 批量下载并控制并发
    /// </summary>
    public static async Task Example3_BatchDownload()
    {
        // 设置最大并发数（参考 HMCL 的并发控制）
        DownloadManager.Instance.MaxConcurrentDownloads = 8;
        
        var files = new List<(string Url, string Path, string Sha1)>
        {
            ("https://example.com/file1.jar", @"C:\temp\file1.jar", "sha1_1"),
            ("https://example.com/file2.jar", @"C:\temp\file2.jar", "sha1_2"),
            ("https://example.com/file3.jar", @"C:\temp\file3.jar", "sha1_3"),
            // ... 更多文件
        };
        
        var tasks = new List<DownloadTask>();
        
        foreach (var file in files)
        {
            var integrityCheck = new FileIntegrityCheck("SHA-1", file.Sha1);
            var task = DownloadManager.Instance.AddTask(file.Url, file.Path, integrityCheck);
            tasks.Add(task);
        }
        
        // 监控所有任务
        while (tasks.Any(t => t.Status is DownloadTaskStatus.Pending or DownloadTaskStatus.Running))
        {
            var completed = tasks.Count(t => t.Status == DownloadTaskStatus.Completed);
            var failed = tasks.Count(t => t.Status == DownloadTaskStatus.Failed);
            var running = tasks.Count(t => t.Status == DownloadTaskStatus.Running);
            var totalSpeed = DownloadManager.Instance.GetTotalSpeed();
            
            Console.WriteLine($"进度: {completed}/{tasks.Count} 完成, {failed} 失败, {running} 运行中");
            Console.WriteLine($"总速度: {Core.FileValidator.FormatBytes(totalSpeed)}/s");
            
            await Task.Delay(1000);
        }
        
        // 清理已完成的任务
        DownloadManager.Instance.RemoveCompletedTasks();
    }

    /// <summary>
    /// 示例4: 断点续传演示
    /// </summary>
    public static async Task Example4_ResumableDownload()
    {
        var url = "https://example.com/large-file.jar";
        var filePath = @"C:\temp\large-file.jar";
        var integrityCheck = new FileIntegrityCheck("SHA-1", "expected_hash", 104857600); // 100MB
        
        var task = DownloadManager.Instance.AddTask(url, filePath, integrityCheck);
        
        task.ProgressChanged += t =>
        {
            Console.WriteLine($"\r进度: {t.Progress:P2} ({Core.FileValidator.FormatBytes(t.DownloadedBytes)}/{Core.FileValidator.FormatBytes(t.TotalBytes)})");
        };
        
        // 模拟下载过程中取消
        _ = Task.Run(async () =>
        {
            await Task.Delay(5000); // 5秒后取消
            task.Cancel();
            Console.WriteLine("\n已取消下载");
        });
        
        await Task.Run(() => task.StartAsync());
        
        Console.WriteLine($"第一次下载状态: {task.Status}");
        
        // 重新开始下载（会自动检测临时文件并续传）
        var task2 = DownloadManager.Instance.AddTask(url, filePath, integrityCheck);
        await Task.Run(() => task2.StartAsync());
        
        Console.WriteLine($"第二次下载状态: {task2.Status}");
    }

    /// <summary>
    /// 示例5: 缓存机制演示
    /// </summary>
    public static async Task Example5_CacheMechanism()
    {
        var url = "https://example.com/common-lib.jar";
        var filePath1 = @"C:\Minecraft\instances\instance1\mods\lib.jar";
        var filePath2 = @"C:\Minecraft\instances\instance2\mods\lib.jar";
        var sha1 = "common_sha1_hash";
        
        var integrityCheck = new FileIntegrityCheck("SHA-1", sha1);
        
        // 第一次下载 - 会实际下载并缓存
        Console.WriteLine("第一次下载...");
        var task1 = DownloadManager.Instance.AddTask(url, filePath1, integrityCheck);
        await Task.Run(() => task1.StartAsync());
        Console.WriteLine($"第一次: {task1.Status}");
        
        // 第二次下载 - 会从缓存复制（非常快）
        Console.WriteLine("第二次下载（应该从缓存复制）...");
        var task2 = DownloadManager.Instance.AddTask(url, filePath2, integrityCheck);
        await Task.Run(() => task2.StartAsync());
        Console.WriteLine($"第二次: {task2.Status}");
        
        // 查看缓存统计
        Console.WriteLine("缓存功能已自动启用，相同哈希的文件会被缓存复用");
    }

    /// <summary>
    /// 示例6: 在游戏下载中使用（整合到 GameDownloader）
    /// </summary>
    public static async Task Example6_GameDownloadIntegration()
    {
        // 假设这是从版本JSON解析出的客户端JAR信息
        var clientJarUrl = "https://piston-data.mojang.com/v1/objects/xxx/client.jar";
        var clientJarPath = @"C:\Minecraft\versions\1.20.1\1.20.1.jar";
        var clientJarSha1 = "abc123...";
        var clientJarSize = 15728640L;
        
        // 准备多源URL（主源 + BMCLAPI镜像）
        var sources = new List<string>
        {
            clientJarUrl, // Mojang官方
            $"https://bmclapi2.bangbang93.com/version/1.20.1/client", // BMCLAPI
        };
        
        var integrityCheck = new FileIntegrityCheck("SHA-1", clientJarSha1, clientJarSize);
        
        // 添加下载任务
        var task = DownloadManager.Instance.AddTask(sources, clientJarPath, integrityCheck);
        
        // 实时显示进度
        task.ProgressChanged += t =>
        {
            var progress = t.Progress * 100;
            var speed = Core.FileValidator.FormatBytes(t.Speed);
            var downloaded = Core.FileValidator.FormatBytes(t.DownloadedBytes);
            var total = Core.FileValidator.FormatBytes(t.TotalBytes);
            
            Console.Write($"\r下载中: {progress:F1}% | {speed}/s | {downloaded}/{total}");
        };
        
        task.StatusChanged += t =>
        {
            if (t.Status == DownloadTaskStatus.Completed)
            {
                Console.WriteLine("\n✓ 客户端JAR下载完成！");
            }
            else if (t.Status == DownloadTaskStatus.Failed)
            {
                Console.WriteLine($"\n✗ 下载失败: {t.Error}");
            }
        };
        
        // 开始下载
        await Task.Run(() => task.StartAsync());
    }

    /// <summary>
    /// 示例7: 库文件批量下载（优化版）
    /// </summary>
    public static async Task Example7_LibrariesBatchDownload()
    {
        // 模拟从版本JSON解析出的库列表
        var libraries = new List<(string Name, string Url, string Sha1, long Size)>
        {
            ("com.google.guava:guava:32.1.2-jre", 
             "https://libraries.minecraft.net/com/google/guava/guava/32.1.2-jre/guava-32.1.2-jre.jar",
             "sha1_guava", 3000000),
            ("com.google.code.gson:gson:2.10.1",
             "https://libraries.minecraft.net/com/google/code/gson/gson/2.10.1/gson-2.10.1.jar",
             "sha1_gson", 280000),
            // ... 更多库
        };
        
        // 设置较高的并发数（库文件通常较小）
        DownloadManager.Instance.MaxConcurrentDownloads = 16;
        
        var tasks = new List<DownloadTask>();
        
        foreach (var lib in libraries)
        {
            // 构造本地路径
            var pathParts = lib.Name.Replace(':', '/').Split('/');
            var fileName = $"{pathParts.Last()}.jar";
            var localPath = $@"C:\Minecraft\libraries\{string.Join("\\", pathParts)}\{fileName}";
            
            // 准备多源
            var sources = new List<string>
            {
                lib.Url, // 官方源
                $"https://bmclapi2.bangbang93.com/maven/{string.Join("/", pathParts)}/{fileName}" // BMCLAPI
            };
            
            var integrityCheck = new FileIntegrityCheck("SHA-1", lib.Sha1, lib.Size);
            var task = DownloadManager.Instance.AddTask(sources, localPath, integrityCheck);
            tasks.Add(task);
        }
        
        // 监控整体进度
        var startTime = DateTime.Now;
        while (tasks.Any(t => t.Status is DownloadTaskStatus.Pending or DownloadTaskStatus.Running))
        {
            await Task.Delay(500);
            
            var completed = tasks.Count(t => t.Status == DownloadTaskStatus.Completed);
            var failed = tasks.Count(t => t.Status == DownloadTaskStatus.Failed);
            var totalSpeed = DownloadManager.Instance.GetTotalSpeed();
            var elapsed = DateTime.Now - startTime;
            
            Console.WriteLine($"\r库文件下载: {completed}/{tasks.Count} 完成 | " +
                            $"{failed} 失败 | " +
                            $"速度: {Core.FileValidator.FormatBytes(totalSpeed)}/s | " +
                            $"耗时: {elapsed:mm\\:ss}");
        }
        
        var totalTime = DateTime.Now - startTime;
        Console.WriteLine($"\n全部完成！总耗时: {totalTime:mm\\:ss}");
        
        // 清理
        DownloadManager.Instance.RemoveCompletedTasks();
    }
}
