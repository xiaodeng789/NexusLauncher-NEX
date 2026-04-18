using System;
using System.Threading.Tasks;

namespace NexusLauncher.Modules.Download
{
    public class DownloaderTest
    {
        public static async Task RunTestAsync()
        {
            Console.WriteLine("=== 下载器测试 ===");

            // 初始化下载模块
            await DownloadModule.InitializeAsync();
            Console.WriteLine($"当前下载提供者: {DownloadModule.GetCurrentProvider().Name}");

            // 测试下载
            Console.WriteLine("\n测试下载文件...");
            var testUrl = "https://launchermeta.mojang.com/mc/game/version_manifest.json";
            var testFilePath = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "version_manifest.json");
            var task = DownloadModule.DownloadFile(testUrl, testFilePath);

            task.StatusChanged += (t) =>
            {
                Console.WriteLine($"任务状态: {t.Status}");
                if (t.Status == DownloadTaskStatus.Completed)
                {
                    Console.WriteLine("下载完成！");
                }
                else if (t.Status == DownloadTaskStatus.Failed)
                {
                    Console.WriteLine($"下载失败: {t.Error}");
                }
            };

            task.ProgressChanged += (t) =>
            {
                Console.WriteLine($"进度: {t.Progress:P2}, 速度: {new MirrorSpeedTester().FormatSpeed(t.Speed)}");
            };

            // 等待下载完成
            while (task.Status == DownloadTaskStatus.Running || task.Status == DownloadTaskStatus.Pending)
            {
                await Task.Delay(1000);
            }

            // 测试镜像速度
            Console.WriteLine("\n测试镜像速度...");
            await DownloadModule.TestMirrorsAsync((id, speed, latency) =>
            {
                var tester = new MirrorSpeedTester();
                Console.WriteLine($"{id}: 速度={tester.FormatSpeed(speed)}, 延迟={tester.FormatLatency(latency)}");
            });

            Console.WriteLine("\n=== 测试完成 ===");
        }
    }
}