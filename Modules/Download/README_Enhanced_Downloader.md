# NexusLauncher 下载器增强说明

## 📋 改进概览

参考 **HMCL** 和 **PCL** 的优秀设计，对 NexusLauncher 的下载器进行了全面增强。

---

## ✨ 新增功能

### 1. **完整性校验** (来自 HMCL)
- ✅ SHA-1/MD5 哈希校验
- ✅ 文件大小验证
- ✅ ZIP/JAR 格式验证
- ✅ 自动检测损坏文件

```csharp
var integrityCheck = new FileIntegrityCheck("SHA-1", "abc123...", 15728640);
var task = DownloadManager.Instance.AddTask(url, path, integrityCheck);
```

### 2. **多源下载** (来自 PCL)
- ✅ 支持多个下载源（按优先级尝试）
- ✅ 自动故障转移
- ✅ 智能重试机制
- ✅ 可配置重试次数和延迟

```csharp
var sources = new List<string>
{
    "https://official.com/file.jar",      // 主源
    "https://bmclapi.com/file.jar",        // 镜像1
    "https://mcbbs.net/file.jar"           // 镜像2
};
var task = DownloadManager.Instance.AddTask(sources, path, integrityCheck);
```

### 3. **文件缓存机制** (来自 HMCL)
- ✅ 基于哈希的智能缓存
- ✅ 避免重复下载相同文件
- ✅ 跨实例共享文件
- ✅ 自动清理过期缓存（7天）

```
DownloadCache/
├── cache_index.json          # 缓存索引
├── abc123def456.jar          # 缓存文件（以SHA1命名）
└── ...
```

### 4. **断点续传** (整合优化)
- ✅ 自动检测临时文件
- ✅ HTTP Range 请求支持
- ✅ 网络中断后可恢复
- ✅ 原子性文件替换

### 5. **增强的进度跟踪**
- ✅ 实时下载速度
- ✅ 已下载/总大小
- ✅ 当前使用的下载源
- ✅ 重试次数统计

```csharp
task.ProgressChanged += t =>
{
    Console.WriteLine($"进度: {t.Progress:P2}");
    Console.WriteLine($"速度: {FileValidator.FormatBytes(t.Speed)}/s");
    Console.WriteLine($"当前源: {t.CurrentSource}");
    Console.WriteLine($"重试次数: {t.RetryCount}");
};
```

---

## 🔧 核心类说明

### `FileIntegrityCheck`
文件完整性校验配置
```csharp
public class FileIntegrityCheck
{
    public string Algorithm { get; set; }      // 算法: SHA-1, MD5
    public string Checksum { get; set; }        // 期望的哈希值
    public long? ExpectedSize { get; set; }     // 期望的文件大小
}
```

### `DownloadCacheManager`
下载缓存管理器
```csharp
// 检查缓存
var cachedFile = CacheManager.CheckCache(integrityCheck);

// 添加到缓存
CacheManager.AddToCache(filePath, integrityCheck);

// 清理过期缓存
CacheManager.CleanExpiredCache(TimeSpan.FromDays(7));
```

### `DownloadTask` (增强版)
下载任务类，新增属性：
```csharp
public List<string> Sources { get; }              // 多源列表
public FileIntegrityCheck? IntegrityCheck { get; }// 完整性校验
public long DownloadedBytes { get; }              // 已下载字节
public long TotalBytes { get; }                   // 总字节数
public int RetryCount { get; }                    // 重试次数
public string? CurrentSource { get; }             // 当前使用的源
```

### `DownloadManager` (增强版)
下载管理器，新增方法：
```csharp
// 添加单源任务
AddTask(string url, string path, FileIntegrityCheck? check)

// 添加多源任务
AddTask(List<string> sources, string path, FileIntegrityCheck? check)

// 获取运行中的任务
GetRunningTasks()

// 获取总下载速度
GetTotalSpeed()
```

---

## 📊 性能对比

| 特性 | 修改前 | 修改后 |
|------|--------|--------|
| 完整性校验 | ❌ | ✅ SHA-1/MD5 |
| 多源支持 | ❌ | ✅ 自动故障转移 |
| 文件缓存 | ❌ | ✅ 哈希缓存 |
| 断点续传 | ❌ | ✅ 支持 |
| 智能重试 | 简单 | ✅ 多源+延迟 |
| 进度信息 | 基础 | ✅ 详细统计 |

---

## 💡 使用示例

### 基础下载
```csharp
var integrityCheck = new FileIntegrityCheck("SHA-1", "abc123", 1024000);
var task = DownloadManager.Instance.AddTask(url, path, integrityCheck);

task.StatusChanged += t => Console.WriteLine($"状态: {t.Status}");
task.ProgressChanged += t => Console.WriteLine($"进度: {t.Progress:P0}");

await Task.Run(() => task.StartAsync());
```

### 多源下载
```csharp
var sources = new List<string> { url1, url2, url3 };
var task = DownloadManager.Instance.AddTask(sources, path, integrityCheck);
await Task.Run(() => task.StartAsync());
```

### 批量下载
```csharp
DownloadManager.Instance.MaxConcurrentDownloads = 8;

foreach (var file in files)
{
    var check = new FileIntegrityCheck("SHA-1", file.Sha1, file.Size);
    DownloadManager.Instance.AddTask(file.Url, file.Path, check);
}
```

---

## 🎯 实际应用场景

### 1. 游戏版本下载
```csharp
// 客户端 JAR
var clientSources = new List<string>
{
    mojangUrl,
    bmclApiUrl
};
var clientCheck = new FileIntegrityCheck("SHA-1", sha1, size);
DownloadManager.Instance.AddTask(clientSources, clientPath, clientCheck);

// 库文件（批量）
foreach (var lib in libraries)
{
    var libSources = new List<string> { lib.OfficialUrl, lib.BmclUrl };
    var libCheck = new FileIntegrityCheck("SHA-1", lib.Sha1, lib.Size);
    DownloadManager.Instance.AddTask(libSources, lib.Path, libCheck);
}
```

### 2. Mod/资源包下载
```csharp
var modCheck = new FileIntegrityCheck("SHA-1", modSha1, modSize);
var task = DownloadManager.Instance.AddTask(modUrl, modPath, modCheck);
```

### 3. Java 运行时下载
```csharp
var javaSources = new List<string>
{
    adoptiumUrl,
    microsoftUrl
};
var javaCheck = new FileIntegrityCheck("SHA-1", javaSha1, javaSize);
DownloadManager.Instance.AddTask(javaSources, javaPath, javaCheck);
```

---

## 🔍 技术细节

### 下载流程
```
1. 检查缓存 → 命中则复制，跳过下载
2. 检查本地文件 → 有效则跳过
3. 依次尝试每个下载源：
   a. 创建临时文件 (.tmp)
   b. 检测是否支持断点续传
   c. 流式下载到临时文件
   d. 验证完整性 (SHA-1 + 大小)
   e. 原子性移动到目标位置
   f. 添加到缓存
4. 所有源失败 → 报告错误
```

### 缓存策略
- **键**: `{Algorithm}:{Checksum}` (例如: `SHA-1:abc123...`)
- **存储**: `DownloadCache/{checksum}.{ext}`
- **索引**: `DownloadCache/cache_index.json`
- **清理**: 每小时检查，7天未使用则删除

### 并发控制
- 默认: 5 个并发任务
- 可配置: `MaxConcurrentDownloads` 属性
- 推荐值: 
  - 小文件 (<10MB): 8-16
  - 大文件 (>100MB): 2-4
  - 混合场景: 5-8

---

## ⚠️ 注意事项

1. **磁盘空间**: 缓存会占用额外空间，定期清理
2. **内存使用**: 大量并发任务会增加内存占用
3. **网络环境**: 多源下载在网络不稳定时效果更好
4. **文件锁**: 下载过程中不要手动操作 `.tmp` 文件

---

## 🚀 后续优化建议

### 短期
- [ ] 添加下载速度限制功能
- [ ] 支持 P2P 局域网共享
- [ ] 优化缓存压缩存储

### 中期
- [ ] 实现动态线程调整（参考 PCL）
- [ ] 添加 CDN 自动选择
- [ ] 支持 HTTP/3

### 长期
- [ ] BitTorrent 协议支持
- [ ] 分布式缓存网络
- [ ] AI 预测最优下载源

---

## 📚 参考资料

- **HMCL**: `FileDownloadTask.java`, `FetchTask.java`, `CacheRepository.java`
- **PCL**: `ModNet.vb` (LoaderDownload, NetManagerClass)
- **最佳实践**: 多源容错、完整性校验、智能缓存

---

## 👨‍💻 维护者

如有问题或建议，请提交 Issue 或 PR。
