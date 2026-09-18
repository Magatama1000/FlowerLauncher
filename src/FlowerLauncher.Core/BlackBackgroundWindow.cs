using FlowerLauncher.Core.Native;

namespace FlowerLauncher.Core;

/// <summary>
/// 対象ディスプレイ全体を覆う黒背景ウィンドウ。
/// フォーカスを奪わず(WS_EX_NOACTIVATE)、タスクバーにも表示されない(WS_EX_TOOLWINDOW)。
/// 対象ゲームウィンドウの直後のZオーダーに配置することで、
/// 解像度とクライアント領域が異なる場合の黒枠を表現する(方式B)。
/// </summary>
public sealed class BlackBackgroundWindow : Form
{
    public BlackBackgroundWindow(Rectangle displayBounds)
    {
        FormBorderStyle = FormBorderStyle.None;
        BackColor = Color.Black;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Bounds = displayBounds;

        // 通常のトップレベルウィンドウとして作成し、フォーカスやZオーダーの
        // 自動的な最前面化(TopMost)には頼らない。位置維持はZOrderKeeperが担当する。
        TopMost = false;
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= Constants.WS_EX_NOACTIVATE | Constants.WS_EX_TOOLWINDOW;
            return cp;
        }
    }

    // クリックしてもこのウィンドウがアクティブ化されないようにする
    protected override bool ShowWithoutActivation => true;
}
