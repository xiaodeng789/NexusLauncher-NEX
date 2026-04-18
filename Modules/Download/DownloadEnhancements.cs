using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace NexusLauncher.Modules.Download;

/// <summary>
/// 文件完整性校验信息（参考 HMCL IntegrityCheck）
/// </summary>
public class FileIntegrityCheck
{
    public string Algorithm { get; set; } = "SHA-1";
    public string Checksum { get; set; } = string.Empty;
    public long? ExpectedSize { get; set; }

    public FileIntegrityCheck(string algorithm, string checksum, long? expectedSize = null)
    {
        Algorithm = algorithm.ToUpperInvariant();
        Checksum = checksum.ToLowerInvariant();
        ExpectedSize = expectedSize;
    }

    public static FileIntegrityCheck? Create(string? algorithm, string? checksum, long? expectedSize = null)
    {
        if (string.IsNullOrEmpty(checksum))
            return null;
        
        return new FileIntegrityCheck(algorithm ?? "SHA-1", checksum, expectedSize);
    }

    public override string ToString()
    {
        return $"IntegrityCheck[Algorithm='{Algorithm}', Checksum='{Checksum}', Size={ExpectedSize}]";
    }
}

/// <summary>
/// 多源下载配置
/// </summary>
public class MultiSourceDownloadConfig
{
    /// <summary>
    /// 主下载源列表（按优先级排序）
    /// </summary>
    public List<string> Sources { get; set; } = new();

    /// <summary>
    /// 完整性校验
    /// </summary>
    public FileIntegrityCheck? IntegrityCheck { get; set; }

    /// <summary>
    /// 目标文件路径
    /// </summary>
    public string TargetPath { get; set; } = string.Empty;

    /// <summary>
    /// 是否启用缓存
    /// </summary>
    public bool EnableCache { get; set; } = true;

    /// <summary>
    /// 最大重试次数
    /// </summary>
    public int MaxRetries { get; set; } = 3;

    /// <summary>
    /// 是否支持断点续传
    /// </summary>
    public bool SupportResume { get; set; } = true;

    public MultiSourceDownloadConfig()
    {
    }

    public MultiSourceDownloadConfig(List<string> sources, string targetPath, FileIntegrityCheck? integrityCheck = null)
    {
        Sources = sources;
        TargetPath = targetPath;
        IntegrityCheck = integrityCheck;
    }
}

/// <summary>
    /// 下载缓存管理器（参考 HMCL CacheRepository）
    /// </summary>
    public class DownloadCacheManager
    {
        private readonly string _cacheDirectory;
        private readonly Dictionary<string, CacheEntry> _cacheIndex = new();
        private readonly object _lock = new();
        private long _maxCacheSize = 5 * 1024 * 1024 * 1024; // 默认最大缓存大小 5GB

        public long MaxCacheSize
        {
            get => _maxCacheSize;
            set => _maxCacheSize = Math.Max(100 * 1024 * 1024, value); // 最小100MB
        }

        public DownloadCacheManager(string cacheDirectory)
        {
            _cacheDirectory = cacheDirectory;
            Directory.CreateDirectory(cacheDirectory);
            LoadCacheIndex();
            StartCacheMaintenance();
        }

        private void LoadCacheIndex()
        {
            try
            {
                var indexFile = Path.Combine(_cacheDirectory, "cache_index.json");
                if (File.Exists(indexFile))
                {
                    var json = File.ReadAllText(indexFile);
                    var entries = Newtonsoft.Json.JsonConvert.DeserializeObject<List<CacheEntry>>(json);
                    if (entries != null)
                    {
                        foreach (var entry in entries)
                        {
                            _cacheIndex[entry.Key] = entry;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"加载缓存索引失败: {ex.Message}");
            }
        }

        private void SaveCacheIndex()
        {
            try
            {
                var indexFile = Path.Combine(_cacheDirectory, "cache_index.json");
                var entries = _cacheIndex.Values.ToList();
                var json = Newtonsoft.Json.JsonConvert.SerializeObject(entries, Newtonsoft.Json.Formatting.Indented);
                File.WriteAllText(indexFile, json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"保存缓存索引失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 检查是否存在匹配的缓存文件
        /// </summary>
        public string? CheckCache(FileIntegrityCheck integrityCheck)
        {
            lock (_lock)
            {
                var key = $"{integrityCheck.Algorithm}:{integrityCheck.Checksum}";
                
                if (_cacheIndex.TryGetValue(key, out var entry))
                {
                    if (File.Exists(entry.FilePath))
                    {
                        // 验证文件大小
                        if (integrityCheck.ExpectedSize.HasValue)
                        {
                            var fileInfo = new FileInfo(entry.FilePath);
                            if (fileInfo.Length != integrityCheck.ExpectedSize.Value)
                            {
                                _cacheIndex.Remove(key);
                                return null;
                            }
                        }

                        // 验证哈希
                        var actualHash = Core.FileValidator.CalculateSha1(entry.FilePath);
                        if (actualHash?.Equals(integrityCheck.Checksum, StringComparison.OrdinalIgnoreCase) == true)
                        {
                            // 更新使用统计
                            entry.LastUsedTime = DateTime.Now;
                            entry.UsageCount++;
                            SaveCacheIndex();
                            
                            System.Diagnostics.Debug.WriteLine($"命中缓存: {entry.FilePath} (使用次数: {entry.UsageCount})");
                            return entry.FilePath;
                        }
                        else
                        {
                            // 哈希不匹配，移除缓存
                            _cacheIndex.Remove(key);
                        }
                    }
                    else
                    {
                        // 文件不存在，移除索引
                        _cacheIndex.Remove(key);
                    }
                }
                return null;
            }
        }

        /// <summary>
        /// 添加文件到缓存
        /// </summary>
        public void AddToCache(string filePath, FileIntegrityCheck integrityCheck)
        {
            lock (_lock)
            {
                var key = $"{integrityCheck.Algorithm}:{integrityCheck.Checksum}";
                
                // 复制文件到缓存目录
                var cacheFileName = $"{integrityCheck.Checksum}.{Path.GetExtension(filePath)}";
                var cachePath = Path.Combine(_cacheDirectory, cacheFileName);

                try
                {
                    if (!File.Exists(cachePath))
                    {
                        File.Copy(filePath, cachePath, true);
                    }

                    var fileInfo = new FileInfo(cachePath);
                    _cacheIndex[key] = new CacheEntry
                    {
                        Key = key,
                        FilePath = cachePath,
                        Algorithm = integrityCheck.Algorithm,
                        Checksum = integrityCheck.Checksum,
                        Size = fileInfo.Length,
                        CachedTime = DateTime.Now,
                        LastUsedTime = DateTime.Now,
                        UsageCount = 1
                    };

                    SaveCacheIndex();
                    System.Diagnostics.Debug.WriteLine($"添加到缓存: {cachePath}");
                    
                    // 检查并清理超出大小限制的缓存
                    CleanCacheBySize();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"缓存文件失败: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// 清理过期缓存
        /// </summary>
        public void CleanExpiredCache(TimeSpan maxAge)
        {
            lock (_lock)
            {
                var expiredKeys = _cacheIndex.Values
                    .Where(e => DateTime.Now - e.LastUsedTime > maxAge)
                    .Select(e => e.Key)
                    .ToList();

                foreach (var key in expiredKeys)
                {
                    if (_cacheIndex.TryGetValue(key, out var entry))
                    {
                        try
                        {
                            if (File.Exists(entry.FilePath))
                                File.Delete(entry.FilePath);
                            _cacheIndex.Remove(key);
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine($"删除过期缓存失败: {ex.Message}");
                        }
                    }
                }

                if (expiredKeys.Count > 0)
                {
                    SaveCacheIndex();
                    System.Diagnostics.Debug.WriteLine($"清理了 {expiredKeys.Count} 个过期缓存文件");
                }
            }
        }

        /// <summary>
        /// 根据大小清理缓存
        /// </summary>
        public void CleanCacheBySize()
        {
            lock (_lock)
            {
                long currentSize = _cacheIndex.Values.Sum(e => e.Size);
                if (currentSize <= _maxCacheSize)
                    return;

                // 计算需要清理的大小
                long sizeToClean = currentSize - (_maxCacheSize * 3 / 4); // 清理到75%

                // 按优先级排序：使用次数少、最后使用时间早的先清理
                var entriesToClean = _cacheIndex.Values
                    .OrderBy(e => e.UsageCount)
                    .ThenBy(e => e.LastUsedTime)
                    .ToList();

                long cleanedSize = 0;
                var keysToRemove = new List<string>();

                foreach (var entry in entriesToClean)
                {
                    if (cleanedSize >= sizeToClean)
                        break;

                    keysToRemove.Add(entry.Key);
                    cleanedSize += entry.Size;
                }

                foreach (var key in keysToRemove)
                {
                    if (_cacheIndex.TryGetValue(key, out var entry))
                    {
                        try
                        {
                            if (File.Exists(entry.FilePath))
                                File.Delete(entry.FilePath);
                            _cacheIndex.Remove(key);
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine($"删除缓存文件失败: {ex.Message}");
                        }
                    }
                }

                if (keysToRemove.Count > 0)
                {
                    SaveCacheIndex();
                    System.Diagnostics.Debug.WriteLine($"清理了 {keysToRemove.Count} 个缓存文件，释放了 {FormatDataSize(cleanedSize)} 空间");
                }
            }
        }

        /// <summary>
        /// 预加载缓存
        /// </summary>
        public async Task PreloadCacheAsync(List<FileIntegrityCheck> integrityChecks, CancellationToken cancellationToken = default)
        {
            // 这里可以实现预加载逻辑，例如后台下载常用文件
            // 暂时只做简单实现
            System.Diagnostics.Debug.WriteLine($"开始预加载 {integrityChecks.Count} 个文件到缓存");
        }

        /// <summary>
        /// 获取缓存统计信息
        /// </summary>
        public CacheStatistics GetCacheStatistics()
        {
            lock (_lock)
            {
                var entries = _cacheIndex.Values.ToList();
                return new CacheStatistics
                {
                    TotalFiles = entries.Count,
                    TotalSize = entries.Sum(e => e.Size),
                    MaxSize = _maxCacheSize,
                    MostUsedFile = entries.OrderByDescending(e => e.UsageCount).FirstOrDefault()?.FilePath,
                    MostUsedCount = entries.Max(e => e.UsageCount)
                };
            }
        }

        /// <summary>
        /// 启动缓存维护任务
        /// </summary>
        private void StartCacheMaintenance()
        {
            Task.Run(async () =>
            {
                while (true)
                {
                    await Task.Delay(TimeSpan.FromHours(6));
                    try
                    {
                        // 清理30天未使用的缓存
                        CleanExpiredCache(TimeSpan.FromDays(30));
                        // 检查并清理超出大小限制的缓存
                        CleanCacheBySize();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"缓存维护失败: {ex.Message}");
                    }
                }
            });
        }

        /// <summary>
        /// 格式化数据大小
        /// </summary>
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

        private class CacheEntry
        {
            public string Key { get; set; } = string.Empty;
            public string FilePath { get; set; } = string.Empty;
            public string Algorithm { get; set; } = string.Empty;
            public string Checksum { get; set; } = string.Empty;
            public long Size { get; set; }
            public DateTime CachedTime { get; set; }
            public DateTime LastUsedTime { get; set; }
            public int UsageCount { get; set; }
        }

        /// <summary>
        /// 缓存统计信息
        /// </summary>
        public class CacheStatistics
        {
            public int TotalFiles { get; set; }
            public long TotalSize { get; set; }
            public long MaxSize { get; set; }
            public string? MostUsedFile { get; set; }
            public int MostUsedCount { get; set; }

            public override string ToString()
            {
                return $"缓存统计: {TotalFiles} 个文件, {FormatDataSize(TotalSize)} / {FormatDataSize(MaxSize)}, 最常用文件: {MostUsedFile} (使用 {MostUsedCount} 次)";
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
    }
