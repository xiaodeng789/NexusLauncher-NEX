using System.Windows;
using System.Windows.Input;
using NexusLauncher.Core;
using NexusLauncher.ViewModels;
using NexusLauncher.Views;

namespace NexusLauncher;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel();
        DataContext = _viewModel;
        _viewModel.CurrentPage = PageType.Home;
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }

    private void BtnMinimize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void BtnClose_Click(object sender, RoutedEventArgs e)
    {
        NexConfig.Instance.WindowWidth = Width;
        NexConfig.Instance.WindowHeight = Height;
        NexConfig.Instance.WindowLeft = Left;
        NexConfig.Instance.WindowTop = Top;
        NexConfig.Instance.Save();
        Close();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        var config = NexConfig.Instance;
        if (config.WindowLeft > 0 && config.WindowTop > 0)
        {
            Left = config.WindowLeft;
            Top = config.WindowTop;
        }
        if (config.WindowWidth >= MinWidth)
            Width = config.WindowWidth;
        if (config.WindowHeight >= MinHeight)
            Height = config.WindowHeight;
    }
}
