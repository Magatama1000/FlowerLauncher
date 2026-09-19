using FlowerLauncher.Core.Models;
using MaterialSkin.Controls;

namespace FlowerLauncher.Forms;

/// <summary>
/// タイトル一覧の編集画面。
/// 各行にドラッグハンドル・タイトル名テキストボックス・パス変更ボタン・削除ボタンを
/// 横並びで配置するインライン編集方式(案B)。並び替えはドラッグ&ドロップ。
/// </summary>
public class TitleEditForm : Form
{
    private readonly List<GameTitle> _titles;
    private readonly FlowLayoutPanel _rowsPanel;

    /// <summary>編集結果(保存が押された場合のみ呼び出し側で参照する)。</summary>
    public List<GameTitle> Titles => _titles;

    public TitleEditForm(IEnumerable<GameTitle> titles)
    {
        // 呼び出し元のリストとは独立したコピーを編集する(キャンセル時に元へ影響しないように)
        _titles = titles.Select(t => new GameTitle { Id = t.Id, Name = t.Name, ExePath = t.ExePath }).ToList();

        Text = "タイトルを編集";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(560, 420);
        Font = new Font(FlowerLauncher.UiFonts.FamilyName, 9f);

        _rowsPanel = new FlowLayoutPanel
        {
            Location = new Point(20, 20),
            Size = new Size(520, 300),
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BorderStyle = BorderStyle.FixedSingle,
        };

        var addButton = new MaterialButton
        {
            Text = "＋追加",
            Location = new Point(20, 330),
            Width = 100,
        };
        addButton.Click += OnAddClick;

        var saveButton = new MaterialButton
        {
            Text = "保存",
            Location = new Point(360, 370),
            Width = 80,
            DialogResult = DialogResult.OK,
        };
        var cancelButton = new MaterialButton
        {
            Text = "キャンセル",
            Location = new Point(450, 370),
            Width = 90,
            DialogResult = DialogResult.Cancel,
        };

        Controls.Add(_rowsPanel);
        Controls.Add(addButton);
        Controls.Add(saveButton);
        Controls.Add(cancelButton);

        AcceptButton = saveButton;
        CancelButton = cancelButton;

        RefreshRows();
    }

    private void RefreshRows()
    {
        _rowsPanel.SuspendLayout();
        _rowsPanel.Controls.Clear();

        foreach (var title in _titles)
        {
            _rowsPanel.Controls.Add(CreateRow(title));
        }

        _rowsPanel.ResumeLayout();
    }

    private Panel CreateRow(GameTitle title)
    {
        var row = new Panel
        {
            Size = new Size(500, 44),
            Margin = new Padding(2),
            Tag = title,
            AllowDrop = true,
        };

        var handle = new Label
        {
            Text = "≡",
            Location = new Point(4, 10),
            Size = new Size(20, 24),
            Cursor = Cursors.SizeAll,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font(Font.FontFamily, 12f, FontStyle.Bold),
        };
        handle.MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                row.DoDragDrop(row, DragDropEffects.Move);
            }
        };

        var nameTextBox = new TextBox
        {
            Location = new Point(28, 10),
            Width = 220,
            Text = title.Name,
        };
        nameTextBox.TextChanged += (_, _) => title.Name = nameTextBox.Text;

        var pathButton = new MaterialButton
        {
            Text = "...",
            Location = new Point(258, 4),
            Width = 40,
        };
        pathButton.Click += (_, _) =>
        {
            using var dialog = new OpenFileDialog { Filter = "実行ファイル (*.exe)|*.exe" };
            if (!string.IsNullOrEmpty(title.ExePath) && File.Exists(title.ExePath))
            {
                dialog.InitialDirectory = Path.GetDirectoryName(title.ExePath);
            }
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                title.ExePath = dialog.FileName;
            }
        };

        var deleteButton = new MaterialButton
        {
            Text = "削除",
            Location = new Point(306, 4),
            Width = 60,
        };
        deleteButton.Click += (_, _) =>
        {
            _titles.Remove(title);
            RefreshRows();
        };

        row.Controls.Add(handle);
        row.Controls.Add(nameTextBox);
        row.Controls.Add(pathButton);
        row.Controls.Add(deleteButton);

        row.DragEnter += (_, e) =>
        {
            e.Effect = e.Data?.GetDataPresent(typeof(Panel)) == true ? DragDropEffects.Move : DragDropEffects.None;
        };
        row.DragDrop += (_, e) =>
        {
            if (e.Data?.GetData(typeof(Panel)) is not Panel draggedRow || draggedRow.Tag is not GameTitle draggedTitle)
            {
                return;
            }
            if (ReferenceEquals(draggedTitle, title))
            {
                return;
            }

            var fromIndex = _titles.IndexOf(draggedTitle);
            var toIndex = _titles.IndexOf(title);
            if (fromIndex < 0 || toIndex < 0)
            {
                return;
            }

            _titles.RemoveAt(fromIndex);
            _titles.Insert(toIndex, draggedTitle);
            RefreshRows();
        };

        return row;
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

        _titles.Add(new GameTitle { Name = nameDialog.TitleName, ExePath = dialog.FileName });
        RefreshRows();
    }
}
