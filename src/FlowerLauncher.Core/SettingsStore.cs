using System.Text.Json;
using FlowerLauncher.Core.Models;

namespace FlowerLauncher.Core;

public enum SettingsLoadStatus
{
    Ready,
    CorruptionBackedUp,
    BackupFailed,
    ReadFailed,
}

/// <summary>
/// settings.jsonを読み書きする。保存先はAppPaths.PersistentDirectory(Velopackの
/// 管理下ディレクトリ、アップデートで消えない領域)を使う。
///
/// 読み込み失敗(ファイル破損)時は、元のファイルをバックアップしてから初期状態を返す。
/// 書き込み失敗時は例外を投げず、呼び出し元がSaveFailedイベントで検知できるようにする
/// (設定の保存に失敗しただけでアプリ全体がクラッシュすることを避けるため)。
/// </summary>
public class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    private readonly string _filePath;

    public SettingsLoadStatus LastLoadStatus { get; private set; }

    /// <summary>Save()が例外により失敗したときに発火する。</summary>
    public event EventHandler<Exception>? SaveFailed;

    public SettingsStore(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(AppPaths.PersistentDirectory, "settings.json");
    }

    public LauncherSettings Load()
    {
        LastLoadStatus = SettingsLoadStatus.Ready;

        FileStream source;
        try
        {
            source = File.Open(_filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        }
        catch (FileNotFoundException)
        {
            return new LauncherSettings();
        }
        catch (DirectoryNotFoundException)
        {
            return new LauncherSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return HandleReadFailure(ex);
        }

        using var reader = new StreamReader(source);
        try
        {
            var settings = JsonSerializer.Deserialize<LauncherSettings>(reader.ReadToEnd(), JsonOptions);
            if (settings?.LauncherSettingsOptions is null || settings.Titles is null ||
                settings.Titles.Exists(title => title is null))
            {
                throw new JsonException("設定ファイルに必要な項目がありません。");
            }

            return settings;
        }
        catch (JsonException ex)
        {
            AppLogger.LogError("設定ファイルの読み込みに失敗(破損の可能性)", ex);
            LastLoadStatus = TryBackupCorruptedFile()
                ? SettingsLoadStatus.CorruptionBackedUp
                : SettingsLoadStatus.BackupFailed;
            return new LauncherSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return HandleReadFailure(ex);
        }
    }

    private LauncherSettings HandleReadFailure(Exception ex)
    {
        LastLoadStatus = SettingsLoadStatus.ReadFailed;
        AppLogger.LogError("設定ファイルの読み込みに失敗(ファイルアクセスエラー)", ex);
        return new LauncherSettings();
    }

    private bool TryBackupCorruptedFile()
    {
        try
        {
            var backupPath = $"{_filePath}.corrupted-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}";
            File.Copy(_filePath, backupPath, overwrite: false);
            return true;
        }
        catch (Exception ex)
        {
            AppLogger.LogError("破損した設定ファイルのバックアップに失敗", ex);
            return false;
        }
    }

    public void Save(LauncherSettings settings)
    {
        if (LastLoadStatus is SettingsLoadStatus.ReadFailed or SettingsLoadStatus.BackupFailed)
        {
            SaveFailed?.Invoke(this, new IOException("元の設定ファイルを保護するため、保存を中止しました。"));
            return;
        }

        var tempPath = $"{_filePath}.{Guid.NewGuid():N}.tmp";
        var tempFileCreated = false;
        try
        {
            var directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            using (var tempFile = File.Open(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                tempFileCreated = true;
                JsonSerializer.Serialize(tempFile, settings, JsonOptions);
            }
            File.Move(tempPath, _filePath, overwrite: true);
            tempFileCreated = false;
        }
        catch (Exception ex)
        {
            // ディスク容量不足・権限不足等で保存に失敗しても、アプリ全体をクラッシュさせない。
            // 呼び出し元がSaveFailedを購読していれば、そちら側でユーザーに通知できる。
            AppLogger.LogError("設定ファイルの保存に失敗", ex);
            SaveFailed?.Invoke(this, ex);
        }
        finally
        {
            if (tempFileCreated)
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    AppLogger.LogError("設定の一時ファイルを削除できませんでした", ex);
                }
            }
        }
    }
}
