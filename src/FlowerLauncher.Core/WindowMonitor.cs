using FlowerLauncher.Core.Native;

namespace FlowerLauncher.Core;

public class WindowModeChangedEventArgs(nint windowHandle, WindowMode oldMode, WindowMode newMode) : EventArgs
{
    public nint WindowHandle { get; } = windowHandle;
    public WindowMode OldMode { get; } = oldMode;
    public WindowMode NewMode { get; } = newMode;
}

/// <summary>
/// 対象プロセスのウィンドウを一定間隔でポーリングし、
/// 排他的フルスクリーン⇔ウィンドウモードの遷移を検知する。
///
/// 「ユーザーがゲーム内設定でウィンドウモードに切り替える」想定のため、
/// 監視は取りこぼしのない単純なポーリングで十分とし、
/// Zオーダー維持(SetWinEventHook)とは別クラスで扱う。
/// </summary>
public sealed class WindowMonitor : IDisposable
{
    private readonly int _processId;
    private readonly TimeSpan _pollInterval;
    private CancellationTokenSource? _cts;
    private Task? _pollingTask;

    private nint _windowHandle;
    private WindowMode _currentMode = WindowMode.Unknown;

    /// <summary>ウィンドウモードが変化した(または新規検出された)ときに発火する。</summary>
    public event EventHandler<WindowModeChangedEventArgs>? WindowModeChanged;

    /// <summary>監視中のウィンドウが見つからなくなった(プロセス終了等)ときに発火する。</summary>
    public event EventHandler? WindowLost;

    public WindowMonitor(int processId, TimeSpan? pollInterval = null)
    {
        _processId = processId;
        _pollInterval = pollInterval ?? TimeSpan.FromMilliseconds(150);
    }

    public nint CurrentWindowHandle => _windowHandle;
    public WindowMode CurrentMode => _currentMode;

    public void Start()
    {
        if (_pollingTask is not null)
        {
            return; // 既に開始済み
        }

        _cts = new CancellationTokenSource();
        _pollingTask = Task.Run(() => PollLoopAsync(_cts.Token));
    }

    public void Stop()
    {
        _cts?.Cancel();
        try
        {
            _pollingTask?.Wait();
        }
        catch (AggregateException)
        {
            // タスクキャンセルによる例外は無視
        }
        _pollingTask = null;
        _cts?.Dispose();
        _cts = null;
    }

    private async Task PollLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            Poll();
            try
            {
                await Task.Delay(_pollInterval, token);
            }
            catch (TaskCanceledException)
            {
                break;
            }
        }
    }

    private void Poll()
    {
        if (_windowHandle == 0)
        {
            _windowHandle = WindowFinder.FindMainWindow(_processId);
            if (_windowHandle == 0)
            {
                return; // まだウィンドウが出現していない
            }
        }

        var style = (int)User32.GetWindowLongPtr(_windowHandle, Constants.GWL_STYLE);

        // ウィンドウが破棄されている場合、GetWindowLongPtr は 0 を返すことが多い。
        // IsWindowVisible でも消失を確認する。
        if (style == 0 && !User32.IsWindowVisible(_windowHandle))
        {
            _windowHandle = 0;
            _currentMode = WindowMode.Unknown;
            WindowLost?.Invoke(this, EventArgs.Empty);
            return;
        }

        var newMode = WindowStyleClassifier.Classify(style);
        if (newMode != _currentMode)
        {
            var oldMode = _currentMode;
            _currentMode = newMode;
            WindowModeChanged?.Invoke(this, new WindowModeChangedEventArgs(_windowHandle, oldMode, newMode));
        }
    }

    public void Dispose()
    {
        Stop();
    }
}
