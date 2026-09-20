using System.Drawing;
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

        _targetHwnd = hwnd;
        _originalStyle = User32.GetWindowLongPtr(hwnd, Constants.GWL_STYLE);

        User32.GetWindowRect(hwnd, out var originalRect);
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

        User32.SetWindowLongPtr(hwnd, Constants.GWL_STYLE, newStyle);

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

        User32.SetWindowPos(_targetHwnd, 0, x, y, clientSize.Width, clientSize.Height,
            Constants.SWP_NOZORDER | Constants.SWP_NOACTIVATE | Constants.SWP_FRAMECHANGED);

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
    public void Remove()
    {
        if (!_isApplied)
        {
            return;
        }

        _zOrderKeeper?.Dispose();
        _zOrderKeeper = null;

        _blackWindow?.Dispose();
        _blackWindow = null;

        if (_targetHwnd != 0)
        {
            User32.SetWindowLongPtr(_targetHwnd, Constants.GWL_STYLE, _originalStyle);
            User32.SetWindowPos(_targetHwnd, 0,
                _originalWindowRect.X, _originalWindowRect.Y,
                _originalWindowRect.Width, _originalWindowRect.Height,
                Constants.SWP_NOZORDER | Constants.SWP_NOACTIVATE | Constants.SWP_FRAMECHANGED);

            // DirectX9世代のゲームは、ウィンドウサイズをプログラム的に変更しても
            // 内部のバックバッファが追従せず、余白がグレーになることがある。
            // 最小化→復元を挟むことで再描画のきっかけを与える(既知の回避策)。
            //
            // ただし、一部のタイトルはフォーカス復帰時にデバイスを再初期化し、
            // その際デスクトップ解像度いっぱいに自己リサイズしてしまうことがある。
            // そのため、少し間を置いてから元のサイズを再度強制適用して上書きする。
            var hwndToRestore = _targetHwnd;
            var rectToRestore = _originalWindowRect;

            User32.ShowWindow(hwndToRestore, Constants.SW_MINIMIZE);
            User32.ShowWindow(hwndToRestore, Constants.SW_RESTORE);

            _restoreCorrectionTimer?.Dispose();
            _restoreCorrectionTimer = _scheduler.ScheduleDelayed(TimeSpan.FromMilliseconds(400), () =>
            {
                User32.SetWindowPos(hwndToRestore, 0,
                    rectToRestore.X, rectToRestore.Y,
                    rectToRestore.Width, rectToRestore.Height,
                    Constants.SWP_NOZORDER | Constants.SWP_NOACTIVATE | Constants.SWP_FRAMECHANGED);
            });
        }

        _isApplied = false;
        _targetHwnd = 0;
    }

    public void Dispose()
    {
        _restoreCorrectionTimer?.Dispose();
        Remove();
    }
}
