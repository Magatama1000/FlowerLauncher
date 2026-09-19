using FlowerLauncher.Core.Native;

namespace FlowerLauncher.Core;

/// <summary>
/// 対象ウィンドウ(ゲーム)がアクティブ化・移動された際に、
/// 黒背景ウィンドウを対象ウィンドウの直後のZオーダーへ追従させる。
///
/// メイン: SetWinEventHook(EVENT_SYSTEM_FOREGROUND / EVENT_OBJECT_LOCATIONCHANGE)によるイベント駆動
/// 保険: 低頻度ポーリングを併走し、フック取りこぼし時に補正する
///
/// 表示方針:
///   - ゲーム自身がフォアグラウンドの間、またはフォアグラウンドウィンドウが
///     ゲームのモニターと重なっていない間は、黒背景・ゲームともにTopMost化して
///     タスクバーより前面に維持する(黒枠を常に見せる)。
///   - フォアグラウンドウィンドウがゲームのモニターと重なる場合(=ユーザーが
///     同じモニター上の別ウィンドウを前面に出した場合)は、そのウィンドウを
///     隠さないようTopMostを解除する(黒背景自体は非表示にしない)。
/// </summary>
public sealed class ZOrderKeeper : IDisposable
{
    private readonly nint _targetHwnd;
    private readonly Func<nint> _getBlackWindowHandle;

    private nint _foregroundHook;
    private nint _locationHook;
    private nint _minimizeHook;

    // デリゲートはアンマネージド側から参照され続けるため、GCされないようフィールドで保持する
    private readonly User32.WinEventDelegate _callback;

    private System.Windows.Forms.Timer? _fallbackTimer;

    /// <summary>
    /// 対象ウィンドウが最小化された/復元されたときに発火する(true=最小化, false=復元)。
    /// 最小化はユーザーの明示的な操作(最小化ボタン・タスクバークリック・Win+D等)であり、
    /// フォーカス移動(Alt+Tab等)より頻度がはるかに低く安定して検知できる。
    /// </summary>
    public event EventHandler<bool>? MinimizedStateChanged;

    /// <summary>
    /// ゲームが表示されているディスプレイの範囲。稼働中にディスプレイが切り替わった場合、
    /// BorderlessController側から更新する。
    /// </summary>
    public Rectangle DisplayBounds { get; set; }

    public ZOrderKeeper(nint targetHwnd, Rectangle displayBounds, Func<nint> getBlackWindowHandle)
    {
        _targetHwnd = targetHwnd;
        DisplayBounds = displayBounds;
        _getBlackWindowHandle = getBlackWindowHandle;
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

        // フック取りこぼし時の保険として、1秒間隔で低頻度補正を行う。
        // System.Windows.Forms.Timer は Tick イベントがUIスレッドのメッセージループ経由で
        // 発火するため、Form操作を安全に行える(System.Threading.Timerだとスレッドプール上で
        // 実行されクロススレッド例外の原因になる)。
        _fallbackTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _fallbackTimer.Tick += (_, _) => SyncZOrder();
        _fallbackTimer.Start();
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

        var foregroundHwnd = User32.GetForegroundWindow();
        var isGameForeground = foregroundHwnd == _targetHwnd;
        var shouldYield = !isGameForeground && ForegroundOverlapsGameMonitor(foregroundHwnd);

        if (!shouldYield)
        {
            // ゲーム自身がフォアグラウンド、またはフォアグラウンドウィンドウが
            // ゲームのモニターと重なっていない(=別モニターの操作)場合は、
            // 黒枠を維持したままTopMost化してタスクバーより前面に出す
            User32.SetWindowPos(_targetHwnd, Constants.HWND_TOPMOST, 0, 0, 0, 0,
                Constants.SWP_NOMOVE | Constants.SWP_NOSIZE | Constants.SWP_NOACTIVATE);
            User32.SetWindowPos(blackHwnd, _targetHwnd, 0, 0, 0, 0,
                Constants.SWP_NOMOVE | Constants.SWP_NOSIZE | Constants.SWP_NOACTIVATE | Constants.SWP_SHOWWINDOW);
        }
        else
        {
            // ゲームと同じモニター上に別ウィンドウ(Alt+Tab先、スタートメニュー、
            // タスクバー等)が前面に出された場合は、それらの操作を妨げないよう
            // TopMostを解除し、黒背景は非表示にする。
            //
            // 注1: hWndInsertAfter に 0 を渡すと HWND_TOP (Zオーダー最上位)を意味してしまうため、
            // 以前はこの分岐で黒背景を誤って最前面に出してしまっていた(修正済み)。
            //
            // 注2: HWND_NOTOPMOST はTopMost属性を外すだけでなく、「非TopMostウィンドウの中で
            // 最前面に持ってくる」という副作用がある(Win32の仕様)。そのため1回のSetWindowPos
            // 呼び出しだけでは、道を譲ったつもりのゲームが逆に新しいフォアグラウンドウィンドウより
            // 前面に出てしまう。これを避けるため、TopMost解除の直後にもう一度SetWindowPosを呼び、
            // フォアグラウンドウィンドウの"すぐ後ろ"へ明示的に挿入する。
            User32.SetWindowPos(_targetHwnd, Constants.HWND_NOTOPMOST, 0, 0, 0, 0,
                Constants.SWP_NOMOVE | Constants.SWP_NOSIZE | Constants.SWP_NOACTIVATE);
            User32.SetWindowPos(_targetHwnd, foregroundHwnd, 0, 0, 0, 0,
                Constants.SWP_NOMOVE | Constants.SWP_NOSIZE | Constants.SWP_NOACTIVATE);

            User32.SetWindowPos(blackHwnd, 0, 0, 0, 0, 0,
                Constants.SWP_NOMOVE | Constants.SWP_NOSIZE | Constants.SWP_NOACTIVATE | Constants.SWP_HIDEWINDOW);
        }
    }

    /// <summary>
    /// フォアグラウンドウィンドウがゲームの表示されているモニターの範囲と重なっているかを判定する。
    /// </summary>
    private bool ForegroundOverlapsGameMonitor(nint foregroundHwnd)
    {
        if (foregroundHwnd == 0 || DisplayBounds.IsEmpty)
        {
            return false;
        }

        if (!User32.GetWindowRect(foregroundHwnd, out var rect))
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
