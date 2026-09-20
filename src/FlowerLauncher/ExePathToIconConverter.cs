using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace FlowerLauncher;

/// <summary>
/// GameTitle.ExePath(文字列)を、そのexeのアイコン(ImageSource)に変換する。
/// XAMLのDataTemplateから直接使用する。
/// </summary>
public sealed class ExePathToIconConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is string exePath ? IconImageCache.GetIconImage(exePath) : null;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
