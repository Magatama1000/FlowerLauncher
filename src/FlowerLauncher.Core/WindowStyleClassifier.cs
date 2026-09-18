using FlowerLauncher.Core.Native;

namespace FlowerLauncher.Core;

/// <summary>
/// GWL_STYLE の値から、ウィンドウモード(ウィンドウ/排他的フルスクリーン)を判定する。
/// Win32 APIに依存しない純粋関数として切り出し、単体テスト可能にしている。
///
/// 判定基準(HANABIRA6.EXEでの実機検証結果):
///   WS_CAPTION または WS_BORDER が立っている → ウィンドウモード
///   どちらも立っていない(WS_POPUPのみ)      → 排他的フルスクリーン
/// </summary>
public static class WindowStyleClassifier
{
    public static WindowMode Classify(int style)
    {
        var hasCaption = (style & Constants.WS_CAPTION) == Constants.WS_CAPTION;
        var hasBorder = (style & Constants.WS_BORDER) == Constants.WS_BORDER;

        return hasCaption || hasBorder
            ? WindowMode.Windowed
            : WindowMode.ExclusiveFullscreen;
    }
}
