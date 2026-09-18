using FlowerLauncher.Core;
using FlowerLauncher.Core.Models;
using MaterialSkin;
using MaterialSkin.Controls;

namespace FlowerLauncher.Forms;

/// <summary>
/// 動作確認用の仮UI。
/// exeパスの直接入力・モード選択・起動ボタンのみのシンプルな構成で、
/// LaunchOrchestratorの配線(検知→解像度選定→ボーダーレス化)を先に確認する。
/// 本UI(タイトル一覧・追加/編集ダイアログ等)は別途実装する。
/// </summary>
public partial class MainForm : MaterialForm
{
    private readonly MaterialSkinManager _materialSkinManager;
    private readonly DisplayManager _displayManager = new();
    private LaunchOrchestrator? _orchestrator;

    public MainForm()
    {
        InitializeComponent();

        _materialSkinManager = MaterialSkinManager.Instance;
        _materialSkinManager.AddFormToManage(this);
        _materialSkinManager.Theme = MaterialSkinManager.Themes.LIGHT;
        _materialSkinManager.ColorScheme = new ColorScheme(
            Primary.Pink800, Primary.Pink900, Primary.Pink500,
            Accent.Pink200, TextShade.WHITE);

        LoadDisplays();
    }

    private void LoadDisplays()
    {
        displayComboBox.Items.Clear();
        foreach (var display in _displayManager.GetDisplays())
        {
            displayComboBox.Items.Add($"{display.Index + 1} {display.DeviceString}");
        }
        if (displayComboBox.Items.Count > 0)
        {
            displayComboBox.SelectedIndex = 0;
        }
    }

    private void OnLaunchClick(object? sender, EventArgs e)
    {
        if (_orchestrator is { IsRunning: true })
        {
            AppendLog("既に起動中です。");
            return;
        }

        var exePath = exePathTextBox.Text.Trim();
        if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
        {
            AppendLog("実行ファイルのパスが不正です。");
            return;
        }

        var mode = borderlessRadioButton.Checked ? LaunchMode.Borderless : LaunchMode.Windowed;

        // 起動時のモードに関わらず、選択中のディスプレイは常に取得しておく
        // (後からウィンドウ→ボーダーレスへ切り替えられるようにするため)
        var displays = _displayManager.GetDisplays();
        var selectedIndex = displayComboBox.SelectedIndex;
        DisplayInfo? display = (selectedIndex >= 0 && selectedIndex < displays.Count)
            ? displays[selectedIndex]
            : null;

        if (mode == LaunchMode.Borderless && display is null)
        {
            AppendLog("ディスプレイを選択してください。");
            return;
        }

        _orchestrator = new LaunchOrchestrator();
        _orchestrator.StatusChanged += (_, message) => AppendLog(message);
        _orchestrator.ProcessExited += (_, _) =>
        {
            launchButton.Text = "起動";
            _orchestrator?.Dispose();
            _orchestrator = null;
        };

        try
        {
            _orchestrator.Launch(exePath, mode, display);
            launchButton.Text = "終了待機中...";
        }
        catch (Exception ex)
        {
            AppendLog($"起動に失敗しました: {ex.Message}");
        }
    }

    private void OnModeChanged(object? sender, EventArgs e)
    {
        var mode = borderlessRadioButton.Checked ? LaunchMode.Borderless : LaunchMode.Windowed;

        // ディスプレイ選択は常に変更可能にする(ボーダーレス時のみ使用されるが、
        // 事前に選んでおいたり、稼働中に切り替えたりできるようにするため)

        // 起動中の場合は即座にモード切替を反映する
        _orchestrator?.SwitchMode(mode);
    }

    private void OnDisplaySelectionChanged(object? sender, EventArgs e)
    {
        var displays = _displayManager.GetDisplays();
        var selectedIndex = displayComboBox.SelectedIndex;
        if (selectedIndex >= 0 && selectedIndex < displays.Count)
        {
            _orchestrator?.SetDisplay(displays[selectedIndex]);
        }
    }

    private void AppendLog(string message)
    {
        logTextBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
    }

    private void OnBrowseClick(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "実行ファイル (*.exe)|*.exe",
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            exePathTextBox.Text = dialog.FileName;
        }
    }
}
