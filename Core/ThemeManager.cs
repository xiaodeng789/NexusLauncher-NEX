using System.IO;
using System.Windows;
using System.Windows.Media;

namespace NexusLauncher.Core;

public static class ThemeManager
{
    private static ThemeMode _currentMode = ThemeMode.Dark;

    public static ThemeMode CurrentMode
    {
        get => _currentMode;
        set
        {
            _currentMode = value;
            ApplyTheme(value);
        }
    }

    public static void ApplyTheme(ThemeMode mode)
    {
        try
        {
            var dict = new ResourceDictionary();
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;

            string themePath;
            switch (mode)
            {
                case ThemeMode.Dark:
                    themePath = Path.Combine(baseDir, "Themes", "DarkTheme.xaml");
                    break;
                case ThemeMode.Light:
                    themePath = Path.Combine(baseDir, "Themes", "LightTheme.xaml");
                    break;
                case ThemeMode.FollowSystem:
                    var isDark = SystemParameters.HighContrast;
                    themePath = Path.Combine(baseDir, "Themes", isDark ? "DarkTheme.xaml" : "LightTheme.xaml");
                    break;
                default:
                    themePath = Path.Combine(baseDir, "Themes", "DarkTheme.xaml");
                    break;
            }

            if (File.Exists(themePath))
            {
                dict.Source = new Uri(themePath);
            }
            else
            {
                // 如果文件不存在，使用相对路径（设计时支持）
                dict.Source = new Uri($"pack://application:,,,/Themes/{Path.GetFileName(themePath)}");
            }

            var existing = Application.Current.Resources.MergedDictionaries
                .FirstOrDefault(d => d.Source?.OriginalString?.Contains("Theme") == true);
            if (existing != null)
                Application.Current.Resources.MergedDictionaries.Remove(existing);

            Application.Current.Resources.MergedDictionaries.Add(dict);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"应用主题失败: {ex.Message}");
        }
    }

    public static Color GetAccentColor()
    {
        return (Color)(Application.Current.FindResource("AccentColor") ?? Colors.DeepSkyBlue);
    }

    public static SolidColorBrush GetAccentBrush()
    {
        return (SolidColorBrush)(Application.Current.FindResource("AccentBrush") ?? new SolidColorBrush(Colors.DeepSkyBlue));
    }
}
