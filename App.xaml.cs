using System.Windows;
using NexusLauncher.Core;

namespace NexusLauncher;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var config = NexConfig.Instance;
        ThemeManager.CurrentMode = config.ThemeMode;

        AppDomain.CurrentDomain.UnhandledException += (s, e) =>
        {
            MessageBox.Show($"发生未处理的异常:\n{e.ExceptionObject}", "NEX 错误",
                MessageBoxButton.OK, MessageBoxImage.Error);
        };

        DispatcherUnhandledException += (s, e) =>
        {
            MessageBox.Show($"发生未处理的异常:\n{e.Exception}", "NEX 错误",
                MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        };
    }
}
