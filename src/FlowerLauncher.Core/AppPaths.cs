using Velopack.Locators;

namespace FlowerLauncher.Core;

/// <summary>
/// アプリの永続データ(設定ファイル・ログ等)を置くディレクトリを解決する共通ヘルパー。
///
/// VelopackLocator.Current.RootAppDir(インストール版はcurrentの1つ上でアップデートでは
/// 消えない、ポータブル版はポータブルフォルダ自身)を優先し、Velopack管理下にない実行
/// (dotnet run等での開発時実行)では実行ファイルのあるディレクトリにフォールバックする。
/// </summary>
public static class AppPaths
{
    public static string PersistentDirectory { get; } = Resolve();

    private static string Resolve()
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
            // Velopack管理下でない実行では例外になることがあるため無視してフォールバックする
        }

        return AppContext.BaseDirectory;
    }
}
