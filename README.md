# NexusLauncher

NexusLauncher 是一个现代化的 Minecraft 启动器，使用 C# WPF 开发，支持多实例管理、自动下载、主题切换等功能。

## 功能特性

- **多实例管理**：创建和管理多个 Minecraft 实例
- **自动下载**：支持从多个镜像源自动下载游戏文件
- **主题切换**：内置明暗两种主题
- **用户友好界面**：现代化的 WPF 界面设计
- **多版本支持**：支持不同版本的 Minecraft
- **Java 管理**：自动检测和管理 Java 版本

## 技术栈

- **开发语言**：C#
- **框架**：.NET 9.0
- **UI 框架**：WPF
- **架构**：MVVM (Model-View-ViewModel)
- **构建工具**：MSBuild

## 安装说明

### 系统要求

- Windows 10 或更高版本
- .NET 9.0 运行时
- Java 8 或更高版本（用于运行 Minecraft）

### 安装步骤

1. 从 [GitHub Releases](https://github.com/yourusername/NexusLauncher/releases) 下载最新版本的安装包
2. 运行安装程序并按照提示完成安装
3. 启动 NexusLauncher

### 从源码构建

1. 克隆仓库：
   ```bash
   git clone https://github.com/yourusername/NexusLauncher.git
   ```

2. 打开项目：
   - 使用 Visual Studio 2022 或更高版本打开 `NexusLauncher.sln` 文件

3. 构建项目：
   - 选择 `Release` 配置
   - 点击 `Build` > `Build Solution`

4. 运行项目：
   - 点击 `Debug` > `Start Without Debugging`

## 使用方法

### 创建新实例

1. 点击 "实例" 选项卡
2. 点击 "新建实例" 按钮
3. 填写实例名称和选择 Minecraft 版本
4. 点击 "创建" 按钮

### 启动游戏

1. 在 "实例" 选项卡中选择要启动的实例
2. 点击 "启动" 按钮
3. 输入 Minecraft 账号信息（首次启动时）
4. 等待游戏启动

### 下载管理

1. 点击 "下载" 选项卡
2. 查看正在下载的任务
3. 可以暂停、继续或取消下载任务

### 主题切换

1. 点击 "设置" 选项卡
2. 在 "外观" 部分选择 "明亮" 或 "黑暗" 主题
3. 主题会立即应用

## 贡献指南

欢迎贡献代码！请按照以下步骤：

1. Fork 仓库
2. 创建特性分支：`git checkout -b feature/AmazingFeature`
3. 提交更改：`git commit -m 'Add some AmazingFeature'`
4. 推送到分支：`git push origin feature/AmazingFeature`
5. 打开 Pull Request

## 许可证

本项目使用 MIT 许可证，详见 [LICENCE](LICENCE) 文件。

## 联系方式

- **项目地址**：[https://github.com/yourusername/NexusLauncher](https://github.com/yourusername/NexusLauncher)
- **问题反馈**：[GitHub Issues](https://github.com/yourusername/NexusLauncher/issues)
- **邮箱**：xiaodeng369@yeah.net

---

**NexusLauncher** - 为 Minecraft 玩家打造的现代化启动器