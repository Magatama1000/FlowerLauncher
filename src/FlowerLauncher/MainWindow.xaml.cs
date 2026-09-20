using System.Windows;
using FlowerLauncher.Core;
using FlowerLauncher.Core.Models;
using Microsoft.Win32;

namespace FlowerLauncher;

/// <summary>
/// メインウィンドウ。現時点では動作確認用の暫定UI(exeパス直接入力)を
/// 「メイン」タブに配置している。タイトル一覧(アイコン+2段表示、追加/編集ダイアログ)への
/// 置き換えは別途対応予定。「設定」タブは将来の設定画面用のプレースホルダー。
/// </summary>
public partial class MainWindow : Window
{
    private readonly DisplayManager _displayManager = new();
    private LaunchOrchestrator? _orchestrator;
    private bool _isInitializing = true;

    public MainWindow()
    {
        InitializeComponent();

        Closing += OnClosing;

        LoadDisplays();
        _isInitializing = false;
    }

    private void LoadDisplays()
    {
        DisplayComboBox.Items.Clear();
        foreach (var display in _displayManager.GetDisplays())
        {
            DisplayComboBox.Items.Add($"{display.Index + 1} {display.DeviceString}");
        }
        if (DisplayComboBox.Items.Count > 0)
        {
            DisplayComboBox.SelectedIndex = 0;
        }
    }

    /// <summary>
    /// ゲーム起動中にランチャーが閉じられると、プロセスが取り残されたり、
    /// 黒背景ウィンドウが残る・解像度が戻らないなどの不整合が起きるため、
    /// 確認ダイアログを挟んで抑制する。
    /// </summary>
    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_orchestrator is not { IsRunning: true })
        {
            return;
        }

        var result = MessageBox.Show(this,
            "ゲームが起動中です。ランチャーを終了すると、ボーダーレス化やディスプレイ解像度の設定が正しく元に戻らない場合があります。終了しますか?",
            "確認",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        if (result != MessageBoxResult.Yes)
        {
            e.Cancel = true;
        }
    }

    private void OnBrowseClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "実行ファイル (*.exe)|*.exe" };
        if (dialog.ShowDialog(this) == true)
        {
            ExePathTextBox.Text = dialog.FileName;
        }
    }

    private void OnLaunchClick(object sender, RoutedEventArgs e)
    {
        if (_orchestrator is { IsRunning: true })
        {
            SetStatus("既に起動中です。");
            return;
        }

        var exePath = ExePathTextBox.Text.Trim();
        if (string.IsNullOrEmpty(exePath) || !System.IO.File.Exists(exePath))
        {
            SetStatus("実行ファイルのパスが不正です。");
            return;
        }

        var mode = BorderlessRadioButton.IsChecked == true ? LaunchMode.Borderless : LaunchMode.Windowed;

        var displays = _displayManager.GetDisplays();
        var selectedIndex = DisplayComboBox.SelectedIndex;
        DisplayInfo? display = (selectedIndex >= 0 && selectedIndex < displays.Count)
            ? displays[selectedIndex]
            : null;

        if (mode == LaunchMode.Borderless && display is null)
        {
            SetStatus("ディスプレイを選択してください。");
            return;
        }

        // IBackgroundOverlayのWPF実装(WpfBackgroundOverlay)をファクトリとして注入する
        _orchestrator = new LaunchOrchestrator(bounds => new WpfBackgroundOverlay(bounds));
        _orchestrator.StatusChanged += (_, message) => SetStatus(message);
        _orchestrator.TemporaryDesktopStateChanged += (_, isRestored) =>
        {
            MinimizeRestoreButton.Content = isRestored ? "復元" : "最小化(デスクトップ解像度へ)";
        };
        _orchestrator.ProcessExited += (_, _) =>
        {
            LaunchButton.Content = "起動";
            MinimizeRestoreButton.IsEnabled = false;
            MinimizeRestoreButton.Content = "最小化(デスクトップ解像度へ)";
            _orchestrator?.Dispose();
            _orchestrator = null;
        };

        try
        {
            _orchestrator.Launch(exePath, mode, display);
            LaunchButton.Content = "終了待機中...";
            MinimizeRestoreButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            SetStatus($"起動に失敗しました: {ex.Message}");
        }
    }

    private void OnModeChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing)
        {
            return;
        }

        var mode = BorderlessRadioButton.IsChecked == true ? LaunchMode.Borderless : LaunchMode.Windowed;
        _orchestrator?.SwitchMode(mode);
    }

    private void OnDisplaySelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_isInitializing)
        {
            return;
        }

        var displays = _displayManager.GetDisplays();
        var selectedIndex = DisplayComboBox.SelectedIndex;
        if (selectedIndex >= 0 && selectedIndex < displays.Count)
        {
            _orchestrator?.SetDisplay(displays[selectedIndex]);
        }
    }

    private void OnMinimizeRestoreClick(object sender, RoutedEventArgs e)
    {
        if (_orchestrator is not { IsRunning: true })
        {
            SetStatus("ゲームが起動していません。");
            return;
        }

        if (_orchestrator.IsTemporarilyRestoredToDesktop)
        {
            _orchestrator.RestoreGame();
        }
        else
        {
            _orchestrator.MinimizeGame();
        }
    }

    private void SetStatus(string message)
    {
        StatusTextBlock.Text = $"[{DateTime.Now:HH:mm:ss}] {message}";
    }
}
