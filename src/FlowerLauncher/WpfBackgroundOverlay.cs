using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using FlowerLauncher.Core;
using FlowerLauncher.Core.Native;

namespace FlowerLauncher;

/// <summary>
/// IBackgroundOverlay(黒背景ウィンドウ、方式B)のWPF実装。
/// フォーカスを奪わず(WS_EX_NOACTIVATE)、タスクバーにも表示されない(WS_EX_TOOLWINDOW)。
/// Zオーダーの管理(Topmost化・追従)はCore側のZOrderKeeperがWin32 API経由で行うため、
/// ここではWindowの生成・表示・位置変更のみを担当する。
/// </summary>
public sealed class WpfBackgroundOverlay : IBackgroundOverlay
{
    private readonly Window _window;
    private nint _handle;

    public nint Handle => _handle;

    public WpfBackgroundOverlay(System.Drawing.Rectangle bounds)
    {
        _window = new Window
        {
            WindowStyle = WindowStyle.None,
            AllowsTransparency = false,
            Background = Brushes.Black,
            ShowInTaskbar = false,
            ResizeMode = ResizeMode.NoResize,
            Left = bounds.Left,
            Top = bounds.Top,
            Width = bounds.Width,
            Height = bounds.Height,
            // ZオーダーはZOrderKeeper(Win32のSetWindowPos)側で制御するため、
            // WPFレベルのTopmostには頼らない
            Topmost = false,
        };

        _window.SourceInitialized += OnSourceInitialized;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _handle = new WindowInteropHelper(_window).Handle;

        var exStyle = User32.GetWindowLongPtr(_handle, Constants.GWL_EXSTYLE);
        exStyle |= Constants.WS_EX_NOACTIVATE | Constants.WS_EX_TOOLWINDOW;
        User32.SetWindowLongPtr(_handle, Constants.GWL_EXSTYLE, exStyle);
    }

    public void Show() => _window.Show();

    public void SetBounds(System.Drawing.Rectangle bounds)
    {
        _window.Left = bounds.Left;
        _window.Top = bounds.Top;
        _window.Width = bounds.Width;
        _window.Height = bounds.Height;
    }

    public void Dispose()
    {
        _window.SourceInitialized -= OnSourceInitialized;
        _window.Close();
    }
}
