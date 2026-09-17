namespace FlowerLauncher.Core;

public readonly record struct Resolution(int Width, int Height, int RefreshRate)
{
    public int Area => Width * Height;
}

/// <summary>
/// クライアント領域サイズに対して最適なディスプレイ解像度を選ぶロジック。
/// Win32 APIに依存しない純粋関数として切り出し、単体テスト可能にしている。
///
/// 方針: クライアント領域以上かつ面積最小の解像度を選ぶ(黒枠を最小化)。
/// 該当なしの場合は最大解像度にフォールバックする。
/// </summary>
public static class DisplayResolutionSelector
{
    public static Resolution Select(
        IReadOnlyCollection<Resolution> availableResolutions,
        int clientWidth,
        int clientHeight,
        int currentRefreshRate)
    {
        if (availableResolutions.Count == 0)
        {
            throw new ArgumentException("利用可能な解像度がありません。", nameof(availableResolutions));
        }

        var candidates = availableResolutions
            .Where(r => r.Width >= clientWidth && r.Height >= clientHeight)
            .ToList();

        if (candidates.Count == 0)
        {
            // クライアント領域がディスプレイ最大解像度を超える場合、最大解像度にフォールバック
            return availableResolutions
                .OrderByDescending(r => r.Area)
                .First();
        }

        var minArea = candidates.Min(r => r.Area);
        var sameAreaCandidates = candidates.Where(r => r.Area == minArea).ToList();

        if (sameAreaCandidates.Count == 1)
        {
            return sameAreaCandidates[0];
        }

        // 面積が同じ候補が複数ある場合、現在のリフレッシュレートに最も近いものを選ぶ
        return sameAreaCandidates
            .OrderBy(r => Math.Abs(r.RefreshRate - currentRefreshRate))
            .First();
    }
}
