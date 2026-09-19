using MaterialSkin.Controls;

namespace FlowerLauncher.Forms;

partial class MainForm
{
    private System.ComponentModel.IContainer components = null!;

    private TextBox exePathTextBox = null!;
    private MaterialButton browseButton = null!;
    private RadioButton windowedRadioButton = null!;
    private RadioButton borderlessRadioButton = null!;
    private ComboBox displayComboBox = null!;
    private MaterialButton launchButton = null!;
    private MaterialButton minimizeButton = null!;
    private MaterialButton restoreButton = null!;
    private TextBox logTextBox = null!;
    private Label displayLabel = null!;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();

        exePathTextBox = new TextBox { Location = new Point(20, 70), Width = 400 };
        browseButton = new MaterialButton { Text = "参照", Location = new Point(430, 66), Width = 90 };
        browseButton.Click += OnBrowseClick;

        windowedRadioButton = new RadioButton { Text = "ウィンドウ", Location = new Point(20, 110) };
        borderlessRadioButton = new RadioButton { Text = "ボーダーレス", Location = new Point(20, 135), Checked = true };
        windowedRadioButton.CheckedChanged += OnModeChanged;
        borderlessRadioButton.CheckedChanged += OnModeChanged;

        displayLabel = new Label
        {
            Text = "ボーダーレス時のモニター選択",
            Location = new Point(180, 118),
            AutoSize = true,
        };

        displayComboBox = new ComboBox
        {
            Location = new Point(180, 135),
            Width = 250,
            DropDownStyle = ComboBoxStyle.DropDownList,
        };
        displayComboBox.SelectedIndexChanged += OnDisplaySelectionChanged;

        launchButton = new MaterialButton { Text = "起動", Location = new Point(20, 175), Width = 120 };
        launchButton.Click += OnLaunchClick;

        minimizeButton = new MaterialButton
        {
            Text = "最小化(デスクトップ解像度へ)",
            Location = new Point(150, 175),
            Width = 220,
        };
        minimizeButton.Click += OnMinimizeClick;

        restoreButton = new MaterialButton
        {
            Text = "復元",
            Location = new Point(380, 175),
            Width = 100,
        };
        restoreButton.Click += OnRestoreClick;

        logTextBox = new TextBox
        {
            Location = new Point(20, 220),
            Size = new Size(500, 160),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
        };

        Controls.Add(exePathTextBox);
        Controls.Add(browseButton);
        Controls.Add(windowedRadioButton);
        Controls.Add(borderlessRadioButton);
        Controls.Add(displayLabel);
        Controls.Add(displayComboBox);
        Controls.Add(launchButton);
        Controls.Add(minimizeButton);
        Controls.Add(restoreButton);
        Controls.Add(logTextBox);

        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(560, 420);
        Text = "Flower Launcher (仮UI - 動作確認用)";
    }
}
