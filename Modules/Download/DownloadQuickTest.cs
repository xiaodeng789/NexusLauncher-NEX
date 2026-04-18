using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace NexusLauncher.Modules.Download;

/// <summary>
/// 下载器功能快速测试
/// </summary>
public class DownloadQuickTest
{
    public static async Task RunAllTests()
    {
        Console.WriteLine("=== NexusLauncher 增强下载器测试 ===\n");
        
        await Test1_IntegrityCheck();
        await Test2_MultiSource();
        await Test3_CacheManager();
        await Test4_ProgressTracking();
        
        Console.WriteLine("\n=== 所有测试完成 ===");
    }

    private static async Task Test1_IntegrityCheck()
    {
        Console.WriteLine("【测试1】完整性校验功能");
        
        // 创建一个带完整性校验的下载任务
        var check = new FileIntegrityCheck("SHA-1", "test_hash_123", 1024);
        Console.WriteLine($"  ✓ 创建完整性校验: {check}");
        
        var task = new DownloadTask(
            "https://example.com/test.jar",
            @"C:\temp\test.jar",
            check
        );
        
        Console.WriteLine($"  ✓ 创建下载任务");
        Console.WriteLine($"  - 源数量: {task.Sources.Count}");
        Console.WriteLine($"  - 完整性校验: {task.IntegrityCheck != null}");
        Console.WriteLine();
    }

    private static async Task Test2_MultiSource()
    {
        Console.WriteLine("【测试2】多源下载功能");
        
        var sources = new List<string>
        {
            "https://source1.com/file.jar",
            "https://source2.com/file.jar",
            "https://source3.com/file.jar"
        };
        
        var task = new DownloadTask(sources, @"C:\temp\multi.jar");
        
        Console.WriteLine($"  ✓ 创建多源下载任务");
        Console.WriteLine($"  - 源数量: {task.Sources.Count}");
        Console.WriteLine($"  - 源列表:");
        foreach (var source in task.Sources)
        {
            Console.WriteLine($"    • {source}");
        }
        Console.WriteLine();
    }

    private static async Task Test3_CacheManager()
    {
        Console.WriteLine("【测试3】缓存管理器功能");
        
        var cacheDir = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestCache");
        var cacheManager = new DownloadCacheManager(cacheDir);
        
        Console.WriteLine($"  ✓ 初始化缓存管理器");
        Console.WriteLine($"  - 缓存目录: {cacheDir}");
        
        // 模拟添加缓存
        var testFile = System.IO.Path.Combine(cacheDir, "test.txt");
        System.IO.File.WriteAllText(testFile, "test content");
        
        var check = new FileIntegrityCheck("SHA-1", "test_hash");
        cacheManager.AddToCache(testFile, check);
        
        Console.WriteLine($"  ✓ 添加测试文件到缓存");
        
        // 检查缓存
        var cached = cacheManager.CheckCache(check);
        Console.WriteLine($"  ✓ 检查缓存: {(cached != null ? "命中" : "未命中")}");
        
        // 清理测试文件
        if (System.IO.File.Exists(testFile))
            System.IO.File.Delete(testFile);
        
        Console.WriteLine();
    }

    private static async Task Test4_ProgressTracking()
    {
        Console.WriteLine("【测试4】进度跟踪功能");
        
        var task = new DownloadTask(
            "https://example.com/test.jar",
            @"C:\temp\track.jar"
        );
        
        int progressUpdates = 0;
        task.ProgressChanged += t =>
        {
            progressUpdates++;
            if (progressUpdates <= 3) // 只显示前3次
            {
                Console.WriteLine($"  - 进度更新 #{progressUpdates}:");
                Console.WriteLine($"    进度: {t.Progress:P0}");
                Console.WriteLine($"    速度: {Core.FileValidator.FormatBytes(t.Speed)}/s");
                Console.WriteLine($"    已下载: {Core.FileValidator.FormatBytes(t.DownloadedBytes)}");
            }
        };
        
        task.StatusChanged += t =>
        {
            Console.WriteLine($"  - 状态变更: {t.Status}");
        };
        
        Console.WriteLine($"  ✓ 注册事件处理器");
        Console.WriteLine($"  - 当前状态: {task.Status}");
        Console.WriteLine();
    }

    /// <summary>
    /// 实际下载测试（需要网络连接）
    /// </summary>
    public static async Task Test5_ActualDownload()
    {
        Console.WriteLine("【测试5】实际下载测试（可选）");
        Console.Write("  是否执行实际下载测试？(y/n): ");
        var input = Console.ReadLine();
        
        if (!input?.Equals("y", StringComparison.OrdinalIgnoreCase) == true)
        {
            Console.WriteLine("  跳过实际下载测试\n");
            return;
        }
        
        // 使用一个小文件进行测试
        var testUrl = "https://httpbin.org/bytes/1024"; // 1KB 测试文件
        var testPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "test_download.bin");
        
        try
        {
            Console.WriteLine($"  开始下载测试文件...");
            Console.WriteLine($"  URL: {testUrl}");
            Console.WriteLine($"  路径: {testPath}");
            
            var task = DownloadManager.Instance.AddTask(testUrl, testPath);
            
            task.ProgressChanged += t =>
            {
                Console.Write($"\r  进度: {t.Progress:P0} | 速度: {Core.FileValidator.FormatBytes(t.Speed)}/s");
            };
            
            task.StatusChanged += t =>
            {
                if (t.Status == DownloadTaskStatus.Completed)
                {
                    Console.WriteLine($"\n  ✓ 下载完成！");
                    Console.WriteLine($"  - 文件大小: {new System.IO.FileInfo(testPath).Length} bytes");
                }
                else if (t.Status == DownloadTaskStatus.Failed)
                {
                    Console.WriteLine($"\n  ✗ 下载失败: {t.Error}");
                }
            };
            
            await Task.Run(() => task.StartAsync());
            
            // 清理测试文件
            if (System.IO.File.Exists(testPath))
            {
                System.IO.File.Delete(testPath);
                Console.WriteLine("  ✓ 测试文件已清理");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"\n  ✗ 测试失败: {ex.Message}");
        }
        
        Console.WriteLine();
    }
}
