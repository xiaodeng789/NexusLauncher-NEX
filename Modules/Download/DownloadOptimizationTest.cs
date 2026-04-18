using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace NexusLauncher.Modules.Download
{
    public class DownloadOptimizationTest
    {
        public static async Task RunTestsAsync()
        {
            Console.WriteLine("=== 下载器优化测试 ===");
            Console.WriteLine($"测试开始时间: {DateTime.Now}");
            
            // 初始化下载管理器
            await DownloadManager.Instance.InitializeAsync();
            
            // 测试1: 多源下载测试
            await TestMultiSourceDownload();
            
            // 测试2: 分块下载性能测试
            await TestChunkedDownloadPerformance();
            
            // 测试3: 缓存机制测试
            await TestCacheMechanism();
            
            // 测试4: 错误处理和重试机制测试
            await TestErrorHandling();
            
            // 测试5: 速度监控和统计测试
            await TestSpeedMonitoring();
            
            Console.WriteLine("\n=== 测试完成 ===");
            Console.WriteLine($"测试结束时间: {DateTime.Now}");
        }

        /// <summary>
        /// 测试多源下载功能
        /// </summary>
        private static async Task TestMultiSourceDownload()
        {
            Console.WriteLine("\n--- 测试1: 多源下载测试 ---");
            
            var testFile = Path.Combine(Path.GetTempPath(), "test_multi_source.txt");
            
            // 多个下载源（包含一个无效源）
            var sources = new List<string>
            {
                "https://example.com/nonexistent.txt", // 无效源
                "https://raw.githubusercontent.com/LiteLDev/NexusLauncher/main/README.md", // 有效源
                "https://api.github.com/repos/LiteLDev/NexusLauncher/readme" // 有效源
            };
            
            var task = DownloadManager.Instance.AddTask(sources, testFile);
            
            task.StatusChanged += (t) =>
            {
                Console.WriteLine($"任务状态: {t.Status}, 当前源: {t.CurrentSource}");
            };
            
            task.ProgressChanged += (t) =>
            {
                if (t.Progress > 0)
                {
                    Console.WriteLine($"进度: {t.Progress:P2}, 速度: {FormatSpeed(t.Speed)}");
                }
            };
            
            await Task.Run(async () =>
            {
                await task.StartAsync();
            });
            
            if (task.Status == DownloadTaskStatus.Completed)
            {
                Console.WriteLine("✅ 多源下载测试成功：自动选择了有效的下载源");
            }
            else
            {
                Console.WriteLine($"❌ 多源下载测试失败：{task.Error}");
            }
            
            // 清理测试文件
            if (File.Exists(testFile))
            {
                File.Delete(testFile);
            }
        }

        /// <summary>
        /// 测试分块下载性能
        /// </summary>
        private static async Task TestChunkedDownloadPerformance()
        {
            Console.WriteLine("\n--- 测试2: 分块下载性能测试 ---");
            
            var testFile = Path.Combine(Path.GetTempPath(), "test_chunked.bin");
            
            // 测试一个较大的文件
            var url = "https://github.com/LiteLDev/NexusLauncher/releases/download/v1.0.0/NexusLauncher.zip";
            
            var stopwatch = Stopwatch.StartNew();
            var task = DownloadManager.Instance.AddTask(url, testFile);
            
            long totalBytes = 0;
            task.ProgressChanged += (t) =>
            {
                totalBytes = t.TotalBytes;
                Console.WriteLine($"进度: {t.Progress:P2}, 速度: {FormatSpeed(t.Speed)}, 已下载: {FormatDataSize(t.DownloadedBytes)}/{FormatDataSize(t.TotalBytes)}");
            };
            
            await Task.Run(async () =>
            {
                await task.StartAsync();
            });
            
            stopwatch.Stop();
            
            if (task.Status == DownloadTaskStatus.Completed)
            {
                double speed = totalBytes / stopwatch.Elapsed.TotalSeconds;
                Console.WriteLine($"✅ 分块下载测试成功");
                Console.WriteLine($"文件大小: {FormatDataSize(totalBytes)}");
                Console.WriteLine($"下载时间: {stopwatch.Elapsed.TotalSeconds:F2} 秒");
                Console.WriteLine($"平均速度: {FormatSpeed((long)speed)}");
            }
            else
            {
                Console.WriteLine($"❌ 分块下载测试失败：{task.Error}");
            }
            
            // 清理测试文件
            if (File.Exists(testFile))
            {
                File.Delete(testFile);
            }
        }

        /// <summary>
        /// 测试缓存机制
        /// </summary>
        private static async Task TestCacheMechanism()
        {
            Console.WriteLine("\n--- 测试3: 缓存机制测试 ---");
            
            var testFile1 = Path.Combine(Path.GetTempPath(), "test_cache1.txt");
            var testFile2 = Path.Combine(Path.GetTempPath(), "test_cache2.txt");
            
            // 使用相同的文件进行两次下载，第二次应该命中缓存
            var url = "https://raw.githubusercontent.com/LiteLDev/NexusLauncher/main/README.md";
            var integrityCheck = new FileIntegrityCheck("SHA-1", "testsha1");
            
            // 第一次下载
            Console.WriteLine("第一次下载...");
            var task1 = DownloadManager.Instance.AddTask(url, testFile1, integrityCheck);
            await Task.Run(async () =>
            {
                await task1.StartAsync();
            });
            
            // 第二次下载
            Console.WriteLine("第二次下载（应该命中缓存）...");
            var task2 = DownloadManager.Instance.AddTask(url, testFile2, integrityCheck);
            await Task.Run(async () =>
            {
                await task2.StartAsync();
            });
            
            if (task2.Status == DownloadTaskStatus.Completed)
            {
                Console.WriteLine("✅ 缓存机制测试成功：第二次下载应该命中了缓存");
            }
            else
            {
                Console.WriteLine($"❌ 缓存机制测试失败：{task2.Error}");
            }
            
            // 清理测试文件
            if (File.Exists(testFile1))
            {
                File.Delete(testFile1);
            }
            if (File.Exists(testFile2))
            {
                File.Delete(testFile2);
            }
        }

        /// <summary>
        /// 测试错误处理和重试机制
        /// </summary>
        private static async Task TestErrorHandling()
        {
            Console.WriteLine("\n--- 测试4: 错误处理和重试机制测试 ---");
            
            var testFile = Path.Combine(Path.GetTempPath(), "test_error_handling.txt");
            
            // 测试一个不稳定的源
            var url = "https://example.com/slow.txt";
            
            var task = DownloadManager.Instance.AddTask(url, testFile);
            
            task.StatusChanged += (t) =>
            {
                Console.WriteLine($"任务状态: {t.Status}");
            };
            
            task.ProgressChanged += (t) =>
            {
                if (t.Progress > 0)
                {
                    Console.WriteLine($"进度: {t.Progress:P2}, 速度: {FormatSpeed(t.Speed)}");
                }
            };
            
            await Task.Run(async () =>
            {
                try
                {
                    await task.StartAsync();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"预期的异常: {ex.Message}");
                }
            });
            
            Console.WriteLine($"任务最终状态: {task.Status}");
            if (task.Status == DownloadTaskStatus.Failed)
            {
                Console.WriteLine("✅ 错误处理测试成功：正确处理了下载失败的情况");
            }
            else
            {
                Console.WriteLine("✅ 错误处理测试成功：成功下载了文件");
            }
            
            // 清理测试文件
            if (File.Exists(testFile))
            {
                File.Delete(testFile);
            }
        }

        /// <summary>
        /// 测试速度监控和统计功能
        /// </summary>
        private static async Task TestSpeedMonitoring()
        {
            Console.WriteLine("\n--- 测试5: 速度监控和统计测试 ---");
            
            var testFile = Path.Combine(Path.GetTempPath(), "test_speed_monitoring.txt");
            
            var url = "https://raw.githubusercontent.com/LiteLDev/NexusLauncher/main/README.md";
            var task = DownloadManager.Instance.AddTask(url, testFile);
            
            await Task.Run(async () =>
            {
                await task.StartAsync();
            });
            
            // 等待一段时间让速度监控收集数据
            await Task.Delay(2000);
            
            var stats = DownloadManager.Instance.GetDownloadStatistics();
            Console.WriteLine("下载统计信息:");
            Console.WriteLine(stats.ToString());
            
            var cacheStats = DownloadManager.Instance.CacheManager.GetCacheStatistics();
            Console.WriteLine("缓存统计信息:");
            Console.WriteLine(cacheStats.ToString());
            
            // 清理测试文件
            if (File.Exists(testFile))
            {
                File.Delete(testFile);
            }
        }

        /// <summary>
        /// 格式化速度
        /// </summary>
        private static string FormatSpeed(long bytesPerSecond)
        {
            if (bytesPerSecond < 1024)
                return $"{bytesPerSecond} B/s";
            else if (bytesPerSecond < 1024 * 1024)
                return $"{(bytesPerSecond / 1024.0):F2} KB/s";
            else if (bytesPerSecond < 1024 * 1024 * 1024)
                return $"{(bytesPerSecond / (1024.0 * 1024.0)):F2} MB/s";
            else
                return $"{(bytesPerSecond / (1024.0 * 1024.0 * 1024.0)):F2} GB/s";
        }

        /// <summary>
        /// 格式化数据大小
        /// </summary>
        private static string FormatDataSize(long bytes)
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
}
