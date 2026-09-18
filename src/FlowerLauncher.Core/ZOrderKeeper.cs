using FlowerLauncher.Core.Native;

namespace FlowerLauncher.Core;

/// <summary>
/// 対象ウィンドウ(ゲーム)がアクティブ化・移動された際に、
/// 黒背景ウィンドウを対象ウィンドウの直後のZオーダーへ追従させる。
///
/// メイン: SetWinEventHook(EVENT_SYSTEM_FOREGROUND / EVENT_OBJECT_LOCATIONCHANGE)によるイベント駆動
/// 保険: 低頻度ポーリングを併走し、フック取りこぼし時に補正する
/// </summary>
public sealed class ZOrderKeeper : IDisposable
{
    private readonly nint _targetHwnd;
    private readonly Func<nint> _getBlackWindowHandle;

    private nint _foregroundHook;
    private nint _locationHook;

    // デリゲートはアンマネージド側から参照され続けるため、GCされないようフィールドで保持する
    private readonly User32.WinEventDelegate _callback;

    private System.Windows.Forms.Timer? _fallbackTimer;

    public ZOrderKeeper(nint targetHwnd, Func<nint> getBlackWindowHandle)
    {
        _targetHwnd = targetHwnd;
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

        var isForeground = User32.GetForegroundWindow() == _targetHwnd;

        if (isForeground)
        {
            // ゲームがフォアグラウンドの間は対象ウィンドウ・黒背景ともにTopMost化し、
            // タスクバーより前面に出す(タスクバーが黒背景の下から見えてしまう問題への対応)
            User32.SetWindowPos(_targetHwnd, Constants.HWND_TOPMOST, 0, 0, 0, 0,
                Constants.SWP_NOMOVE | Constants.SWP_NOSIZE | Constants.SWP_NOACTIVATE);
            User32.SetWindowPos(blackHwnd, _targetHwnd, 0, 0, 0, 0,
                Constants.SWP_NOMOVE | Constants.SWP_NOSIZE | Constants.SWP_NOACTIVATE | Constants.SWP_SHOWWINDOW);
        }
        else
        {
            // フォーカスが外れている間はTopMostを解除し、他アプリやタスクバー操作を妨げないよう
            // 黒背景を隠す(ゲームに戻った際に再度TopMost化・表示される)
            User32.SetWindowPos(_targetHwnd, Constants.HWND_NOTOPMOST, 0, 0, 0, 0,
                Constants.SWP_NOMOVE | Constants.SWP_NOSIZE | Constants.SWP_NOACTIVATE);
            User32.SetWindowPos(blackHwnd, 0, 0, 0, 0, 0,
                Constants.SWP_NOMOVE | Constants.SWP_NOSIZE | Constants.SWP_NOACTIVATE | Constants.SWP_HIDEWINDOW);
        }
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
    }
}
