namespace FlowerLauncher.Core;

/// <summary>
/// 簡易的なファイルログ。例外発生時の調査用に、最小限の情報をログファイルへ追記する。
/// 大掛かりなロギングライブラリは導入せず、軽量な自前実装にとどめる。
/// ログ出力自体の失敗はアプリを止める理由にしない(黙って無視する)。
/// </summary>
public static class AppLogger
{
    private static readonly string LogFilePath = Path.Combine(AppPaths.PersistentDirectory, "flower-launcher.log");
    private static readonly object Lock = new();

    public static void LogError(string context, Exception ex) => Log($"[ERROR] {context}: {ex}");

    public static void LogWarning(string message) => Log($"[WARN] {message}");

    public static void LogInfo(string message) => Log($"[INFO] {message}");

    private static void Log(string message)
    {
        try
        {
            lock (Lock)
            {
                var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}";
                File.AppendAllText(LogFilePath, line);
            }
        }
        catch
        {
            // ログ出力自体の失敗はアプリを止める理由にしない
        }
    }
}
