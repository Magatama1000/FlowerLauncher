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
    private readonly BorderlessController _borderlessController = new();

    // Form生成やSetWinEventHookはUIスレッド(メッセージループを持つスレッド)で行う必要があるため、
    // LaunchOrchestratorはUIスレッドで生成される前提でSynchronizationContextを保持する。
    private readonly SynchronizationContext _uiContext =
        SynchronizationContext.Current ?? throw new InvalidOperationException(
            "LaunchOrchestrator はUIスレッド(SynchronizationContextが存在するスレッド)で生成してください。");

    private Process? _process;
    private WindowMonitor? _windowMonitor;
    private DisplayInfo? _display;
    private string? _originalDeviceName;
    private Size _lastClientSize;
    private bool _resolutionChanged;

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
    /// 起動中にウィンドウ/ボーダーレスのモードを切り替える。
    /// </summary>
    public void SwitchMode(LaunchMode mode)
    {
        CurrentMode = mode;

        if (_windowMonitor is null || _windowMonitor.CurrentMode != WindowMode.Windowed)
        {
            Report("フルスクリーン中です。ゲーム内でウィンドウモードに切り替えてから反映されます。");
            return;
        }

        ApplyCurrentMode(_windowMonitor.CurrentWindowHandle);
    }

    private void OnWindowModeChanged(object? sender, WindowModeChangedEventArgs e)
    {
        // WindowMonitorのポーリングスレッド(バックグラウンド)からの通知を
        // UIスレッドへマーシャリングする(Form操作・SetWinEventHookのため)
        _uiContext.Post(_ =>
        {
            if (e.NewMode != WindowMode.Windowed)
            {
                Report("フルスクリーン中です(ゲーム側が解像度を制御しています)。");
                return;
            }

            ApplyCurrentMode(e.WindowHandle);
        }, null);
    }

    private void ApplyCurrentMode(nint hwnd)
    {
        User32.GetClientRect(hwnd, out var clientRect);
        _lastClientSize = new Size(clientRect.Width, clientRect.Height);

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

        var screen = Screen.AllScreens.FirstOrDefault(s => s.DeviceName == _display.DeviceName);
        if (screen is null)
        {
            Report($"ディスプレイ {_display.DeviceName} が見つかりません。");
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

        var displayBounds = screen.Bounds;
        _borderlessController.Apply(hwnd, displayBounds, _lastClientSize, targetSize);

        Report($"ボーダーレス化しました({_lastClientSize.Width}x{_lastClientSize.Height} → {targetSize.Width}x{targetSize.Height})。");
    }

    private void RestoreResolutionIfChanged()
    {
        if (_resolutionChanged && _originalDeviceName is not null)
        {
            _displayManager.RestoreResolution(_originalDeviceName);
            _resolutionChanged = false;
        }
    }

    private void OnProcessExited(object? sender, EventArgs e)
    {
        // Process.Exited はスレッドプール上で発火するため、UIスレッドへマーシャリングする
        _uiContext.Post(_ =>
        {
            _windowMonitor?.Stop();
            _borderlessController.Remove();
            RestoreResolutionIfChanged();

            Report("プロセスが終了しました。");
            ProcessExited?.Invoke(this, EventArgs.Empty);
        }, null);
    }

    private void Report(string message) => StatusChanged?.Invoke(this, message);

    public void Dispose()
    {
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
