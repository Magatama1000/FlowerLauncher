namespace FlowerLauncher.Core.Models;

/// <summary>
/// ランチャーに登録された1つのゲームタイトル。
/// </summary>
public class GameTitle
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string ExePath { get; set; } = string.Empty;
}
