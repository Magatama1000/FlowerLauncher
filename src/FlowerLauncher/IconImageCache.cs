using System.Drawing;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FlowerLauncher;

/// <summary>
/// 実行ファイルからアイコンを抽出し、WPFで表示可能なImageSourceに変換する。
/// 抽出結果はexeパスごとにキャッシュする。
/// </summary>
internal static class IconImageCache
{
    private static readonly Dictionary<string, ImageSource?> Cache = new();

    public static ImageSource? GetIconImage(string exePath)
    {
        if (Cache.TryGetValue(exePath, out var cached))
        {
            return cached;
        }

        ImageSource? image = null;
        try
        {
            if (!string.IsNullOrEmpty(exePath) && System.IO.File.Exists(exePath))
            {
                using var icon = Icon.ExtractAssociatedIcon(exePath);
                if (icon is not null)
                {
                    var bitmapSource = Imaging.CreateBitmapSourceFromHIcon(
                        icon.Handle, System.Windows.Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    bitmapSource.Freeze(); // UIスレッド外でも安全に使えるようにする
                    image = bitmapSource;
                }
            }
        }
        catch
        {
            // アイコン抽出に失敗しても致命的ではないため、アイコンなしで表示する
        }

        Cache[exePath] = image;
        return image;
    }
}
