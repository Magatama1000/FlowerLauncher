using MaterialSkin.Controls;

namespace FlowerLauncher.Forms;

/// <summary>
/// タイトル追加フロー用のダイアログ。
/// exe選択後、その親フォルダ名を初期値としたタイトル名を入力させる。
/// </summary>
public class AddTitleDialog : Form
{
    private readonly TextBox _nameTextBox;

    public string TitleName => _nameTextBox.Text.Trim();

    public AddTitleDialog(string initialName)
    {
        Text = "タイトルを追加";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(360, 140);
        Font = new Font(FlowerLauncher.UiFonts.FamilyName, 9f);

        var label = new Label
        {
            Text = "タイトル名",
            Location = new Point(20, 20),
            AutoSize = true,
        };

        _nameTextBox = new TextBox
        {
            Location = new Point(20, 45),
            Width = 320,
            Text = initialName,
        };

        var okButton = new MaterialButton
        {
            Text = "追加",
            Location = new Point(180, 90),
            Width = 80,
            DialogResult = DialogResult.OK,
        };
        var cancelButton = new MaterialButton
        {
            Text = "キャンセル",
            Location = new Point(260, 90),
            Width = 80,
            DialogResult = DialogResult.Cancel,
        };

        Controls.Add(label);
        Controls.Add(_nameTextBox);
        Controls.Add(okButton);
        Controls.Add(cancelButton);

        AcceptButton = okButton;
        CancelButton = cancelButton;

        _nameTextBox.SelectAll();

        FormClosing += (_, e) =>
        {
            if (DialogResult == DialogResult.OK && string.IsNullOrWhiteSpace(_nameTextBox.Text))
            {
                MessageBox.Show(this, "タイトル名を入力してください。", "確認",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                e.Cancel = true;
            }
        };
    }
}
