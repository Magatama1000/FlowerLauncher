using FlowerLauncher.Core;
using FlowerLauncher.Core.Models;
using MaterialSkin;
using MaterialSkin.Controls;

namespace FlowerLauncher.Forms;

/// <summary>
/// メイン画面。タイトル一覧・追加/編集・起動モード・ディスプレイ選択・起動ボタンを配置する。
/// </summary>
public partial class MainForm : MaterialForm
{
    private readonly MaterialSkinManager _materialSkinManager;
    private readonly DisplayManager _displayManager = new();
    private readonly SettingsStore _settingsStore = new();
    private LauncherSettings _settings = new();
    private LaunchOrchestrator? _orchestrator;
    private bool _isInitializing = true;

    public MainForm()
    {
        InitializeComponent();

        _materialSkinManager = MaterialSkinManager.Instance;
        _materialSkinManager.AddFormToManage(this);
        _materialSkinManager.Theme = MaterialSkinManager.Themes.LIGHT;
        _materialSkinManager.ColorScheme = new ColorScheme(
            Primary.Pink800, Primary.Pink900, Primary.Pink500,
            Accent.Pink200, TextShade.WHITE);

        FormClosing += OnFormClosing;

        LoadSettings();
        LoadDisplays();

        _isInitializing = false;
    }

    private void LoadSettings()
    {
        _settings = _settingsStore.Load();

        windowedRadioButton.Checked = _settings.LauncherSettingsOptions.Mode == LaunchMode.Windowed;
        borderlessRadioButton.Checked = _settings.LauncherSettingsOptions.Mode == LaunchMode.Borderless;

        RefreshTitleList();
    }

    private void SaveSettings() => _settingsStore.Save(_settings);

    private void RefreshTitleList()
    {
        var selectedId = (titleListBox.SelectedItem as GameTitle)?.Id;

        titleListBox.DataSource = null;
        titleListBox.DataSource = _settings.Titles;
        titleListBox.DisplayMember = nameof(GameTitle.Name);

        if (selectedId is not null)
        {
            var index = _settings.Titles.FindIndex(t => t.Id == selectedId);
            titleListBox.SelectedIndex = index >= 0 ? index : (_settings.Titles.Count > 0 ? 0 : -1);
        }
        else if (_settings.Titles.Count > 0)
        {
            titleListBox.SelectedIndex = 0;
        }
    }

    private void LoadDisplays()
    {
        displayComboBox.Items.Clear();
        foreach (var display in _displayManager.GetDisplays())
        {
            displayComboBox.Items.Add($"{display.Index + 1} {display.DeviceString}");
        }

        var savedIndex = _settings.LauncherSettingsOptions.DisplayIndex;
        displayComboBox.SelectedIndex = savedIndex >= 0 && savedIndex < displayComboBox.Items.Count
            ? savedIndex
            : (displayComboBox.Items.Count > 0 ? 0 : -1);
    }

    /// <summary>
    /// ゲーム起動中にランチャーが閉じられると、プロセスが取り残されたり、
    /// 黒背景ウィンドウが残る・解像度が戻らないなどの不整合が起きるため、
    /// 確認ダイアログを挟んで抑制する。
    /// </summary>
    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_orchestrator is not { IsRunning: true })
        {
            return;
        }

        var result = MessageBox.Show(this,
            "ゲームが起動中です。ランチャーを終了すると、ボーダーレス化やディスプレイ解像度の設定が正しく元に戻らない場合があります。終了しますか?",
            "確認",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2);

        if (result != DialogResult.Yes)
        {
            e.Cancel = true;
        }
    }

    private void OnAddClick(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog { Filter = "実行ファイル (*.exe)|*.exe" };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var initialName = Path.GetFileName(Path.GetDirectoryName(dialog.FileName)) ?? string.Empty;
        using var nameDialog = new AddTitleDialog(initialName);
        if (nameDialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var newTitle = new GameTitle { Name = nameDialog.TitleName, ExePath = dialog.FileName };
        _settings.Titles.Add(newTitle);
        SaveSettings();
        RefreshTitleList();
        titleListBox.SelectedItem = newTitle;
    }

    private void OnEditClick(object? sender, EventArgs e)
    {
        using var editForm = new TitleEditForm(_settings.Titles);
        if (editForm.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        _settings.Titles = editForm.Titles;
        SaveSettings();
        RefreshTitleList();
    }

    private void OnLaunchClick(object? sender, EventArgs e)
    {
        if (_orchestrator is { IsRunning: true })
        {
            SetStatus("既に起動中です。");
            return;
        }

        if (titleListBox.SelectedItem is not GameTitle selectedTitle)
        {
            SetStatus("タイトルを選択してください。");
            return;
        }

        if (string.IsNullOrEmpty(selectedTitle.ExePath) || !File.Exists(selectedTitle.ExePath))
        {
            SetStatus("実行ファイルが見つかりません。編集画面でパスを確認してください。");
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
            SetStatus("ディスプレイを選択してください。");
            return;
        }

        _orchestrator = new LaunchOrchestrator();
        _orchestrator.StatusChanged += (_, message) => SetStatus(message);
        _orchestrator.TemporaryDesktopStateChanged += (_, isRestored) =>
        {
            minimizeRestoreButton.Text = isRestored ? "復元" : "最小化(デスクトップ解像度へ)";
        };
        _orchestrator.ProcessExited += (_, _) =>
        {
            launchButton.Text = "起動";
            minimizeRestoreButton.Enabled = false;
            minimizeRestoreButton.Text = "最小化(デスクトップ解像度へ)";
            _orchestrator?.Dispose();
            _orchestrator = null;
        };

        try
        {
            _orchestrator.Launch(selectedTitle.ExePath, mode, display);
            launchButton.Text = "終了待機中...";
            minimizeRestoreButton.Enabled = true;
        }
        catch (Exception ex)
        {
            SetStatus($"起動に失敗しました: {ex.Message}");
        }
    }

    private void OnModeChanged(object? sender, EventArgs e)
    {
        var mode = borderlessRadioButton.Checked ? LaunchMode.Borderless : LaunchMode.Windowed;

        if (_isInitializing)
        {
            return;
        }

        _settings.LauncherSettingsOptions.Mode = mode;
        SaveSettings();

        // 起動中の場合は即座にモード切替を反映する
        _orchestrator?.SwitchMode(mode);
    }

    private void OnDisplaySelectionChanged(object? sender, EventArgs e)
    {
        var selectedIndex = displayComboBox.SelectedIndex;

        if (_isInitializing)
        {
            return;
        }

        _settings.LauncherSettingsOptions.DisplayIndex = selectedIndex;
        SaveSettings();

        var displays = _displayManager.GetDisplays();
        if (selectedIndex >= 0 && selectedIndex < displays.Count)
        {
            _orchestrator?.SetDisplay(displays[selectedIndex]);
        }
    }

    private void OnMinimizeRestoreClick(object? sender, EventArgs e)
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
        statusLabel.Text = $"[{DateTime.Now:HH:mm:ss}] {message}";
    }

    private void OnDrawTitleItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _settings.Titles.Count)
        {
            e.DrawBackground();
            return;
        }

        var title = _settings.Titles[e.Index];
        var selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

        var bgColor = selected ? Color.FromArgb(0xF9, 0xD8, 0xCC) : Color.White;
        using (var bgBrush = new SolidBrush(bgColor))
        {
            e.Graphics.FillRectangle(bgBrush, e.Bounds);
        }

        var accentColor = Color.FromArgb(0x7A, 0x1F, 0x4B);
        var circleRect = new Rectangle(e.Bounds.Left + 10, e.Bounds.Top + e.Bounds.Height / 2 - 7, 14, 14);
        using (var circlePen = new Pen(selected ? accentColor : Color.Gray, 2))
        {
            e.Graphics.DrawEllipse(circlePen, circleRect);
        }
        if (selected)
        {
            using var circleBrush = new SolidBrush(accentColor);
            e.Graphics.FillEllipse(circleBrush, Rectangle.Inflate(circleRect, -3, -3));
        }

        var textRect = new Rectangle(e.Bounds.Left + 34, e.Bounds.Top, e.Bounds.Width - 40, e.Bounds.Height);
        using var textBrush = new SolidBrush(Color.FromArgb(0x2B, 0x2B, 0x2B));
        using var font = new Font("Yu Gothic UI", 11f, FontStyle.Bold);
        var stringFormat = new StringFormat { LineAlignment = StringAlignment.Center };
        e.Graphics.DrawString(title.Name, font, textBrush, textRect, stringFormat);

        e.DrawFocusRectangle();
    }
}
