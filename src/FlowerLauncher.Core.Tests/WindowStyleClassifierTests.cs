using FlowerLauncher.Core;
using FlowerLauncher.Core.Native;
using Xunit;

namespace FlowerLauncher.Core.Tests;

public class WindowStyleClassifierTests
{
    // HANABIRA6.EXE の実機検証で取得した値(ウィンドウモード時)
    private const int WindowedStyle = unchecked((int)0x96CA0000);

    // HANABIRA6.EXE の実機検証で取得した値(排他的フルスクリーン時)
    private const int FullscreenStyle = unchecked((int)0x96000000);

    [Fact]
    public void HANABIRA6のウィンドウモード時のスタイル値をWindowedと判定する()
    {
        var result = WindowStyleClassifier.Classify(WindowedStyle);

        Assert.Equal(WindowMode.Windowed, result);
    }

    [Fact]
    public void HANABIRA6の排他的フルスクリーン時のスタイル値をExclusiveFullscreenと判定する()
    {
        var result = WindowStyleClassifier.Classify(FullscreenStyle);

        Assert.Equal(WindowMode.ExclusiveFullscreen, result);
    }

    [Fact]
    public void WS_CAPTIONのみでもWindowedと判定する()
    {
        var style = Constants.WS_POPUP | Constants.WS_CAPTION;

        var result = WindowStyleClassifier.Classify(style);

        Assert.Equal(WindowMode.Windowed, result);
    }

    [Fact]
    public void WS_BORDERのみでもWindowedと判定する()
    {
        var style = Constants.WS_POPUP | Constants.WS_BORDER;

        var result = WindowStyleClassifier.Classify(style);

        Assert.Equal(WindowMode.Windowed, result);
    }

    [Fact]
    public void WS_POPUPのみの場合はExclusiveFullscreenと判定する()
    {
        var style = Constants.WS_POPUP;

        var result = WindowStyleClassifier.Classify(style);

        Assert.Equal(WindowMode.ExclusiveFullscreen, result);
    }
}
