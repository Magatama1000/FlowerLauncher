using FlowerLauncher.Core.Native;

namespace FlowerLauncher.Core;

/// <summary>
/// 指定プロセスIDに属するトップレベルウィンドウを探す。
/// Process.MainWindowHandle は起動直後に取得できないことがあるため、
/// EnumWindows による直接探索をフォールバックとして提供する。
/// </summary>
public static class WindowFinder
{
    /// <summary>
    /// 指定PIDに属する、可視のトップレベルウィンドウのハンドルを探す。
    /// 見つからない場合は IntPtr.Zero (nint 0) を返す。
    /// </summary>
    public static nint FindMainWindow(int processId)
    {
        nint found = 0;

        User32.EnumWindows((hWnd, _) =>
        {
            User32.GetWindowThreadProcessId(hWnd, out var pid);
            if (pid != processId)
            {
                return true; // 列挙継続
            }

            if (!User32.IsWindowVisible(hWnd))
            {
                return true; // 不可視ウィンドウはスキップして継続
            }

            found = hWnd;
            return false; // 発見したので列挙終了
        }, 0);

        return found;
    }
}
