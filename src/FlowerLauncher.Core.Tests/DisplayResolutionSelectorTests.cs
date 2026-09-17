using FlowerLauncher.Core;
using Xunit;

namespace FlowerLauncher.Core.Tests;

public class DisplayResolutionSelectorTests
{
    private static readonly List<Resolution> SampleResolutions =
    [
        new(800, 600, 60),
        new(1024, 768, 60),
        new(1280, 720, 60),
        new(1280, 720, 144),
        new(1920, 1080, 60),
        new(2560, 1440, 60),
        new(3840, 2160, 60),
    ];

    [Fact]
    public void HANABIRA6のクライアント領域800x600に対して800x600を選択する()
    {
        var result = DisplayResolutionSelector.Select(SampleResolutions, 800, 600, 60);

        Assert.Equal(800, result.Width);
        Assert.Equal(600, result.Height);
    }

    [Fact]
    public void クライアント領域より大きい解像度しかない場合は面積最小のものを選ぶ()
    {
        var result = DisplayResolutionSelector.Select(SampleResolutions, 1000, 700, 60);

        // 800x600は満たさないため、次に小さい1024x768が選ばれる
        Assert.Equal(1024, result.Width);
        Assert.Equal(768, result.Height);
    }

    [Fact]
    public void 面積が同じでリフレッシュレート違いの場合は現在のリフレッシュレートに近いものを選ぶ()
    {
        var result = DisplayResolutionSelector.Select(SampleResolutions, 1280, 720, 144);

        Assert.Equal(1280, result.Width);
        Assert.Equal(720, result.Height);
        Assert.Equal(144, result.RefreshRate);
    }

    [Fact]
    public void クライアント領域が最大解像度を超える場合は最大解像度にフォールバックする()
    {
        var result = DisplayResolutionSelector.Select(SampleResolutions, 5000, 3000, 60);

        Assert.Equal(3840, result.Width);
        Assert.Equal(2160, result.Height);
    }
}
