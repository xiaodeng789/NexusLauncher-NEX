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
/// 增强版下载任务（整合 HMCL + PCL 优点）
/// </summary>
public class DownloadTask
{
    public string Id { get; }
    public List<string> Sources { get; private set; } = new();
    public string FilePath { get; }
    public FileIntegrityCheck? IntegrityCheck { get; private set; }
    
    public DownloadTaskStatus Status { get; private set; } = DownloadTaskStatus.Pending;
    public double Progress { get; private set; } = 0;
    public long Speed { get; private set; } = 0;
    public long DownloadedBytes { get; private set; } = 0;
    public long TotalBytes { get; private set; } = 0;
    public string? Error { get; private set; } = null;
    public int RetryCount { get; private set; } = 0;
    public string? CurrentSource { get; private set; } = null;
    
    public event Action<DownloadTask>? StatusChanged;
    public event Action<DownloadTask>? ProgressChanged;
    
    private CancellationTokenSource _cancellationTokenSource = new();
    private readonly DownloadCacheManager? _cacheManager;
    private const int MaxRetries = 3;
    private const int InitialRetryDelayMs = 500;
    private const int SourceTimeoutMs = 5000;

    // 源速度记录
    private static Dictionary<string, (long speed, DateTime lastUsed)> _sourceSpeedRecords = new();
    private static readonly object _sourceSpeedLock = new();

    public DownloadTask(string url, string filePath, FileIntegrityCheck? integrityCheck = null, DownloadCacheManager? cacheManager = null)
        : this(new List<string> { url }, filePath, integrityCheck, cacheManager)
    {
    }

    public DownloadTask(List<string> sources, string filePath, FileIntegrityCheck? integrityCheck = null, DownloadCacheManager? cacheManager = null)
    {
        if (sources == null || !sources.Any())
            throw new ArgumentException("至少需要一个下载源", nameof(sources));

        Id = Guid.NewGuid().ToString();
        // 智能排序源：根据历史速度和可用性
        Sources = SortSources(sources);
        FilePath = filePath;
        IntegrityCheck = integrityCheck;
        _cacheManager = cacheManager;
    }

    /// <summary>
    /// 智能排序下载源
    /// </summary>
    private List<string> SortSources(List<string> sources)
    {
        lock (_sourceSpeedLock)
        {
            return sources
                .OrderByDescending(source =>
                {
                    if (_sourceSpeedRecords.TryGetValue(source, out var record))
                    {
                        // 结合速度和时间因素，最近的速度更重要
                        var timeWeight = Math.Max(0, 1 - (DateTime.Now - record.lastUsed).TotalMinutes / 60);
                        return record.speed * timeWeight;
                    }
                    return 0;
                })
                .ToList();
        }
    }

    /// <summary>
    /// 检查源的可用性
    /// </summary>
    private async Task<bool> CheckSourceAvailability(string url, CancellationToken cancellationToken)
    {
        try
        {
            using var client = new HttpClient
            {
                Timeout = TimeSpan.FromMilliseconds(SourceTimeoutMs)
            };
            using var request = new HttpRequestMessage(HttpMethod.Head, url);
            using var response = await client.SendAsync(request, cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task StartAsync()
    {
        if (Status == DownloadTaskStatus.Running)
            return;

        Status = DownloadTaskStatus.Running;
        Error = null;
        RetryCount = 0;
        StatusChanged?.Invoke(this);

        try
        {
            // 1. 检查缓存（参考 HMCL）
            if (IntegrityCheck != null && _cacheManager != null)
            {
                var cachedFile = _cacheManager.CheckCache(IntegrityCheck);
                if (cachedFile != null)
                {
                    await CopyFromCache(cachedFile);
                    Status = DownloadTaskStatus.Completed;
                    StatusChanged?.Invoke(this);
                    return;
                }
            }

            // 2. 检查文件是否已存在且有效
            if (await ValidateExistingFile())
            {
                System.Diagnostics.Debug.WriteLine($"文件已存在且有效: {FilePath}");
                Status = DownloadTaskStatus.Completed;
                StatusChanged?.Invoke(this);
                return;
            }

            // 3. 多源下载（智能选择和故障转移）
            Exception? lastException = null;
            var availableSources = new List<string>();
            
            // 预检查源的可用性
            for (int i = 0; i < Sources.Count; i++)
            {
                if (_cancellationTokenSource.Token.IsCancellationRequested)
                    break;

                var source = Sources[i];
                if (await CheckSourceAvailability(source, _cancellationTokenSource.Token))
                {
                    availableSources.Add(source);
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine($"源不可用: {source}");
                }
            }

            // 如果没有可用源，使用原始源列表
            if (availableSources.Count == 0)
            {
                availableSources = Sources;
            }

            for (int sourceIndex = 0; sourceIndex < availableSources.Count; sourceIndex++)
            {
                if (_cancellationTokenSource.Token.IsCancellationRequested)
                    break;

                var source = availableSources[sourceIndex];
                CurrentSource = source;
                
                try
                {
                    var downloadStartTime = DateTime.Now;
                    await DownloadFromSource(source);
                    var downloadEndTime = DateTime.Now;
                    
                    // 计算下载速度并记录
                    var duration = downloadEndTime - downloadStartTime;
                    if (duration.TotalSeconds > 0)
                    {
                        var speed = (long)(TotalBytes / duration.TotalSeconds);
                        RecordSourceSpeed(source, speed);
                    }
                    
                    // 下载成功，验证完整性
                    if (await ValidateDownloadedFile())
                    {
                        // 添加到缓存
                        if (IntegrityCheck != null && _cacheManager != null)
                        {
                            _cacheManager.AddToCache(FilePath, IntegrityCheck);
                        }
                        
                        Status = DownloadTaskStatus.Completed;
                        StatusChanged?.Invoke(this);
                        return;
                    }
                    else
                    {
                        throw new InvalidDataException("文件完整性校验失败");
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    lastException = ex;
                    System.Diagnostics.Debug.WriteLine($"下载源失败 [{sourceIndex + 1}/{availableSources.Count}]: {source} - {ex.Message}");
                    
                    // 如果不是最后一个源，继续尝试下一个
                    if (sourceIndex < availableSources.Count - 1)
                    {
                        await Task.Delay(RetryDelayMs);
                    }
                }
            }

            // 所有源都失败了
            throw new AggregateException($"所有下载源均失败 (共{availableSources.Count}个)", lastException ?? new Exception("未知错误"));
        }
        catch (OperationCanceledException)
        {
            Status = DownloadTaskStatus.Canceled;
        }
        catch (Exception ex)
        {
            Status = DownloadTaskStatus.Failed;
            Error = ex.Message;
            System.Diagnostics.Debug.WriteLine($"下载失败: {ex}");
        }
        finally
        {
            StatusChanged?.Invoke(this);
        }
    }

    /// <summary>
    /// 记录源的下载速度
    /// </summary>
    private void RecordSourceSpeed(string source, long speed)
    {
        lock (_sourceSpeedLock)
        {
            _sourceSpeedRecords[source] = (speed, DateTime.Now);
            
            // 清理过期记录（超过24小时）
            var expiredSources = _sourceSpeedRecords
                .Where(kv => (DateTime.Now - kv.Value.lastUsed).TotalHours > 24)
                .Select(kv => kv.Key)
                .ToList();
            
            foreach (var expiredSource in expiredSources)
            {
                _sourceSpeedRecords.Remove(expiredSource);
            }
        }
    }

    /// <summary>
    /// 从指定源下载（支持断点续传和分块下载）
    /// </summary>
    private async Task DownloadFromSource(string url)
    {
        var provider = DownloadProviderManager.Instance.CurrentProvider;
        int retryCount = 0;
        
        while (retryCount <= MaxRetries)
        {
            try
            {
                // 使用分块下载
                await provider.DownloadWithChunkingAsync(
                    url, 
                    FilePath, 
                    new Progress<DownloadProgress>(p =>
                    {
                        DownloadedBytes = p.DownloadedBytes;
                        TotalBytes = p.TotalBytes;
                        Progress = TotalBytes > 0 ? (double)DownloadedBytes / TotalBytes : 0;
                        Speed = p.Speed;
                        ProgressChanged?.Invoke(this);
                    }), 
                    _cancellationTokenSource.Token);
                
                // 下载成功，退出循环
                return;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // 分析错误类型
                if (IsFatalError(ex))
                {
                    // 致命错误，直接抛出
                    throw;
                }
                
                retryCount++;
                if (retryCount > MaxRetries)
                {
                    // 达到最大重试次数，抛出异常
                    throw new Exception($"下载失败，已重试 {MaxRetries} 次", ex);
                }
                
                // 指数退避策略
                int delayMs = InitialRetryDelayMs * (1 << (retryCount - 1));
                delayMs = Math.Min(delayMs, 5000); // 最大延迟5秒
                
                System.Diagnostics.Debug.WriteLine($"下载失败，{delayMs}ms 后重试 ({retryCount}/{MaxRetries}): {ex.Message}");
                await Task.Delay(delayMs, _cancellationTokenSource.Token);
            }
        }
    }

    /// <summary>
    /// 判断是否为致命错误（不需要重试）
    /// </summary>
    private bool IsFatalError(Exception ex)
    {
        // 404错误
        if (ex is HttpRequestException httpEx && 
            (httpEx.StatusCode == System.Net.HttpStatusCode.NotFound ||
             httpEx.StatusCode == System.Net.HttpStatusCode.Forbidden))
        {
            return true;
        }
        
        // 文件系统错误
        if (ex is IOException ioEx && 
            (ioEx.Message.Contains("拒绝访问") || 
             ioEx.Message.Contains("access denied")))
        {
            return true;
        }
        
        // 校验错误
        if (ex is InvalidDataException || ex is System.Security.Cryptography.CryptographicException)
        {
            return true;
        }
        
        return false;
    }

    /// <summary>
    /// 保存流到文件（支持追加模式用于断点续传）
    /// </summary>
    private async Task SaveStreamToFileAsync(Stream stream, string filePath, long appendPosition, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var fileMode = appendPosition > 0 ? FileMode.Append : FileMode.Create;
        using var fileStream = new FileStream(filePath, fileMode, FileAccess.Write, FileShare.None, 8192, true);
        
        if (appendPosition > 0)
        {
            fileStream.Position = appendPosition;
        }

        await stream.CopyToAsync(fileStream, 8192, cancellationToken);
    }

    /// <summary>
    /// 从缓存复制文件
    /// </summary>
    private async Task CopyFromCache(string cachedFile)
    {
        var directory = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await Task.Run(() => File.Copy(cachedFile, FilePath, true));
        System.Diagnostics.Debug.WriteLine($"从缓存复制: {cachedFile} -> {FilePath}");
    }

    /// <summary>
    /// 验证已存在的文件
    /// </summary>
    private async Task<bool> ValidateExistingFile()
    {
        if (!File.Exists(FilePath))
            return false;

        var fileInfo = new FileInfo(FilePath);
        
        // 文件大小为0，肯定无效
        if (fileInfo.Length == 0)
        {
            System.Diagnostics.Debug.WriteLine($"[DownloadTask] ❌ 文件大小为0，无效: {FilePath}");
            return false;
        }

        // 如果没有提供完整性检查信息，只进行基本验证（文件大小 > 0）
        if (IntegrityCheck == null)
        {
            System.Diagnostics.Debug.WriteLine($"[DownloadTask] ⚠️ 未提供完整性检查信息，仅进行基本验证: {FilePath} ({fileInfo.Length} bytes)");
            
            // 对于 JAR/ZIP 文件，额外验证格式
            if (FilePath.EndsWith(".jar", StringComparison.OrdinalIgnoreCase) ||
                FilePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                if (!Core.FileValidator.IsValidZipFile(FilePath))
                {
                    System.Diagnostics.Debug.WriteLine($"[DownloadTask] ❌ ZIP/JAR 文件格式无效: {FilePath}");
                    return false;
                }
            }
            
            return true; // 基本验证通过
        }

        // 有完整性检查信息，进行严格验证
        // 检查文件大小
        if (IntegrityCheck.ExpectedSize.HasValue)
        {
            if (fileInfo.Length != IntegrityCheck.ExpectedSize.Value)
            {
                System.Diagnostics.Debug.WriteLine($"[DownloadTask] ❌ 文件大小不匹配: 预期 {IntegrityCheck.ExpectedSize}, 实际 {fileInfo.Length}");
                return false;
            }
        }

        // 检查哈希
        if (!string.IsNullOrEmpty(IntegrityCheck.Checksum))
        {
            var actualHash = Core.FileValidator.CalculateSha1(FilePath);
            if (actualHash?.Equals(IntegrityCheck.Checksum, StringComparison.OrdinalIgnoreCase) != true)
            {
                System.Diagnostics.Debug.WriteLine($"[DownloadTask] ❌ SHA1 不匹配: 预期 {IntegrityCheck.Checksum}, 实际 {actualHash}");
                return false;
            }
        }

        // 额外验证：JAR/ZIP 文件
        if (FilePath.EndsWith(".jar", StringComparison.OrdinalIgnoreCase) ||
            FilePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            if (!Core.FileValidator.IsValidZipFile(FilePath))
            {
                System.Diagnostics.Debug.WriteLine($"[DownloadTask] ❌ ZIP/JAR 文件格式无效: {FilePath}");
                return false;
            }
        }

        System.Diagnostics.Debug.WriteLine($"[DownloadTask] ✅ 文件验证通过: {FilePath} ({fileInfo.Length} bytes)");
        return true;
    }

    /// <summary>
    /// 验证下载完成的文件
    /// </summary>
    private async Task<bool> ValidateDownloadedFile()
    {
        return await ValidateExistingFile();
    }

    public void Cancel()
    {
        if (Status == DownloadTaskStatus.Running)
        {
            _cancellationTokenSource.Cancel();
            Status = DownloadTaskStatus.Canceling;
            StatusChanged?.Invoke(this);
        }
    }

    public void Dispose()
    {
        _cancellationTokenSource?.Dispose();
    }
}

public enum DownloadTaskStatus 
{ 
    Pending, 
    Running, 
    Canceling, 
    Canceled, 
    Completed, 
    Failed 
}