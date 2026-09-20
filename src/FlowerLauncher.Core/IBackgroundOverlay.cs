using System.Drawing;
namespace FlowerLauncher.Core;

/// <summary>
/// 黒背景ウィンドウ(方式Bのボーダーレス化で使用)の抽象化。
/// UIフレームワークごとの実装(WPFのWindow等)をBorderlessControllerから切り離すための
/// インターフェース。実装はUIプロジェクト側(FlowerLauncher)が提供する。
/// </summary>
public interface IBackgroundOverlay : IDisposable
{
    /// <summary>このオーバーレイのネイティブウィンドウハンドル(HWND)。</summary>
    nint Handle { get; }

    /// <summary>ウィンドウを表示する。</summary>
    void Show();

    /// <summary>表示領域を変更する(ディスプレイ切替時など)。</summary>
    void SetBounds(Rectangle bounds);
}
