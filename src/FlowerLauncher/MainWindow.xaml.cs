using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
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
        NavRail.SelectedIndex = 0;

        Closing += OnClosing;

        _settingsStore.SaveFailed += (_, ex) =>
            ShowStatus(_settingsStore.LastLoadStatus is SettingsLoadStatus.ReadFailed or SettingsLoadStatus.BackupFailed
                ? "元の設定ファイルを保護するため、変更は保存されません。"
                : $"設定の保存に失敗しました({ex.GetType().Name})。ログを確認してください。");

        LoadSettings();
        LoadDisplays();

        _isInitializing = false;
    }

    private void LoadSettings()
    {
        _settings = _settingsStore.Load();

        switch (_settingsStore.LastLoadStatus)
        {
            case SettingsLoadStatus.CorruptionBackedUp:
                ShowStatus("設定ファイルが破損していたため初期状態で起動しました。元のファイルはバックアップ済みです。");
                break;
            case SettingsLoadStatus.BackupFailed:
                ShowStatus("破損した設定ファイルをバックアップできませんでした。初期状態で起動し、変更は保存しません。");
                break;
            case SettingsLoadStatus.ReadFailed:
                ShowStatus("設定ファイルを読み込めませんでした。初期状態で起動し、変更は保存しません。");
                break;
        }

        WindowedRadioButton.IsChecked = _settings.LauncherSettingsOptions.Mode == LaunchMode.Windowed;
        BorderlessRadioButton.IsChecked = _settings.LauncherSettingsOptions.Mode == LaunchMode.Borderless;

        // テーマラジオボタンの初期選択
        var savedTheme = _settings.LauncherSettingsOptions.Theme;
        ThemeSystemRadioButton.IsChecked = savedTheme == AppTheme.System;
        ThemeLightRadioButton.IsChecked = savedTheme == AppTheme.Light;
        ThemeDarkRadioButton.IsChecked = savedTheme == AppTheme.Dark;

        ApplyTheme(savedTheme);

        RefreshTitleList();
    }

    private void SaveSettings() => _settingsStore.Save(_settings);

    /// <summary>
    /// 指定されたテーマを即座にアプリに適用する。
    /// System を指定した場合は Windows のシステム設定（ライト/ダーク）に連動する。
    /// </summary>
    private static void ApplyTheme(AppTheme theme)
    {
        var paletteHelper = new PaletteHelper();
        var currentTheme = paletteHelper.GetTheme();

        BaseTheme baseTheme = theme switch
        {
            AppTheme.Light => BaseTheme.Light,
            AppTheme.Dark => BaseTheme.Dark,
            _ => SystemParameters.HighContrast
                ? BaseTheme.Dark
                : IsSystemDarkMode() ? BaseTheme.Dark : BaseTheme.Light,
        };
        currentTheme.SetBaseTheme(baseTheme);
        paletteHelper.SetTheme(currentTheme);

        // Navigation Rail 選択カプセル用ブラシをテーマに応じて差し替える。
        // ライト: 背景(#F1F1F1)に馴染む薄いピンク系 / ダーク: 適度に沈んだワイン系
        var capsuleColor = baseTheme == BaseTheme.Dark
            ? Color.FromRgb(0xA8, 0x4E, 0x6F)   // ダーク: Primary.Dark 相当
            : Color.FromRgb(0xE8, 0xC9, 0xD3);  // ライト: 背景に馴染む薄いピンク系
        Application.Current.Resources["NavSelectionCapsuleBrush"] = new SolidColorBrush(capsuleColor);
    }

    /// <summary>Windows のダークモード設定を読み取る。</summary>
    private static bool IsSystemDarkMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int v)
            {
                return v == 0; // 0 = Dark
            }
        }
        catch { }
        return false;
    }

    private void OnThemeChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;

        AppTheme selected = ThemeDarkRadioButton.IsChecked == true ? AppTheme.Dark
            : ThemeLightRadioButton.IsChecked == true ? AppTheme.Light
            : AppTheme.System;

        _settings.LauncherSettingsOptions.Theme = selected;
        SaveSettings();
        ApplyTheme(selected);
    }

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

    /// <summary>
    /// DisplayManager.GetDisplays()を例外から保護する。ディスプレイ列挙に失敗しても
    /// アプリを継続させ、空のリストにフォールバックする。
    /// </summary>
    private List<DisplayInfo> GetDisplaysSafely()
    {
        try
        {
            return _displayManager.GetDisplays();
        }
        catch (Exception ex)
        {
            AppLogger.LogError("ディスプレイ一覧の取得に失敗しました", ex);
            ShowStatus($"ディスプレイ情報の取得に失敗しました({ex.GetType().Name})。");
            return new List<DisplayInfo>();
        }
    }

    private void LoadDisplays()
    {
        DisplayComboBox.Items.Clear();
        foreach (var display in GetDisplaysSafely())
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

        var displays = GetDisplaysSafely();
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

        var displays = GetDisplaysSafely();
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
