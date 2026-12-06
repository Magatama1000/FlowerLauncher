using System.Drawing;
using System.Runtime.InteropServices;
using FlowerLauncher.Core.Native;

namespace FlowerLauncher.Core;

/// <summary>
/// 対象ウィンドウ(ゲーム)がアクティブ化・移動・最小化された際に、
/// 黒背景ウィンドウを追従させ、最小化検知イベントを発火する。
///
/// メイン: SetWinEventHook(EVENT_SYSTEM_FOREGROUND / EVENT_OBJECT_LOCATIONCHANGE /
///         EVENT_SYSTEM_MINIMIZESTART〜MINIMIZEEND)によるイベント駆動
/// 保険: 低頻度ポーリングを併走し、フック取りこぼし時に補正する(UiScheduler経由、UI非依存)
///
/// 表示方針:
///   - ゲーム自身がフォアグラウンドの間、またはフォアグラウンドウィンドウが
///     ゲームのモニターと重なっていない間は、黒背景・ゲームともにTopMost化して
///     タスクバーより前面に維持する(黒枠を常に見せる)。
///   - フォアグラウンドウィンドウがゲームのモニターと重なる場合(=ユーザーが
///     同じモニター上の別ウィンドウを前面に出した場合)は、そのウィンドウを
///     隠さないようTopMostを解除し、黒背景は非表示にする。
/// </summary>
public sealed class ZOrderKeeper : IDisposable
{
    private readonly nint _targetHwnd;
    private readonly Func<nint> _getBlackWindowHandle;
    private readonly UiScheduler _scheduler;

    private nint _foregroundHook;
    private nint _locationHook;
    private nint _minimizeHook;

    // デリゲートはアンマネージド側から参照され続けるため、GCされないようフィールドで保持する
    private readonly User32.WinEventDelegate _callback;

    private IDisposable? _fallbackTimer;

    /// <summary>
    /// ゲームが表示されているディスプレイの範囲。稼働中にディスプレイが切り替わった場合、
    /// BorderlessController側から更新する。
    /// </summary>
    public Rectangle DisplayBounds { get; set; }

    /// <summary>対象ウィンドウが最小化された/復元されたときに発火する(true=最小化, false=復元)。</summary>
    public event EventHandler<bool>? MinimizedStateChanged;

    public ZOrderKeeper(nint targetHwnd, Rectangle displayBounds, Func<nint> getBlackWindowHandle, UiScheduler scheduler)
    {
        _targetHwnd = targetHwnd;
        DisplayBounds = displayBounds;
        _getBlackWindowHandle = getBlackWindowHandle;
        _scheduler = scheduler;
        _callback = OnWinEvent;
    }

    public void Start()
    {
        _foregroundHook = User32.SetWinEventHook(
            Constants.EVENT_SYSTEM_FOREGROUND, Constants.EVENT_SYSTEM_FOREGROUND,
            0, _callback, 0, 0, Constants.WINEVENT_OUTOFCONTEXT);

        _locationHook = User32.SetWinEventHook(
            Constants.EVENT_OBJECT_LOCATIONCHANGE, Constants.EVENT_OBJECT_LOCATIONCHANGE,
            0, _callback, 0, 0, Constants.WINEVENT_OUTOFCONTEXT);

        // EVENT_SYSTEM_MINIMIZESTART(0x16)〜MINIMIZEEND(0x17)は連続した値なので1回のフックで両方拾える
        _minimizeHook = User32.SetWinEventHook(
            Constants.EVENT_SYSTEM_MINIMIZESTART, Constants.EVENT_SYSTEM_MINIMIZEEND,
            0, _callback, 0, 0, Constants.WINEVENT_OUTOFCONTEXT);

        // フック取りこぼし時の保険として、1秒間隔で低頻度補正を行う
        _fallbackTimer = _scheduler.StartRepeating(TimeSpan.FromSeconds(1), SyncZOrder);

        // 起動直後はゲームが既にフォアグラウンドのため、新規のフォアグラウンドイベントが
        // 発火せず、最初の同期(黒背景のTopMost化等)が最大1秒近く遅れることがあった
        // (タスクバーが一時的に消えない不具合の原因)。ここで一度明示的に同期しておく。
        SyncZOrder();
    }

    private void OnWinEvent(
        nint hWinEventHook, uint eventType, nint hwnd,
        int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        // 最小化/復元イベントは対象ウィンドウ自身のものだけに反応する
        if (eventType is Constants.EVENT_SYSTEM_MINIMIZESTART or Constants.EVENT_SYSTEM_MINIMIZEEND)
        {
            if (hwnd == _targetHwnd)
            {
                MinimizedStateChanged?.Invoke(this, eventType == Constants.EVENT_SYSTEM_MINIMIZESTART);
                SyncZOrder();
            }
            return;
        }

        // 対象ウィンドウ、または対象ウィンドウに関係するイベントのみ処理する。
        // LOCATIONCHANGEは対象ウィンドウ自身のものだけに絞る(他ウィンドウの移動で毎回反応しないように)。
        if (hwnd != _targetHwnd && eventType == Constants.EVENT_OBJECT_LOCATIONCHANGE)
        {
            return;
        }

        SyncZOrder();
    }

    private void SyncZOrder()
    {
        if (_fallbackTimer is null)
        {
            return; // 解除後に、既にUIスレッドへ送信済みの補正が実行された場合
        }

        var blackHwnd = _getBlackWindowHandle();
        if (blackHwnd == 0 || _targetHwnd == 0)
        {
            return;
        }

        if (User32.IsIconic(_targetHwnd))
        {
            // 対象ウィンドウが最小化されている間は黒背景も隠す
            User32.SetWindowPos(blackHwnd, 0, 0, 0, 0, 0,
                Constants.SWP_NOMOVE | Constants.SWP_NOSIZE | Constants.SWP_NOACTIVATE | Constants.SWP_HIDEWINDOW);
            return;
        }

        if (User32.IsHungAppWindow(_targetHwnd))
        {
            // SetWindowPos等は対象ウィンドウへ同期的にメッセージを送るため、
            // 応答なし状態の間に呼び出すとUIスレッドがブロックされてしまう。
            // そのため応答なしの間は対象ウィンドウに一切触れず、現状維持のまま
            // 次回の同期(フック再発火 or 保険タイマー)を待つ。
            return;
        }

        var foregroundHwnd = User32.GetForegroundWindow();
        var isGameForeground = foregroundHwnd == _targetHwnd;
        var shouldYield = !isGameForeground && ForegroundOverlapsGameMonitor(foregroundHwnd);

        if (!shouldYield)
        {
            ApplyTopmostState(blackHwnd);
        }
        else
        {
            // ゲームと同じモニター上に別ウィンドウ(Alt+Tab先、スタートメニュー、
            // タスクバー等)が前面に出された場合は、それらの操作を妨げないよう
            // TopMostを解除し、黒背景は非表示にする。
            //
            // 注: HWND_NOTOPMOST はTopMost属性を外すだけでなく、「非TopMostウィンドウの中で
            // 最前面に持ってくる」という副作用がある(Win32の仕様)。そのため1回のSetWindowPos
            // 呼び出しだけでは、道を譲ったつもりのゲームが逆に新しいフォアグラウンドウィンドウより
            // 前面に出てしまう。これを避けるため、TopMost解除の直後にもう一度SetWindowPosを呼び、
            // フォアグラウンドウィンドウの"すぐ後ろ"へ明示的に挿入する。
            User32.SetWindowPos(_targetHwnd, Constants.HWND_NOTOPMOST, 0, 0, 0, 0,
                Constants.SWP_NOMOVE | Constants.SWP_NOSIZE | Constants.SWP_NOACTIVATE);

            var inserted = User32.SetWindowPos(_targetHwnd, foregroundHwnd, 0, 0, 0, 0,
                Constants.SWP_NOMOVE | Constants.SWP_NOSIZE | Constants.SWP_NOACTIVATE);

            if (!inserted)
            {
                // フォアグラウンドウィンドウが管理者権限(より高い整合性レベル)で動作している場合、
                // UIPI(User Interface Privilege Isolation)により、通常権限のこちらのプロセスから
                // そのウィンドウを基準にしたZオーダー操作(直後への挿入)が拒否されることがある。
                // その場合は特定のウィンドウを基準にしないHWND_BOTTOMへ送ることで、
                // UIPIの制限を受けずに同様の結果(最前面から退く)を得る。
                User32.SetWindowPos(_targetHwnd, Constants.HWND_BOTTOM, 0, 0, 0, 0,
                    Constants.SWP_NOMOVE | Constants.SWP_NOSIZE | Constants.SWP_NOACTIVATE);
            }

            User32.SetWindowPos(blackHwnd, 0, 0, 0, 0, 0,
                Constants.SWP_NOMOVE | Constants.SWP_NOSIZE | Constants.SWP_NOACTIVATE | Constants.SWP_HIDEWINDOW);
        }
    }

    /// <summary>
    /// 黒枠を維持したまま対象ウィンドウ・黒背景をTopMost化してタスクバーより前面に出す。
    /// </summary>
    private void ApplyTopmostState(nint blackHwnd)
    {
        User32.SetWindowPos(_targetHwnd, Constants.HWND_TOPMOST, 0, 0, 0, 0,
            Constants.SWP_NOMOVE | Constants.SWP_NOSIZE | Constants.SWP_NOACTIVATE);
        User32.SetWindowPos(blackHwnd, _targetHwnd, 0, 0, 0, 0,
            Constants.SWP_NOMOVE | Constants.SWP_NOSIZE | Constants.SWP_NOACTIVATE | Constants.SWP_SHOWWINDOW);
    }

    private bool ForegroundOverlapsGameMonitor(nint foregroundHwnd)
    {
        if (foregroundHwnd == 0 || DisplayBounds.IsEmpty)
        {
            return false;
        }

        // DwmGetWindowAttribute(DWMWA_EXTENDED_FRAME_BOUNDS)は、最大化ウィンドウ等で
        // 生じる不可視のリサイズ境界を含まない実際の可視範囲を返す。GetWindowRectだと
        // この不可視境界分だけ隣接モニターにはみ出し、誤って重なり判定してしまうことがある。
        // 失敗した場合(古いOS等)はGetWindowRectにフォールバックする。
        RECT rect;
        var hr = User32.DwmGetWindowAttribute(
            foregroundHwnd, User32.DWMWA_EXTENDED_FRAME_BOUNDS, out rect, Marshal.SizeOf<RECT>());

        if (hr != 0 && !User32.GetWindowRect(foregroundHwnd, out rect))
        {
            return false;
        }

        var foregroundRect = new Rectangle(rect.Left, rect.Top, rect.Width, rect.Height);
        return foregroundRect.IntersectsWith(DisplayBounds);
    }

    public void Dispose()
    {
        _fallbackTimer?.Dispose();
        _fallbackTimer = null;

        if (_foregroundHook != 0)
        {
            User32.UnhookWinEvent(_foregroundHook);
            _foregroundHook = 0;
        }

        if (_locationHook != 0)
        {
            User32.UnhookWinEvent(_locationHook);
            _locationHook = 0;
        }

        if (_minimizeHook != 0)
        {
            User32.UnhookWinEvent(_minimizeHook);
            _minimizeHook = 0;
        }
    }
}
