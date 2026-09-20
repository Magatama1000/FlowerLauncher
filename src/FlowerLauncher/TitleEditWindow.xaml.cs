using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using FlowerLauncher.Core.Models;
using Microsoft.Win32;

namespace FlowerLauncher;

/// <summary>
/// タイトル一覧の編集画面。
/// 各行にドラッグハンドル・タイトル名テキストボックス・パス変更ボタン・削除ボタンを
/// 横並びで配置するインライン編集方式。並び替えはDoDragDropによるドラッグ&ドロップ。
/// </summary>
public partial class TitleEditWindow : Window
{
    private readonly ObservableCollection<GameTitle> _titles;
    private Point _dragStartPoint;

    /// <summary>保存が押された場合の編集結果。キャンセル時はnull。</summary>
    public List<GameTitle>? Result { get; private set; }

    public TitleEditWindow(IEnumerable<GameTitle> titles)
    {
        InitializeComponent();

        // 呼び出し元のリストとは独立したコピーを編集する(キャンセル時に元へ影響しないように)
        _titles = new ObservableCollection<GameTitle>(
            titles.Select(t => new GameTitle { Id = t.Id, Name = t.Name, ExePath = t.ExePath }));

        RowsListBox.ItemsSource = _titles;
    }

    private void OnAddClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "実行ファイル (*.exe)|*.exe" };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var initialName = System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(dialog.FileName)) ?? string.Empty;
        _titles.Add(new GameTitle { Name = initialName, ExePath = dialog.FileName });
    }

    private void OnChangePathClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: GameTitle title })
        {
            return;
        }

        var dialog = new OpenFileDialog { Filter = "実行ファイル (*.exe)|*.exe" };
        if (!string.IsNullOrEmpty(title.ExePath) && System.IO.File.Exists(title.ExePath))
        {
            dialog.InitialDirectory = System.IO.Path.GetDirectoryName(title.ExePath);
        }
        if (dialog.ShowDialog(this) == true)
        {
            title.ExePath = dialog.FileName;
        }
    }

    private void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: GameTitle title })
        {
            _titles.Remove(title);
        }
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        Result = _titles.ToList();
        DialogResult = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    // --- ドラッグ&ドロップによる並び替え ---

    private void OnRowPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        _dragStartPoint = e.GetPosition(null);
    }

    private void OnRowPreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var diff = _dragStartPoint - e.GetPosition(null);
        if (Math.Abs(diff.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(diff.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        if (e.OriginalSource is not DependencyObject source
            || FindAncestor<ListBoxItem>(source) is not { } item
            || item.DataContext is not GameTitle title)
        {
            return;
        }

        DragDrop.DoDragDrop(item, title, DragDropEffects.Move);
    }

    private void OnRowDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(typeof(GameTitle)) ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnRowDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(typeof(GameTitle)) is not GameTitle draggedTitle)
        {
            return;
        }

        if (e.OriginalSource is not DependencyObject source
            || FindAncestor<ListBoxItem>(source) is not { } targetItem
            || targetItem.DataContext is not GameTitle targetTitle
            || ReferenceEquals(draggedTitle, targetTitle))
        {
            return;
        }

        var oldIndex = _titles.IndexOf(draggedTitle);
        var newIndex = _titles.IndexOf(targetTitle);
        if (oldIndex < 0 || newIndex < 0)
        {
            return;
        }

        _titles.Move(oldIndex, newIndex);
    }

    private static T? FindAncestor<T>(DependencyObject current) where T : DependencyObject
    {
        while (current is not null)
        {
            if (current is T target)
            {
                return target;
            }
            current = VisualTreeHelper.GetParent(current);
        }
        return null;
    }
}
