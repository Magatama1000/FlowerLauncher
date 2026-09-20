using System.Drawing;
using System.Diagnostics;
using FlowerLauncher.Core.Models;
using FlowerLauncher.Core.Native;

namespace FlowerLauncher.Core;

/// <summary>
/// 「exe起動 → ウィンドウモード検知 → 解像度選定・変更 → ボーダーレス化」までの
/// 一連の流れを統括する。MainForm(UI)から利用する想定。
/// </summary>
public sealed class LaunchOrchestrator : IDisposable
{
    private readonly DisplayManager _displayManager = new();
    private readonly BorderlessController _borderlessController;
    private readonly UiScheduler _scheduler;

    /// <param name="overlayFactory">
    /// 黒背景ウィンドウ(IBackgroundOverlay)の生成方法。UIフレームワークに応じてUI層から渡す。
    /// </param>
    public LaunchOrchestrator(Func<Rectangle, IBackgroundOverlay> overlayFactory)
    {
        _scheduler = new UiScheduler(_uiContext);
        _borderlessController = new BorderlessController(overlayFactory, _scheduler);

        // 最小化はユーザーの明示的な操作であり、フォーカス移動より安定して検知できるため、
        // 検知したら自動的に一時的なデスクトップ解像度への復元/ゲーム解像度への復帰を行う。
        _borderlessController.MinimizedStateChanged += OnMinimizedStateChanged;
    }

    // Window生成やSetWinEventHookはUIスレッド(メッセージループを持つスレッド)で行う必要があるため、
    // LaunchOrchestratorはUIスレッドで生成される前提でSynchronizationContextを保持する。
    private readonly SynchronizationContext _uiContext =
        SynchronizationContext.Current ?? throw new InvalidOperationException(
            "LaunchOrchestrator はUIスレッド(SynchronizationContextが存在するスレッド)で生成してください。");

    private Process? _process;
    private WindowMonitor? _windowMonitor;
    private DisplayInfo? _display;
    private string? _originalDeviceName;
    private Size _lastClientSize;
    private Size? _originalClientSize;
    private bool _resolutionChanged;

    // 初回のウィンドウモード検知・適用が完了したかどうか。
    // 一度適用した後は、こちらがWS_POPUP化した結果をWindowMonitorが
    // 「排他的フルスクリーンに戻った」と誤検知してしまうため、監視を止めて
    // 以降はUIからの明示的なモード切替(SwitchMode)でのみ状態を変更する。
    private nint _targetHwnd;
    private bool _hasAppliedOnce;

    private CancellationTokenSource? _transitionDelayCts;
    private IDisposable? _positionCorrectionTimer;

    // 「一時的にデスクトップ解像度へ戻す」がオン(ゲーム最小化+解像度復元中)かどうか
    private bool _isTemporarilyRestoredToDesktop;

    /// <summary>「一時的にデスクトップ解像度へ戻す」が現在有効かどうか。</summary>
    public bool IsTemporarilyRestoredToDesktop => _isTemporarilyRestoredToDesktop;

    /// <summary>IsTemporarilyRestoredToDesktopが変化したときに発火する(UIのボタン表示切替用)。</summary>
    public event EventHandler<bool>? TemporaryDesktopStateChanged;

    private void SetTemporarilyRestored(bool value)
    {
        if (_isTemporarilyRestoredToDesktop == value)
        {
            return;
        }
        _isTemporarilyRestoredToDesktop = value;
        TemporaryDesktopStateChanged?.Invoke(this, value);
    }

    /// <summary>
    /// ウィンドウモード検知から実際の処理実行までの待機時間。
    /// 古いタイトルとの互換性のため、検知直後ではなく少し間を置いて実行する。
    /// 待機中に別の状態変化が起きた場合はキャンセルされる。
    /// </summary>
    public TimeSpan TransitionDelay { get; set; } = TimeSpan.FromSeconds(5);

    public LaunchMode CurrentMode { get; private set; }
    public bool IsRunning => _process is { HasExited: false };

    /// <summary>状態変化をUIへ伝えるための簡易通知(ステータス表示用)。</summary>
    public event EventHandler<string>? StatusChanged;

    /// <summary>対象プロセスが終了したときに発火する。</summary>
    public event EventHandler? ProcessExited;

    public void Launch(string exePath, LaunchMode mode, DisplayInfo? display)
    {
        if (IsRunning)
        {
            throw new InvalidOperationException("既に起動中です。");
        }

        CurrentMode = mode;
        // 起動時のモードに関わらず、選択されたディスプレイは常に保持しておく。
        // (ウィンドウで起動 → 後からボーダーレスへ切替、というケースに対応するため)
        _display = display;

        _process = Process.Start(new ProcessStartInfo(exePath)
        {
            UseShellExecute = true,
            WorkingDirectory = Path.GetDirectoryName(exePath) ?? string.Empty,
        }) ?? throw new InvalidOperationException("プロセスの起動に失敗しました。");

        _process.EnableRaisingEvents = true;
        _process.Exited += OnProcessExited;

        Report("起動しました。ウィンドウモードへの切替を待機しています...");

        _windowMonitor = new WindowMonitor(_process.Id);
        _windowMonitor.WindowModeChanged += OnWindowModeChanged;
        _windowMonitor.WindowLost += (_, _) => _uiContext.Post(_ => Report("対象ウィンドウが見つかりません。"), null);
        _windowMonitor.Start();
    }

    /// <summary>
    /// 選択中のディスプレイを更新する(UIのディスプレイ選択コンボボックス変更時に呼ぶ)。
    /// 現在ボーダーレスモードで稼働中の場合、新しいディスプレイへ即座に再適用する。
    /// </summary>
    public void SetDisplay(DisplayInfo? display)
    {
        var previousDisplay = _display;
        _display = display;

        if (_hasAppliedOnce && _targetHwnd != 0 && CurrentMode == LaunchMode.Borderless
            && display is not null && display.DeviceName != previousDisplay?.DeviceName)
        {
            // 前のディスプレイに適用していた一時的な解像度変更を元に戻してから、
            // 新しいディスプレイへ切り替える
            RestoreResolutionIfChanged();
            ApplyCurrentMode(_targetHwnd);
        }
    }

    /// <summary>
    /// 起動中にウィンドウ/ボーダーレスのモードを切り替える。
    /// 初回のウィンドウモード検知が完了していない場合は何もしない
    /// (ゲームがまだ排他的フルスクリーン中で、こちらから制御できる状態にないため)。
    /// </summary>
    public void SwitchMode(LaunchMode mode)
    {
        CurrentMode = mode;

        if (!_hasAppliedOnce || _targetHwnd == 0)
        {
            Report("フルスクリーン中です。ゲーム内でウィンドウモードに切り替えてから反映されます。");
            return;
        }

        ApplyCurrentMode(_targetHwnd);
    }

    /// <summary>
    /// ゲームを最小化する。ボーダーレス化でWS_MINIMIZEBOXを除去しているため、
    /// ゲーム自身の最小化ボタンからは操作できない。そのためUIから明示的に呼び出す。
    /// 実際の解像度復元は、この呼び出しによって発火するMinimizedStateChanged
    /// (自動検知)側が行うため、ここではShowWindowを呼ぶだけでよい。
    /// </summary>
    public void MinimizeGame()
    {
        if (!_hasAppliedOnce || _targetHwnd == 0)
        {
            return;
        }

        User32.ShowWindow(_targetHwnd, Constants.SW_MINIMIZE);
    }

    /// <summary>
    /// 最小化中のゲームを復元する。自動検知(MinimizedStateChanged)でも復元されるが、
    /// 何らかの理由で自動検知が働かない場合の手動手段としても使えるようにする。
    /// </summary>
    public void RestoreGame()
    {
        if (!_hasAppliedOnce || _targetHwnd == 0)
        {
            return;
        }

        User32.ShowWindow(_targetHwnd, Constants.SW_RESTORE);
    }

    /// <summary>
    /// ゲームの最小化/復元を検知して、一時的にディスプレイ解像度をデスクトップの既定値へ
    /// 戻す/ゲームの解像度に戻す。ボーダーレスモードで解像度を変更している場合のみ動作する。
    ///
    /// 最小化はユーザーの明示的な操作(最小化ボタン・タスクバークリック・Win+D等)であり、
    /// フォーカス移動(Alt+Tab等)よりはるかに頻度が低いため、自動検知でも
    /// ちらつき等の問題なく安定して動作する。
    /// </summary>
    private void OnMinimizedStateChanged(object? sender, bool isMinimized)
    {
        if (!_hasAppliedOnce || _targetHwnd == 0 || CurrentMode != LaunchMode.Borderless)
        {
            return;
        }

        if (isMinimized)
        {
            if (_isTemporarilyRestoredToDesktop)
            {
                return; // 既に処理済み
            }
            RestoreResolutionIfChanged();
            SetTemporarilyRestored(true);
            Report("最小化を検知し、一時的にデスクトップ解像度へ戻しました。");
        }
        else
        {
            if (!_isTemporarilyRestoredToDesktop)
            {
                return; // 既に処理済み、またはそもそも解像度変更なし
            }
            SetTemporarilyRestored(false);
            ApplyCurrentMode(_targetHwnd);
            Report("復元を検知し、ゲームの解像度に戻しました。");

            // EVENT_SYSTEM_MINIMIZEENDは、Windows自身の復元アニメーション/位置決めが
            // 完全に終わる前に発火することがある。その場合、こちらが位置を設定した直後に
            // Windowsが記憶していた復元位置(タスクバー分オフセットされることがある)で
            // 上書きされ、結果的にズレることがある。少し待ってから再度位置を強制する。
            SchedulePositionCorrection();
        }
    }

    /// <summary>
    /// 復元直後のWindows側の遅延した再配置を上書きするため、少し待ってから
    /// もう一度ボーダーレス配置を再適用する。連続で呼ばれた場合は前の予約をキャンセルする。
    /// </summary>
    private void SchedulePositionCorrection()
    {
        _positionCorrectionTimer?.Dispose();

        _positionCorrectionTimer = _scheduler.ScheduleDelayed(TimeSpan.FromMilliseconds(500), () =>
        {
            if (_hasAppliedOnce && _targetHwnd != 0 && !_isTemporarilyRestoredToDesktop
                && CurrentMode == LaunchMode.Borderless)
            {
                ApplyCurrentMode(_targetHwnd);
            }
        });
    }

    private void OnWindowModeChanged(object? sender, WindowModeChangedEventArgs e)
    {
        // 一度こちらで制御を開始した後は、WindowMonitorのポーリングは
        // WS_POPUP化した状態を誤って「排他的フルスクリーン」と判定してしまうため無視する。
        // (以降のモード切替はUIからのSwitchMode経由でのみ行う)
        if (_hasAppliedOnce)
        {
            return;
        }

        // WindowMonitorのポーリングスレッド(バックグラウンド)からの通知を
        // UIスレッドへマーシャリングする(Form操作・SetWinEventHookのため)
        _uiContext.Post(_ =>
        {
            if (e.NewMode != WindowMode.Windowed)
            {
                Report("フルスクリーン中です(ゲーム側が解像度を制御しています)。");
                return;
            }

            ScheduleInitialApply(e.WindowHandle);
        }, null);
    }

    /// <summary>
    /// 互換性のため、検知から実際の処理実行まで TransitionDelay だけ待機してから適用する。
    /// 待機中に再度この処理が呼ばれた場合は前の待機をキャンセルする。
    /// </summary>
    private void ScheduleInitialApply(nint hwnd)
    {
        _transitionDelayCts?.Cancel();
        _transitionDelayCts = new CancellationTokenSource();
        var token = _transitionDelayCts.Token;

        Report($"ウィンドウモードを検知しました。互換性のため{TransitionDelay.TotalSeconds:0}秒待機します...");

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(TransitionDelay, token);

                // SetWindowLongPtr/SetWindowPos等は対象ウィンドウへ同期的にメッセージを
                // 送るため、対象が「応答なし」状態のまま呼び出すとUIスレッドがブロック
                // されてしまう(応答が戻るまで処理全体が停止する)。これを避けるため、
                // 応答なしの間はUIスレッドを塞がない形でポーリングして待機する。
                while (User32.IsHungAppWindow(hwnd) && !token.IsCancellationRequested)
                {
                    await Task.Delay(200, token);
                }
            }
            catch (TaskCanceledException)
            {
                return;
            }

            _uiContext.Post(_ =>
            {
                if (token.IsCancellationRequested)
                {
                    return;
                }

                // 初回検知完了。以降はWindowMonitorのポーリングに頼らない。
                _hasAppliedOnce = true;
                _targetHwnd = hwnd;
                _windowMonitor?.Stop();

                ApplyCurrentMode(hwnd);
            }, null);
        }, token);
    }

    private void ApplyCurrentMode(nint hwnd)
    {
        // クライアント領域のサイズは初回検知時のみ実測し、以降は使い回す。
        // 一部のタイトルは解像度変更(特に最小化中の一時復元)を検知すると
        // 自分自身のクライアント領域をデスクトップ解像度に合わせて自己リサイズしてしまい、
        // 復元のたびに測り直すと誤ったサイズ(=デスクトップ解像度)を拾ってしまうため。
        if (_originalClientSize is null)
        {
            User32.GetClientRect(hwnd, out var clientRect);
            _originalClientSize = new Size(clientRect.Width, clientRect.Height);
        }
        _lastClientSize = _originalClientSize.Value;

        if (CurrentMode == LaunchMode.Windowed)
        {
            _borderlessController.Remove();
            RestoreResolutionIfChanged();
            Report("ウィンドウモードで表示しています。");
            return;
        }

        if (_display is null)
        {
            Report("ディスプレイが選択されていません。");
            return;
        }

        var available = _displayManager.GetAvailableResolutions(_display.DeviceName);
        var current = _displayManager.GetCurrentResolution(_display.DeviceName);

        var target = DisplayResolutionSelector.Select(
            available, _lastClientSize.Width, _lastClientSize.Height, current.RefreshRate);

        var targetSize = new Size(target.Width, target.Height);

        if (targetSize != new Size(current.Width, current.Height))
        {
            _originalDeviceName ??= _display.DeviceName;
            if (_displayManager.ChangeResolution(_display.DeviceName, target))
            {
                _resolutionChanged = true;
            }
            else
            {
                Report("解像度の変更に失敗しました。");
            }
        }

        // 解像度変更"後"の実座標を取得する。WinFormsのScreenクラスは
        // 変更直前の状態をキャッシュしていることがあり、特にセカンダリディスプレイで
        // 座標がずれる原因になるため、Win32から直接取得する。
        var displayBounds = _displayManager.GetDeviceBounds(_display.DeviceName);
        _borderlessController.Apply(hwnd, displayBounds, _lastClientSize, targetSize);

        // 解像度変更のタイミングでWindowsが「全画面アプリ」とみなし、
        // 自動的に最小化してしまうことがあるため、検知したら復元する
        if (User32.IsIconic(hwnd))
        {
            User32.ShowWindow(hwnd, Constants.SW_RESTORE);
        }

        Report($"ボーダーレス化しました({_lastClientSize.Width}x{_lastClientSize.Height} → {targetSize.Width}x{targetSize.Height})。");
    }

    private void RestoreResolutionIfChanged()
    {
        if (_resolutionChanged && _originalDeviceName is not null)
        {
            _displayManager.RestoreResolution(_originalDeviceName);
            _resolutionChanged = false;
            _originalDeviceName = null; // 次回ディスプレイ切替時に正しい対象を追跡できるようにする
        }
    }

    private void OnProcessExited(object? sender, EventArgs e)
    {
        // Process.Exited はスレッドプール上で発火するため、UIスレッドへマーシャリングする
        _uiContext.Post(_ =>
        {
            _transitionDelayCts?.Cancel();
            _positionCorrectionTimer?.Dispose();
            _positionCorrectionTimer = null;
            _windowMonitor?.Stop();
            _borderlessController.Remove();
            RestoreResolutionIfChanged();
            SetTemporarilyRestored(false);
            _originalClientSize = null;
            _hasAppliedOnce = false;
            _targetHwnd = 0;

            Report("プロセスが終了しました。");
            ProcessExited?.Invoke(this, EventArgs.Empty);
        }, null);
    }

    private void Report(string message) => StatusChanged?.Invoke(this, message);

    public void Dispose()
    {
        _transitionDelayCts?.Cancel();
        _positionCorrectionTimer?.Dispose();
        _windowMonitor?.Dispose();
        _borderlessController.Dispose();
        RestoreResolutionIfChanged();

        if (_process is { HasExited: false })
        {
            _process.Exited -= OnProcessExited;
        }
        _process?.Dispose();
    }
}
