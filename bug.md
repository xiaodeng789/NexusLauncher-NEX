# NexusLauncher Bug 报告

## 一、下载模块 (Download)

### 1. DownloadTask.cs

**Bug 1: 缓存复制文件缺少异常处理**
- 位置: `DownloadTask.cs:L118-L127`
- 问题: 检查缓存逻辑中，如果缓存存在且有效，直接复制文件，但未处理文件已被其他进程占用或权限问题的异常情况，可能导致文件复制失败。
- 建议: 添加 try-catch 处理 IO 异常

**Bug 2: 源可用性检查缺少超时机制**
- 位置: `DownloadTask.cs:L144-L157`
- 问题: 预检查源可用性时，对每个源使用 Head 请求，但未对任何异步操作设置超时或取消机制，可能造成资源阻塞或泄露。
- 建议: 为 HEAD 请求添加 CancellationToken 支持的超时

**Bug 3: 非致命错误被反复重试**
- 位置: `DownloadTask.cs:L206-L221`
- 问题: 在处理异常时，对于非 OperationCanceledException 的异常记录了最后一次异常，但没有明确区分致命错误和可重试错误，可能导致非致命错误被反复重试影响性能。
- 建议: 已经在 IsFatalError 方法中处理，但可以进一步完善错误分类

**Bug 4: provider 可能为空导致空指针**
- 位置: `DownloadTask.cs:L277-L289`
- 问题: 使用下载提供者进行分块下载，但未明确检查 provider 是否为空，如果 provider 为 null 会导致空指针异常。
- 建议: 在调用前添加 null 检查

**Bug 5: 重试延迟配置不灵活**
- 位置: `DownloadTask.cs:L317-L318`
- 问题: 重试延迟使用指数退避策略，但没有提供配置最大延迟时间，可能在重试次数较多时导致任务等待时间过长。
- 建议: 添加 MaxRetryDelay 配置项

**Bug 6: 缺少回退重试机制**
- 位置: `DownloadTask.cs:L170-L178`
- 问题: 在下载失败时，如果当前源是最后一个源但失败了，没有考虑是否有需要回退到最初源进行重试的机制。
- 建议: 添加源回退重试逻辑

### 2. DownloadManager.cs

**Bug 7: 事件触发可能存在并发访问问题**
- 位置: `DownloadManager.cs:L131-L133`
- 问题: 添加任务后立即触发事件和更新任务列表，但未确保这些操作不会引起并发访问问题，可能导致界面更新或状态管理不一致。
- 建议: 使用线程安全的集合或添加锁

**Bug 8: LINQ 性能问题**
- 位置: `DownloadManager.cs:L187-L190`
- 问题: 获取运行中的任务时，使用了 LINQ 表达式直接转换为列表，如果运行中的任务很多，可能导致性能问题。
- 建议: 缓存运行中的任务列表或使用更高效的方式

**Bug 9: Task.Run 未正确 await**
- 位置: `DownloadManager.cs:L273-L274`
- 问题: 启动下载任务使用了 Task.Run 但没有 await，可能导致任务执行完后释放资源失败或发生未处理异常导致程序崩溃。
- 建议: 正确 await Task 或使用 Fire-and-Forget 模式的错误处理

**Bug 10: 任务启动缺少错误处理**
- 位置: `DownloadManager.cs:L261-L275`
- 问题: 启动等待任务时，没有考虑任务取消或失败的回调处理，可能导致已取消的任务被错误地重新启动。
- 建议: 完善任务状态转换逻辑

### 3. BaseDownloadProvider.cs

**Bug 11: 分块下载资源泄漏**
- 位置: `BaseDownloadProvider.cs:L273-L280`
- 问题: 在分块下载中，下载完成后没有关闭或释放资源，可能导致资源泄露。
- 建议: 确保所有 FileStream 和 Stream 在 finally 块中正确关闭

**Bug 12: 并发进度更新数据不一致**
- 位置: `BaseDownloadProvider.cs:L170-L192`
- 问题: 并发处理分块进度时，使用了 Interlocked 来更新下载状态，但没有保证多线程下的数据同步一致性，可能导致进度更新错误。
- 建议: 使用更严格的数据同步机制

### 4. DownloadEnhancements.cs

**Bug 13: 分块大小计算边界条件**
- 位置: `DownloadEnhancements.cs:L243-L249`
- 问题: 计算分块大小时没有考虑边界条件，例如当文件大小小于最小分块大小时可能会导致分块大小计算错误。
- 建议: 添加边界检查

**Bug 14: 目录创建缺少错误处理**
- 位置: `DownloadEnhancements.cs:L128-L132`
- 问题: 尝试创建文件目录时没有进行错误处理，如访问被拒绝或磁盘空间不足，可能导致文件写入失败。
- 建议: 添加详细的错误处理和日志

**Bug 15: 分块合并缺少文件验证**
- 位置: `DownloadEnhancements.cs:L283-L291`
- 问题: 合并分块文件时没有检查临时文件是否存在或文件是否可读，可能导致合并失败或数据损坏。
- 建议: 在合并前验证所有分块文件

**Bug 16: 缓存统计格式化异常**
- 位置: `DownloadEnhancements.cs:L402-L411`
- 问题: 缓存统计输出格式化时没有处理文件路径过长或不存在的特殊情况，可能导致格式化异常或界面渲染错误。
- 建议: 添加空值检查和路径长度限制

---

## 二、ViewModels 模块

### 1. DownloadViewModel.cs

**Bug 17: MainWindow 空指针风险**
- 位置: `DownloadViewModel.cs:L418-422`
- 问题: 在尝试访问 MainWindow 的 DataContext 之前，未检查 MainWindow 是否为 null，若 MainWindow 未正确初始化或已关闭，则可能导致运行时异常。
- 建议: 添加 null 检查

**Bug 18: 版本筛选空指针风险**
- 位置: `DownloadViewModel.cs:L324-326`
- 问题: 在筛选版本时使用了字符串 Contains 方法，但没有对 VersionEntry.Id 进行 null 检查，可能导致空引用异常。
- 建议: 添加 null 检查

**Bug 19: JavaInfo 空指针风险**
- 位置: `DownloadViewModel.cs:L432-433`
- 问题: 在 CheckJavaAsync 方法中访问 JavaInfo 的 Path 属性之前未检查 javaInfo 对象是否为 null，可能导致运行时异常。
- 建议: 添加 null 检查

**Bug 20: UpdateDisplayedVersions 版本列表验证不足**
- 位置: `DownloadViewModel.cs:L178-180`
- 问题: 如果 VersionList 为空或不包含有效元素，且没有对 SelectedVersionType 进行严格校验，可能引发异常。
- 建议: 添加版本列表和选择项验证

**Bug 21: DownloadGameAsync UI 属性空值防护**
- 位置: `DownloadViewModel.cs:L378-412`
- 问题: 在处理下载流程时，但没有对 DownloadProgressText 等 UI 属性做空值防护，如果这些属性为 null，可能在绑定时出现异常。
- 建议: 添加空值检查

### 2. DownloadManagerViewModel.cs

**Bug 22: Dispatcher 空引用风险**
- 位置: `DownloadManagerViewModel.cs:L111-114, L119-122, L127-132, L137-142, L146-150`
- 问题: 多处使用了 Dispatcher.Invoke 来确保 UI 线程安全，但是没有对 Application.Current.Dispatcher 是否为空进行检查，存在潜在的空引用异常风险。
- 建议: 添加 Application.Current 和 Dispatcher 的 null 检查

**Bug 23: oldTask 空指针风险**
- 位置: `DownloadManagerViewModel.cs:L171-172`
- 问题: 在 RetryTask 方法中获取 oldTask 时未检查其是否为 null，然后直接调用其属性，容易引发空引用异常。
- 建议: 添加 null 检查

**Bug 24: Timer 状态检查缺失**
- 位置: `DownloadManagerViewModel.cs:L74-79`
- 问题: 使用 DispatcherTimer 更新统计信息时，没有对 Timer 对象进行状态检查，可能会在关闭应用程序时导致异常。
- 建议: 在窗口关闭时正确停止 Timer

**Bug 25: 事件处理并发访问风险**
- 位置: `DownloadManagerViewModel.cs:L102-103`
- 问题: 在 OnTaskAdded 事件处理中，如果 DownloadTasks 集合被其他线程同时修改，可能引发并发访问异常。
- 建议: 使用线程安全的集合或添加锁

### 3. InstancesViewModel.cs

**Bug 26: SelectedInstance 空指针风险**
- 位置: `InstancesViewModel.cs:L107-109`
- 问题: 访问 SelectedInstance.ModsFolder 之前没有检查 SelectedInstance 是否为 null，存在空指针引用的隐患。
- 建议: 添加 null 检查

**Bug 27: UI 状态同步问题**
- 位置: `InstancesViewModel.cs:L63-64`
- 问题: 在 RefreshInstances 方法中直接将 SelectedInstance 设为 null，但没有后续的 UI 更新逻辑来同步这一状态变化，可能导致 UI 显示不一致。
- 建议: 添加 UI 刷新逻辑

### 4. SetupViewModel.cs

**Bug 28: ResolveJavaPath 返回值验证缺失**
- 位置: `SetupViewModel.cs:L222-223`
- 问题: 在 ConfirmJavaPath 方法中调用 ResolveJavaPath 后，没有验证返回值是否为 null，若路径解析失败则可能导致程序继续使用无效路径引发异常。
- 建议: 添加返回值验证

### 5. HomeViewModel.cs

**Bug 29: SelectedInstance 空指针处理不完善**
- 位置: `HomeViewModel.cs:L57-61`
- 问题: 在 LaunchGameAsync 方法中，如果 SelectedInstance 为 null 时没有正确处理，虽然有判断语句，但如果之后继续调用非空对象相关方法，可能引发空引用。
- 建议: 确保在所有代码路径中都正确处理 null

---

## 三、Views 模块

### 1. DownloadView.xaml.cs

**Bug 30: Button.Tag 类型转换风险**
- 位置: `DownloadView.xaml.cs:L34-38`
- 问题: 在 BtnInstall_Click 事件中，从 Button.Tag 获取 versionId 时未验证类型安全性和是否存在，可能导致运行时类型转换错误。
- 建议: 添加类型检查和异常处理

---

## 四、Core 模块

### 1. FileValidator.cs

**Bug 31: ZipArchive 资源泄漏**
- 位置: `FileValidator.cs:L13-L14`
- 问题: 文件验证器中的 IsValidJarFile 方法没有使用 using 语句来安全释放 ZipArchive 资源，可能导致文件句柄泄漏。
- 建议: 使用 using 语句确保资源释放

**Bug 32: Image 文件流资源泄漏**
- 位置: `FileValidator.cs:L190-L192`
- 问题: 在 IsValidImageFile 中，打开文件流后未正确释放资源，当 Image.FromStream 失败时可能会导致资源泄漏。
- 建议: 使用 using 语句确保资源释放

### 2. NexConfig.cs

**Bug 33: 旧配置文件清理缺失**
- 位置: `NexConfig.cs:L40-L63`
- 问题: LoadOrCreate 方法中在读取配置文件失败后，虽然有重新创建默认配置的逻辑，但没有处理旧配置文件的清理问题。
- 建议: 添加旧配置文件的备份或清理逻辑

---

## 五、Modules 模块

### 1. GameDownloader.cs

**Bug 34: 下载异常信息反馈不明确**
- 位置: `GameDownloader.cs:L340-L345`
- 问题: 在下载过程中，如果遇到异常，错误信息未正确传递给界面以提供具体反馈。
- 建议: 完善异常信息的收集和传递

**Bug 35: 版本信息反序列化失败处理**
- 位置: `GameDownloader.cs:L147-L153`
- 问题: 在下载前解析版本信息时，如果反序列化失败，未给予明确提示给用户。
- 建议: 添加反序列化失败的错误处理和用户提示

### 2. GameLauncher.cs

**Bug 36: Java 路径无效时缺少自动查找机制**
- 位置: `GameLauncher.cs:L70-L83`
- 问题: 在 LaunchAsync 方法中，当检测到 Java 路径无效时，虽然提示错误信息，但缺少自动尝试从其他位置查找 Java 的机制。
- 建议: 添加自动查找有效 Java 的功能

### 3. InstanceManager.cs

**Bug 37: 异步删除目录异常未处理**
- 位置: `InstanceManager.cs:L170-L171`
- 问题: DeleteAsync 方法中尝试异步删除目录，但未捕获 Task 异常可能导致未处理的异常。
- 建议: 添加 try-catch 捕获异步异常

### 4. JavaManager.cs

**Bug 38: 进程输出编码未设置**
- 位置: `JavaManager.cs:L230-L242`
- 问题: ProcessStartInfo 中未设置 StandardOutputEncoding 和 StandardErrorEncoding，可能导致输出乱码或处理错误。
- 建议: 设置正确的编码格式

**Bug 39: Java 路径有效性检查缺失**
- 位置: `JavaManager.cs:L207-L218`
- 问题: GetProbeJavaExe 方法中没有检查路径是否有效或是否已存在，可能导致无效路径。
- 建议: 添加路径有效性验证

### 5. VersionManager.cs

**Bug 40: URL 替换失败处理不完善**
- 位置: `VersionManager.cs:L167-L182`
- 问题: GetVersionDetailJsonAsync 方法中如果 URL 替换失败，可能会导致下载错误的地址或返回 null，影响版本获取功能。
- 建议: 添加 URL 替换失败的错误处理

---

## 六、优先级建议

### 高优先级 (应立即修复)
1. Bug 1 - 缓存复制文件缺少异常处理
2. Bug 4 - provider 可能为空导致空指针
3. Bug 7 - 事件触发可能存在并发访问问题
4. Bug 9 - Task.Run 未正确 await
5. Bug 17 - MainWindow 空指针风险
6. Bug 18 - 版本筛选空指针风险
7. Bug 19 - JavaInfo 空指针风险
8. Bug 22 - Dispatcher 空引用风险
9. Bug 26 - SelectedInstance 空指针风险
10. Bug 31 - ZipArchive 资源泄漏
11. Bug 32 - Image 文件流资源泄漏

### 中优先级 (应尽快修复)
1. Bug 2 - 源可用性检查缺少超时机制
2. Bug 8 - LINQ 性能问题
3. Bug 11 - 分块下载资源泄漏
4. Bug 12 - 并发进度更新数据不一致
5. Bug 23 - oldTask 空指针风险
6. Bug 24 - Timer 状态检查缺失
7. Bug 27 - UI 状态同步问题
8. Bug 28 - ResolveJavaPath 返回值验证缺失
9. Bug 37 - 异步删除目录异常未处理

### 低优先级 (可以在后续版本修复)
1. Bug 3 - 非致命错误被反复重试
2. Bug 5 - 重试延迟配置不灵活
3. Bug 6 - 缺少回退重试机制
4. Bug 10 - 任务启动缺少错误处理
5. Bug 13 - 分块大小计算边界条件
6. Bug 14 - 目录创建缺少错误处理
7. Bug 15 - 分块合并缺少文件验证
8. Bug 16 - 缓存统计格式化异常
9. Bug 20 - UpdateDisplayedVersions 版本列表验证不足
10. Bug 21 - DownloadGameAsync UI 属性空值防护
11. Bug 25 - 事件处理并发访问风险
12. Bug 29 - SelectedInstance 空指针处理不完善
13. Bug 30 - Button.Tag 类型转换风险
14. Bug 33 - 旧配置文件清理缺失
15. Bug 34 - 下载异常信息反馈不明确
16. Bug 35 - 版本信息反序列化失败处理
17. Bug 36 - Java 路径无效时缺少自动查找机制
18. Bug 38 - 进程输出编码未设置
19. Bug 39 - Java 路径有效性检查缺失
20. Bug 40 - URL 替换失败处理不完善
