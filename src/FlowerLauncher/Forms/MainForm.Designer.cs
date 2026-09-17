namespace FlowerLauncher.Forms;

partial class MainForm
{
    private System.ComponentModel.IContainer components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    // TODO: MaterialSkin.2 コンポーネント(MaterialListBox, MaterialRadioButton,
    // MaterialComboBox, MaterialButton 等)をここに配置する。
    // MaterialForm自体が独自のタイトルバーを描画するため、FormBorderStyleの手動変更は不要。

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(560, 420);
        Text = "Flower Launcher";
    }
}
