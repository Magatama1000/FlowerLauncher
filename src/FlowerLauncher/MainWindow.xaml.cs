using System.Windows;
using System.Windows.Controls;
using FlowerLauncher.Core;
using FlowerLauncher.Core.Models;
using MaterialDesignThemes.Wpf;
using Microsoft.Win32;

namespace FlowerLauncher;

/// <summary>
/// メインウィンドウ。タイトル一覧・追加/編集・起動モード・ディスプレイ選択・起動ボタンを配置する。
/// ナビゲーションはNavigation Rail(左側)で「メイン」/「設定」を切り替える。
/// </summary>
public partial class MainWindow : Window
{
    private readonly DisplayManager _displayManager = new();
    private readonly SettingsStore _settingsStore = new();
    private LauncherSettings _settings = new();
    private LaunchOrchestrator? _orchestrator;
    private bool _isInitializing = true;

    public MainWindow()
    {
        InitializeComponent();

        // NavRailの初期選択はXAMLで指定せず、ここで(全コントロールが接続された後に)行う。
        // XAML側でSelectedIndexを指定すると、InitializeComponent実行中にSelectionChangedが
        // 発火してしまい、後方で宣言されているMainPagePanel/SettingsPagePanelがまだ
        // 接続されておらずNullReferenceExceptionになるため。
        NavRail.SelectedIndex = 0;

        Closing += OnClosing;

        LoadSettings();
        LoadDisplays();

        _isInitializing = false;
    }

    private void LoadSettings()
    {
        _settings = _settingsStore.Load();

        WindowedRadioButton.IsChecked = _settings.LauncherSettingsOptions.Mode == LaunchMode.Windowed;
        BorderlessRadioButton.IsChecked = _settings.LauncherSettingsOptions.Mode == LaunchMode.Borderless;

        RefreshTitleList();
    }

    private void SaveSettings() => _settingsStore.Save(_settings);

    private void RefreshTitleList()
    {
        var selectedId = (TitleListBox.SelectedItem as GameTitle)?.Id;

        TitleListBox.ItemsSource = null;
        TitleListBox.ItemsSource = _settings.Titles;

        // 選択の復元優先順位: 直前の選択 > 前回終了時の選択(LastSelectedTitleId) > 先頭
        var targetId = selectedId ?? _settings.LauncherSettingsOptions.LastSelectedTitleId;
        var index = targetId is not null ? _settings.Titles.FindIndex(t => t.Id == targetId) : -1;

        TitleListBox.SelectedIndex = index >= 0 ? index : (_settings.Titles.Count > 0 ? 0 : -1);
    }

    private void LoadDisplays()
    {
        DisplayComboBox.Items.Clear();
        foreach (var display in _displayManager.GetDisplays())
        {
            DisplayComboBox.Items.Add($"{display.Index + 1} {display.DeviceString}");
        }

        var savedIndex = _settings.LauncherSettingsOptions.DisplayIndex;
        DisplayComboBox.SelectedIndex = savedIndex >= 0 && savedIndex < DisplayComboBox.Items.Count
            ? savedIndex
            : (DisplayComboBox.Items.Count > 0 ? 0 : -1);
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

    private void OnNavSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (MainPagePanel is null || SettingsPagePanel is null)
        {
            return; // InitializeComponent中の早期発火に対する安全策
        }

        var isSettings = NavRail.SelectedIndex == 1;
        MainPagePanel.Visibility = isSettings ? Visibility.Collapsed : Visibility.Visible;
        SettingsPagePanel.Visibility = isSettings ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnTitleSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing)
        {
            return;
        }

        if (TitleListBox.SelectedItem is GameTitle title)
        {
            _settings.LauncherSettingsOptions.LastSelectedTitleId = title.Id;
            SaveSettings();
        }
    }

    private async void OnAddClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "実行ファイル (*.exe)|*.exe" };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var initialName = System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(dialog.FileName)) ?? string.Empty;
        var content = new AddTitleDialogContent(initialName);
        var result = await DialogHost.Show(content, "RootDialogHost");

        if (result is not string name || string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var newTitle = new GameTitle { Name = name, ExePath = dialog.FileName };
        _settings.Titles.Add(newTitle);
        _settings.LauncherSettingsOptions.LastSelectedTitleId = newTitle.Id;
        SaveSettings();
        RefreshTitleList();
    }

    private void OnEditClick(object sender, RoutedEventArgs e)
    {
        var editWindow = new TitleEditWindow(_settings.Titles) { Owner = this };
        if (editWindow.ShowDialog() != true || editWindow.Result is null)
        {
            return;
        }

        _settings.Titles = editWindow.Result;
        SaveSettings();
        RefreshTitleList();
    }

    private void OnLaunchClick(object sender, RoutedEventArgs e)
    {
        if (_orchestrator is { IsRunning: true })
        {
            ShowStatus("既に起動中です。");
            return;
        }

        if (TitleListBox.SelectedItem is not GameTitle selectedTitle)
        {
            ShowStatus("タイトルを選択してください。");
            return;
        }

        if (string.IsNullOrEmpty(selectedTitle.ExePath) || !System.IO.File.Exists(selectedTitle.ExePath))
        {
            ShowStatus("実行ファイルが見つかりません。編集画面でパスを確認してください。");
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
            ShowStatus("ディスプレイを選択してください。");
            return;
        }

        // IBackgroundOverlayのWPF実装(WpfBackgroundOverlay)をファクトリとして注入する
        _orchestrator = new LaunchOrchestrator(bounds => new WpfBackgroundOverlay(bounds));
        _orchestrator.StatusChanged += (_, message) => ShowStatus(message);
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
            _orchestrator.Launch(selectedTitle.ExePath, mode, display);
            LaunchButton.Content = "終了待機中...";
            MinimizeRestoreButton.IsEnabled = true;
        }
        catch (Exception ex)
        {
            ShowStatus($"起動に失敗しました: {ex.Message}");
        }
    }

    private void OnModeChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing)
        {
            return;
        }

        var mode = BorderlessRadioButton.IsChecked == true ? LaunchMode.Borderless : LaunchMode.Windowed;
        _settings.LauncherSettingsOptions.Mode = mode;
        SaveSettings();

        _orchestrator?.SwitchMode(mode);
    }

    private void OnDisplaySelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing)
        {
            return;
        }

        var selectedIndex = DisplayComboBox.SelectedIndex;
        _settings.LauncherSettingsOptions.DisplayIndex = selectedIndex;
        SaveSettings();

        var displays = _displayManager.GetDisplays();
        if (selectedIndex >= 0 && selectedIndex < displays.Count)
        {
            _orchestrator?.SetDisplay(displays[selectedIndex]);
        }
    }

    private void OnMinimizeRestoreClick(object sender, RoutedEventArgs e)
    {
        if (_orchestrator is not { IsRunning: true })
        {
            ShowStatus("ゲームが起動していません。");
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

    private void ShowStatus(string message)
    {
        StatusSnackbar.MessageQueue?.Enqueue(message);
    }
}
