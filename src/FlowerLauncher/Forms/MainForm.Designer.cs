namespace FlowerLauncher.Forms;

partial class MainForm
{
    private System.ComponentModel.IContainer components = null!;

    private Label titleSectionLabel = null!;
    private ListBox titleListBox = null!;
    private Button addButton = null!;
    private Button editButton = null!;

    private RadioButton windowedRadioButton = null!;
    private RadioButton borderlessRadioButton = null!;
    private Label displayLabel = null!;
    private ComboBox displayComboBox = null!;

    private Button launchButton = null!;
    private Button minimizeRestoreButton = null!;
    private Label statusLabel = null!;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (var icon in _iconCache.Values)
            {
                icon?.Dispose();
            }
            _iconCache.Clear();

            components?.Dispose();
        }
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();

        // アプリ全体のフォント。子コントロールはデフォルトでこれを継承する。
        Font = new Font(FlowerLauncher.UiFonts.FamilyName, 9f);

        titleSectionLabel = new Label
        {
            Text = "タイトル選択",
            Location = new Point(20, 90),
            AutoSize = true,
            Font = new Font(Font.FontFamily, 10f, FontStyle.Bold),
        };

        titleListBox = new ListBox
        {
            Location = new Point(20, 112),
            Size = new Size(500, 150),
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 44,
            BorderStyle = BorderStyle.FixedSingle,
            IntegralHeight = false,
            Font = new Font(FlowerLauncher.UiFonts.FamilyName, 9f),
        };
        titleListBox.DrawItem += OnDrawTitleItem;

        addButton = UiButtonFactory.CreatePrimary("＋追加", new Point(20, 268), 100);
        addButton.Click += OnAddClick;

        editButton = UiButtonFactory.CreateSecondary("✎編集", new Point(130, 268), 100);
        editButton.Click += OnEditClick;

        windowedRadioButton = new RadioButton
        {
            Text = "ウィンドウ", Location = new Point(20, 310),
            Font = new Font(FlowerLauncher.UiFonts.FamilyName, 9f),
        };
        borderlessRadioButton = new RadioButton
        {
            Text = "ボーダーレス", Location = new Point(20, 335), Checked = true,
            Font = new Font(FlowerLauncher.UiFonts.FamilyName, 9f),
        };
        windowedRadioButton.CheckedChanged += OnModeChanged;
        borderlessRadioButton.CheckedChanged += OnModeChanged;

        displayLabel = new Label
        {
            Text = "ボーダーレス時のモニター選択",
            Location = new Point(180, 313),
            AutoSize = true,
        };

        displayComboBox = new ComboBox
        {
            Location = new Point(180, 330),
            Width = 250,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font(FlowerLauncher.UiFonts.FamilyName, 9f),
        };
        displayComboBox.SelectedIndexChanged += OnDisplaySelectionChanged;

        launchButton = UiButtonFactory.CreatePrimary("起動", new Point(20, 375), 120);
        launchButton.Click += OnLaunchClick;

        minimizeRestoreButton = UiButtonFactory.CreateSecondary(
            "最小化(デスクトップ解像度へ)", new Point(150, 375), 280);
        minimizeRestoreButton.Enabled = false;
        minimizeRestoreButton.Click += OnMinimizeRestoreClick;

        statusLabel = new Label
        {
            Location = new Point(20, 425),
            Size = new Size(500, 24),
            AutoEllipsis = true,
            ForeColor = Color.DimGray,
        };

        Controls.Add(titleSectionLabel);
        Controls.Add(titleListBox);
        Controls.Add(addButton);
        Controls.Add(editButton);
        Controls.Add(windowedRadioButton);
        Controls.Add(borderlessRadioButton);
        Controls.Add(displayLabel);
        Controls.Add(displayComboBox);
        Controls.Add(launchButton);
        Controls.Add(minimizeRestoreButton);
        Controls.Add(statusLabel);

        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(560, 470);
        Text = "Flower Launcher";
    }
}
