using System.Windows;
using System.Windows.Controls;
using MaterialDesignThemes.Wpf;

namespace FlowerLauncher;

/// <summary>
/// タイトル追加ダイアログの内容。DialogHost.Show()経由で表示する。
/// 追加確定時はタイトル名(string)を、キャンセル時はnullを結果として返す。
/// </summary>
public partial class AddTitleDialogContent : UserControl
{
    public AddTitleDialogContent(string initialName)
    {
        InitializeComponent();
        NameTextBox.Text = initialName;
        Loaded += (_, _) =>
        {
            NameTextBox.Focus();
            NameTextBox.SelectAll();
        };
    }

    private void OnAddClick(object sender, RoutedEventArgs e)
    {
        var name = NameTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return; // 空の場合は閉じない
        }
        DialogHost.CloseDialogCommand.Execute(name, this);
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogHost.CloseDialogCommand.Execute(null, this);
    }
}
