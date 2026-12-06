using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using FlowerLauncher.Core.Native;

namespace FlowerLauncher.Core;

/// <summary>
/// 対象ウィンドウのボーダーレス化/解除を統括する。
///
/// ボーダーレス化(Apply):
///   1. WS_CAPTION/WS_BORDER等を除去してWS_POPUP化(タイトルバー・枠を除去)
///   2. ディスプレイ解像度とクライアント領域が異なる場合、中央配置+黒背景ウィンドウ表示
///      同じ場合は黒背景ウィンドウなしでWS_POPUP化のみ
///   3. ZOrderKeeperで黒背景ウィンドウのZオーダーを対象ウィンドウに追従させる
///
/// 解除(Remove): 元のウィンドウスタイルに戻し、黒背景ウィンドウを破棄する。
///
/// 黒背景ウィンドウの実体(WPFのWindow等)はUIフレームワーク依存のため、
/// IBackgroundOverlayのファクトリをUI層から注入してもらう形にしている。
/// </summary>
public sealed class BorderlessController : IDisposable
{
    private readonly Func<Rectangle, IBackgroundOverlay> _overlayFactory;
    private readonly UiScheduler _scheduler;

    private nint _targetHwnd;
    private nint _originalStyle;
    private bool _originalTopMost;
    private Rectangle _originalWindowRect;
    private bool _isApplied;

    private IBackgroundOverlay? _blackWindow;
    private ZOrderKeeper? _zOrderKeeper;
    private IDisposable? _restoreCorrectionTimer;

    /// <summary>対象ウィンドウが最小化/復元されたときに発火する(true=最小化, false=復元)。</summary>
    public event EventHandler<bool>? MinimizedStateChanged;

    public BorderlessController(Func<Rectangle, IBackgroundOverlay> overlayFactory, UiScheduler scheduler)
    {
        _overlayFactory = overlayFactory;
        _scheduler = scheduler;
    }

    /// <summary>
    /// ボーダーレス化を適用する。
    /// </summary>
    /// <param name="hwnd">対象ウィンドウのハンドル。</param>
    /// <param name="displayBounds">対象ディスプレイの表示領域(黒背景ウィンドウのサイズ)。</param>
    /// <param name="clientSize">ボーダーレス化前のクライアント領域サイズ(引き伸ばしせず表示するサイズ)。</param>
    /// <param name="targetResolutionSize">選定されたディスプレイ解像度のサイズ。</param>
    public void Apply(nint hwnd, Rectangle displayBounds, Size clientSize, Size targetResolutionSize)
    {
        if (_isApplied && _targetHwnd == hwnd)
        {
            // 既に適用中の場合は位置・黒背景の状態のみ更新する
            UpdateLayout(displayBounds, clientSize, targetResolutionSize);
            return;
        }

        // 前回の解除が途中で失敗していた場合も、元のスタイルと位置を保持して再試行する。
        Remove(refreshGame: false);
        _restoreCorrectionTimer?.Dispose();
        _restoreCorrectionTimer = null;

        var originalStyle = GetWindowStyle(hwnd, Constants.GWL_STYLE);
        var originalTopMost = IsTopMost(hwnd);
        if (!User32.GetWindowRect(hwnd, out var originalRect))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        _targetHwnd = hwnd;
        _originalStyle = originalStyle;
        _originalTopMost = originalTopMost;
        _originalWindowRect = new Rectangle(
            originalRect.Left, originalRect.Top, originalRect.Width, originalRect.Height);

        var newStyle = (_originalStyle
            & ~Constants.WS_CAPTION
            & ~Constants.WS_BORDER
            & ~Constants.WS_THICKFRAME
            & ~Constants.WS_SYSMENU
            & ~Constants.WS_MINIMIZEBOX
            & ~Constants.WS_MAXIMIZEBOX)
            | Constants.WS_POPUP;

        SetWindowStyle(hwnd, newStyle);

        UpdateLayout(displayBounds, clientSize, targetResolutionSize);

        _zOrderKeeper = new ZOrderKeeper(_targetHwnd, displayBounds, () => _blackWindow?.Handle ?? 0, _scheduler);
        _zOrderKeeper.MinimizedStateChanged += (s, isMinimized) => MinimizedStateChanged?.Invoke(this, isMinimized);
        _zOrderKeeper.Start();

        _isApplied = true;
    }

    /// <summary>
    /// 中央配置・黒背景ウィンドウの表示/非表示を、現在の解像度に合わせて更新する。
    /// モード切替時(起動後のウィンドウ⇔ボーダーレス切替)にも利用する。
    /// </summary>
    private void UpdateLayout(Rectangle displayBounds, Size clientSize, Size targetResolutionSize)
    {
        if (_zOrderKeeper is not null)
        {
            _zOrderKeeper.DisplayBounds = displayBounds;
        }

        var x = displayBounds.Left + (targetResolutionSize.Width - clientSize.Width) / 2;
        var y = displayBounds.Top + (targetResolutionSize.Height - clientSize.Height) / 2;

        SetWindowBounds(_targetHwnd, new Rectangle(x, y, clientSize.Width, clientSize.Height));

        var needsBlackBackground = targetResolutionSize != clientSize;

        if (needsBlackBackground)
        {
            if (_blackWindow is null)
            {
                _blackWindow = _overlayFactory(displayBounds);
                _blackWindow.Show();
            }
            else
            {
                _blackWindow.SetBounds(displayBounds);
            }
        }
        else
        {
            _blackWindow?.Dispose();
            _blackWindow = null;
        }
    }

    /// <summary>
    /// ボーダーレス化を解除し、元のウィンドウスタイルに戻す。
    /// </summary>
    public void Remove() => Remove(refreshGame: true);

    internal void Remove(bool refreshGame)
    {
        var wasApplied = _isApplied;
        _isApplied = false;
        try
        {
            try
            {
                _zOrderKeeper?.Dispose();
                _zOrderKeeper = null;
            }
            finally
            {
                _blackWindow?.Dispose();
                _blackWindow = null;
            }
        }
        finally
        {
            RestoreWindow(refreshGame && wasApplied);
        }
    }

    private void RestoreWindow(bool refreshGame)
    {
        var hwnd = _targetHwnd;
        if (hwnd == 0 || !User32.IsWindow(hwnd))
        {
            _targetHwnd = 0;
            return;
        }
        if (User32.IsHungAppWindow(hwnd))
        {
            throw new InvalidOperationException("ゲームが応答していないためウィンドウを復元できません。");
        }

        var rect = _originalWindowRect;
        SetWindowStyle(hwnd, _originalStyle);
        if (IsTopMost(hwnd) == _originalTopMost)
        {
            SetWindowBounds(hwnd, rect);
        }
        else
        {
            var order = _originalTopMost ? Constants.HWND_TOPMOST : Constants.HWND_NOTOPMOST;
            if (!User32.SetWindowPos(hwnd, order, rect.X, rect.Y, rect.Width, rect.Height,
                Constants.SWP_NOACTIVATE | Constants.SWP_FRAMECHANGED))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }
        }
        _targetHwnd = 0;

        if (refreshGame)
        {
            // DirectX9世代のゲームは、ウィンドウサイズをプログラム的に変更しても
            // 内部のバックバッファが追従せず、余白がグレーになることがある。
            // 最小化→復元を挟むことで再描画のきっかけを与える(既知の回避策)。
            //
            // ただし、一部のタイトルはフォーカス復帰時にデバイスを再初期化し、
            // その際デスクトップ解像度いっぱいに自己リサイズしてしまうことがある。
            // そのため、少し間を置いてから元のサイズを再度強制適用して上書きする。
            User32.ShowWindow(hwnd, Constants.SW_MINIMIZE);
            User32.ShowWindow(hwnd, Constants.SW_RESTORE);

            _restoreCorrectionTimer?.Dispose();
            _restoreCorrectionTimer = _scheduler.ScheduleDelayed(TimeSpan.FromMilliseconds(400), () =>
            {
                if (User32.IsWindow(hwnd) && !User32.IsHungAppWindow(hwnd) &&
                    !User32.SetWindowPos(hwnd, 0, rect.X, rect.Y, rect.Width, rect.Height,
                        Constants.SWP_NOZORDER | Constants.SWP_NOACTIVATE | Constants.SWP_FRAMECHANGED))
                {
                    AppLogger.LogError("復元後のウィンドウ位置の補正に失敗しました",
                        new Win32Exception(Marshal.GetLastPInvokeError()));
                }
            });
        }
    }

    private static bool IsTopMost(nint hwnd) =>
        (GetWindowStyle(hwnd, Constants.GWL_EXSTYLE) & Constants.WS_EX_TOPMOST) != 0;

    private static nint GetWindowStyle(nint hwnd, int index)
    {
        var style = User32.GetWindowLongPtr(hwnd, index);
        var error = Marshal.GetLastPInvokeError();
        if (style == 0 && error != 0)
        {
            throw new Win32Exception(error);
        }
        return style;
    }

    private static void SetWindowStyle(nint hwnd, nint style)
    {
        var previousStyle = User32.SetWindowLongPtr(hwnd, Constants.GWL_STYLE, style);
        var error = Marshal.GetLastPInvokeError();
        if (previousStyle == 0 && error != 0)
        {
            throw new Win32Exception(error);
        }
    }

    private static void SetWindowBounds(nint hwnd, Rectangle rect)
    {
        if (!User32.SetWindowPos(hwnd, 0, rect.X, rect.Y, rect.Width, rect.Height,
            Constants.SWP_NOZORDER | Constants.SWP_NOACTIVATE | Constants.SWP_FRAMECHANGED))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
    }

    public void Dispose()
    {
        _restoreCorrectionTimer?.Dispose();
        _restoreCorrectionTimer = null;
        Remove(refreshGame: false);
    }
}
