using System.Windows;

namespace NexusLauncher.Core;

public enum PageType
{
    Home,
    Download,
    DownloadManager,
    Instances,
    Setup,
    About
}

public enum HintType
{
    Info,
    Success,
    Warning,
    Error
}

public enum LoginType
{
    Offline = 0,
    Microsoft = 1,
    AuthlibInjector = 2
}

public enum DownloadSource
{
    BMCLAPI,
    Official,
    MCBBS
}

public enum InstanceIsolationMode
{
    Disabled,
    ModOnly,
    All
}

public enum ThemeMode
{
    Light,
    Dark,
    FollowSystem
}
