using System.Drawing;
using System.Runtime.InteropServices;
using FlowerLauncher.Core.Native;
using Xunit;

namespace FlowerLauncher.Core.Tests;

public class WindowInteropTests
{
    [Fact]
    public void BorderlessApplyAndRemoveRestoreWindowStyle()
    {
        // 非表示のテストウィンドウを使い、実際の x86/x64 の user32.dll を通す。
        var bounds = new Rectangle(0, 0, 320, 240);
        var hwnd = CreateWindowExW(0, "STATIC", string.Empty, Constants.WS_CAPTION,
            bounds.X, bounds.Y, bounds.Width, bounds.Height, 0, 0, 0, 0);
        Assert.NotEqual(0, hwnd);

        try
        {
            var originalStyle = User32.GetWindowLong(hwnd, Constants.GWL_STYLE);
            Assert.NotEqual(0, originalStyle & Constants.WS_CAPTION);
            using var controller = new BorderlessController(
                _ => throw new InvalidOperationException("An overlay is not needed for equal sizes."),
                new UiScheduler(new SynchronizationContext()));

            controller.Apply(hwnd, bounds, bounds.Size, bounds.Size);
            var appliedStyle = User32.GetWindowLong(hwnd, Constants.GWL_STYLE);
            Assert.NotEqual(0, appliedStyle & Constants.WS_POPUP);
            Assert.Equal(0, appliedStyle & Constants.WS_CAPTION);

            controller.Remove(refreshGame: false);
            Assert.Equal(originalStyle, User32.GetWindowLong(hwnd, Constants.GWL_STYLE));
        }
        finally
        {
            DestroyWindow(hwnd);
        }
    }

    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern nint CreateWindowExW(uint exStyle, string className, string title, int style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyWindow(nint hwnd);
}
