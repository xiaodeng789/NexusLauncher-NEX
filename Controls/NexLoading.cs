using System.Windows;
using System.Windows.Controls;

namespace NexusLauncher.Controls;

public class NexLoading : Control
{
    public static readonly DependencyProperty IsActiveProperty =
        DependencyProperty.Register(nameof(IsActive), typeof(bool), typeof(NexLoading), new PropertyMetadata(false));

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(NexLoading), new PropertyMetadata("加载中..."));

    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    static NexLoading()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(NexLoading), new FrameworkPropertyMetadata(typeof(NexLoading)));
    }
}
