using System.Text.Json;
using FlowerLauncher.Core.Models;
using Velopack.Locators;

namespace FlowerLauncher.Core;

/// <summary>
/// settings.jsonを読み書きする。保存先はVelopackの管理下ディレクトリを考慮して決定する。
///
/// Velopackはアップデート時、実行ファイルのある current フォルダ(インストール版)を
/// 丸ごと入れ替えるため、そこに設定を置くとアップデートのたびに消えてしまう。
/// これを避けるため、VelopackLocator.Current.RootAppDir(currentの1つ上の階層。
/// インストール版ではアップデートでは消えずアンインストールで消える、ポータブル版では
/// ポータブルフォルダ自身を指す)を保存先として使う。Velopackの管理下にない環境
/// (dotnet run等での開発時実行)では、実行ファイルのあるディレクトリにフォールバックする。
/// </summary>
public class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
    };

    private readonly string _filePath;

    public SettingsStore(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(ResolveSettingsDirectory(), "settings.json");
    }

    private static string ResolveSettingsDirectory()
    {
        try
        {
            var locator = VelopackLocator.Current;
            if (locator is not null && !string.IsNullOrEmpty(locator.RootAppDir))
            {
                return locator.RootAppDir!;
            }
        }
        catch
        {
            // Velopack管理下でない実行(開発時のdotnet run等)では例外になることがあるため、
            // その場合は実行ファイルのあるディレクトリにフォールバックする
        }

        return AppContext.BaseDirectory;
    }

    public LauncherSettings Load()
    {
        if (!File.Exists(_filePath))
        {
            return new LauncherSettings();
        }

        try
        {
            var json = File.ReadAllText(_filePath);
            return JsonSerializer.Deserialize<LauncherSettings>(json, JsonOptions) ?? new LauncherSettings();
        }
        catch (JsonException)
        {
            // 破損した設定ファイルの場合は初期状態にフォールバック
            // TODO: バックアップを残す/ユーザーに通知する等のハンドリングを検討
            return new LauncherSettings();
        }
    }

    public void Save(LauncherSettings settings)
    {
        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(_filePath, json);
    }
}
