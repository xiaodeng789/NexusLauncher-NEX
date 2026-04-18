using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace NexusLauncher.Modules.Download;

public abstract class BaseDownloadProvider : IDownloadProvider
{
    protected readonly HttpClient HttpClient;
    
    public abstract string Name { get; }
    public abstract string BaseUrl { get; }

    protected BaseDownloadProvider()
    {
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = true,
            MaxAutomaticRedirections = 10,
            UseCookies = false,
            AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate,
            ServerCertificateCustomValidationCallback = (sender, cert, chain, sslPolicyErrors) => true,
            MaxConnectionsPerServer = 100,
        };
        
        HttpClient = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromMinutes(30),
            DefaultRequestVersion = System.Net.HttpVersion.Version20,
        };
        
        HttpClient.DefaultRequestHeaders.UserAgent.ParseAdd("NexusLauncher/1.0");
        HttpClient.DefaultRequestHeaders.Accept.ParseAdd("*/*");
        HttpClient.DefaultRequestHeaders.AcceptEncoding.ParseAdd("gzip, deflate, br");
        HttpClient.DefaultRequestHeaders.Connection.ParseAdd("keep-alive");
    }

    public abstract List<string> GetVersionListUrls();
    public abstract string InjectUrl(string originalUrl);
    public virtual int GetConcurrency() => Math.Min(Environment.ProcessorCount * 8, 128);

    public virtual async Task<Stream> DownloadAsync(string url, IProgress<DownloadProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        using var response = await HttpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        
        var contentLength = response.Content.Headers.ContentLength ?? -1;
        var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        
        if (progress == null)
            return stream;
            
        return new ProgressStream(stream, contentLength, progress, cancellationToken);
    }

    public virtual async Task DownloadWithChunkingAsync(string url, string filePath, IProgress<DownloadProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        try
        {
            // 先尝试检查是否支持 Range 请求
            var headRequest = new HttpRequestMessage(HttpMethod.Head, url);
            using var headResponse = await HttpClient.SendAsync(headRequest, cancellationToken);
            headResponse.EnsureSuccessStatusCode();
            
            var contentLength = headResponse.Content.Headers.ContentLength ?? 0;
            var acceptsRanges = headResponse.Headers.AcceptRanges.Contains("bytes");
            
            System.Diagnostics.Debug.WriteLine($"[BaseDownloadProvider] 文件大小: {contentLength} bytes, 支持Range: {acceptsRanges}");
            
            // 如果文件太小或不支持 Range，使用普通下载
            if (contentLength == 0 || contentLength < 1024 * 1024 || !acceptsRanges) // 小于1MB或不支持Range
            {
                System.Diagnostics.Debug.WriteLine($"[BaseDownloadProvider] 使用普通下载模式");
                await DownloadSimpleAsync(url, filePath, progress, cancellationToken);
                return;
            }
            
            // 尝试分块下载
            System.Diagnostics.Debug.WriteLine($"[BaseDownloadProvider] 使用分块下载模式");
            await DownloadChunkedAsync(url, filePath, contentLength, progress, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[BaseDownloadProvider] 分块下载失败，回退到普通下载: {ex.Message}");
            
            // 记录详细错误信息
            if (ex is HttpRequestException httpEx)
            {
                System.Diagnostics.Debug.WriteLine($"[BaseDownloadProvider] HTTP错误: {httpEx.StatusCode}, {httpEx.Message}");
            }
            else if (ex is IOException ioEx)
            {
                System.Diagnostics.Debug.WriteLine($"[BaseDownloadProvider] IO错误: {ioEx.Message}");
            }
            
            // 分块下载失败，回退到普通下载
            try
            {
                await DownloadSimpleAsync(url, filePath, progress, cancellationToken);
            }
            catch (Exception fallbackEx)
            {
                System.Diagnostics.Debug.WriteLine($"[BaseDownloadProvider] 普通下载也失败: {fallbackEx.Message}");
                throw new Exception($"下载失败: {ex.Message}, 回退到普通下载也失败: {fallbackEx.Message}", ex);
            }
        }
    }

    /// <summary>
    /// 简单下载（不分块）
    /// </summary>
    private async Task DownloadSimpleAsync(string url, string filePath, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var stream = await DownloadAsync(url, progress, cancellationToken);
        using var fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true);
        await stream.CopyToAsync(fileStream, 8192, cancellationToken);
    }

    /// <summary>
    /// 分块下载
    /// </summary>
    private async Task DownloadChunkedAsync(string url, string filePath, long contentLength, IProgress<DownloadProgress>? progress, CancellationToken cancellationToken)
    {
        // 动态计算分块数量和大小
        int chunkCount = CalculateOptimalChunkCount(contentLength);
        long chunkSize = CalculateOptimalChunkSize(contentLength, chunkCount);
        
        var chunks = new List<(long start, long end)>();
        for (int i = 0; i < chunkCount; i++)
        {
            long start = i * chunkSize;
            long end = (i == chunkCount - 1) ? contentLength - 1 : (i + 1) * chunkSize - 1;
            chunks.Add((start, end));
        }

        var tempFiles = new string[chunkCount];
        try
        {
            var tasks = new List<Task>();
            long totalDownloaded = 0;
            long[] chunkDownloaded = new long[chunkCount];
            long[] chunkSpeed = new long[chunkCount];
            
            for (int i = 0; i < chunkCount; i++)
            {
                int chunkIndex = i;
                var (start, end) = chunks[i];
                tempFiles[i] = $"{filePath}.chunk{i}";
                
                var chunkProgress = new Progress<DownloadProgress>(p =>
                {
                    Interlocked.Exchange(ref chunkDownloaded[chunkIndex], p.DownloadedBytes);
                    Interlocked.Exchange(ref chunkSpeed[chunkIndex], p.Speed);
                    
                    // 计算总下载量
                    long currentTotal = 0;
                    foreach (var downloaded in chunkDownloaded)
                    {
                        currentTotal += downloaded;
                    }
                    
                    // 计算总速度
                    long currentSpeed = 0;
                    foreach (var speed in chunkSpeed)
                    {
                        currentSpeed += speed;
                    }
                    
                    if (progress != null)
                    {
                        progress.Report(new DownloadProgress
                        {
                            TotalBytes = contentLength,
                            DownloadedBytes = currentTotal,
                            Speed = currentSpeed
                        });
                    }
                });
                
                tasks.Add(DownloadChunkAsync(url, tempFiles[i], start, end, chunkProgress, cancellationToken));
            }

            await Task.WhenAll(tasks);
            await MergeChunksAsync(tempFiles, filePath);
            
            System.Diagnostics.Debug.WriteLine($"[BaseDownloadProvider] 分块下载完成: {chunkCount} 个块，每块大小: {FormatDataSize(chunkSize)}");
        }
        finally
        {
            // 清理临时文件
            foreach (var tempFile in tempFiles)
            {
                if (File.Exists(tempFile))
                {
                    try
                    {
                        File.Delete(tempFile);
                    }
                    catch { }
                }
            }
        }
    }

    /// <summary>
    /// 计算最优分块数量
    /// </summary>
    private int CalculateOptimalChunkCount(long contentLength)
    {
        // 基于文件大小计算分块数量
        if (contentLength < 1024 * 1024) // < 1MB
            return 1;
        else if (contentLength < 10 * 1024 * 1024) // < 10MB
            return 2;
        else if (contentLength < 50 * 1024 * 1024) // < 50MB
            return 4;
        else if (contentLength < 200 * 1024 * 1024) // < 200MB
            return 8;
        else if (contentLength < 500 * 1024 * 1024) // < 500MB
            return 12;
        else
            return Math.Min(16, Environment.ProcessorCount * 2); // 最多16个块
    }

    /// <summary>
    /// 计算最优分块大小
    /// </summary>
    private long CalculateOptimalChunkSize(long contentLength, int chunkCount)
    {
        // 确保每个分块至少1MB
        long minChunkSize = 1024 * 1024;
        long chunkSize = contentLength / chunkCount;
        return Math.Max(minChunkSize, chunkSize);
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

    private async Task DownloadChunkAsync(string url, string filePath, long start, long end, IProgress<DownloadProgress> progress, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(start, end);
        
        using var response = await HttpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        
        var contentLength = end - start + 1;
        var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        
        using var fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true);
        var progressStream = new ProgressStream(stream, contentLength, progress, cancellationToken);
        await progressStream.CopyToAsync(fileStream, 8192, cancellationToken);
    }

    private async Task MergeChunksAsync(string[] tempFiles, string outputPath)
    {
        using var outputStream = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true);
        
        foreach (var tempFile in tempFiles)
        {
            using var tempStream = new FileStream(tempFile, FileMode.Open, FileAccess.Read, FileShare.None, 8192, true);
            await tempStream.CopyToAsync(outputStream, 8192);
        }
    }

    public virtual async Task<string> GetStringAsync(string url, CancellationToken cancellationToken = default)
    {
        return await HttpClient.GetStringAsync(url, cancellationToken);
    }

    protected string ReplaceDomain(string url, string oldDomain, string newDomain)
    {
        if (url.Contains(oldDomain))
            return url.Replace(oldDomain, newDomain);
        return url;
    }
}

internal class ProgressStream : Stream
{
    private readonly Stream _baseStream;
    private readonly long _totalBytes;
    private readonly IProgress<DownloadProgress> _progress;
    private readonly CancellationToken _cancellationToken;
    private long _downloadedBytes;
    private DateTime _lastUpdateTime = DateTime.Now;
    private long _lastDownloadedBytes;

    public ProgressStream(Stream baseStream, long totalBytes, IProgress<DownloadProgress> progress, CancellationToken cancellationToken)
    {
        _baseStream = baseStream;
        _totalBytes = totalBytes;
        _progress = progress;
        _cancellationToken = cancellationToken;
    }

    public override bool CanRead => _baseStream.CanRead;
    public override bool CanSeek => _baseStream.CanSeek;
    public override bool CanWrite => _baseStream.CanWrite;
    public override long Length => _baseStream.Length;
    public override long Position { get => _baseStream.Position; set => _baseStream.Position = value; }

    public override int Read(byte[] buffer, int offset, int count)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        int bytesRead = _baseStream.Read(buffer, offset, count);
        _downloadedBytes += bytesRead;
        UpdateProgress();
        return bytesRead;
    }

    public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        var linkedToken = CancellationTokenSource.CreateLinkedTokenSource(_cancellationToken, cancellationToken).Token;
        int bytesRead = await _baseStream.ReadAsync(buffer, offset, count, linkedToken);
        _downloadedBytes += bytesRead;
        UpdateProgress();
        return bytesRead;
    }

    public override void Flush() => _baseStream.Flush();
    public override long Seek(long offset, SeekOrigin origin) => _baseStream.Seek(offset, origin);
    public override void SetLength(long value) => _baseStream.SetLength(value);
    public override void Write(byte[] buffer, int offset, int count) => _baseStream.Write(buffer, offset, count);
    public override async Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => await _baseStream.WriteAsync(buffer, offset, count, cancellationToken);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _baseStream.Dispose();
        base.Dispose(disposing);
    }

    private void UpdateProgress()
    {
        var now = DateTime.Now;
        var elapsed = now - _lastUpdateTime;
        
        if (elapsed.TotalMilliseconds >= 50)
        {
            long speed = (long)((_downloadedBytes - _lastDownloadedBytes) / elapsed.TotalSeconds);
            _progress.Report(new DownloadProgress
            {
                TotalBytes = _totalBytes,
                DownloadedBytes = _downloadedBytes,
                Speed = speed
            });
            _lastUpdateTime = now;
            _lastDownloadedBytes = _downloadedBytes;
        }
    }
}
