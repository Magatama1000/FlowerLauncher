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

    private System.Threading.Timer? _fallbackTimer;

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

        // フック取りこぼし時の保険として、1秒間隔で低頻度補正を行う
        _fallbackTimer = new System.Threading.Timer(_ => SyncZOrder(), null,
            TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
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

        // 黒背景ウィンドウを対象ウィンドウの直後(すぐ下)のZオーダーに配置する
        User32.SetWindowPos(blackHwnd, _targetHwnd, 0, 0, 0, 0,
            Constants.SWP_NOMOVE | Constants.SWP_NOSIZE | Constants.SWP_NOACTIVATE | Constants.SWP_SHOWWINDOW);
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
