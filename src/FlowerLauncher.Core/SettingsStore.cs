using System.Text.Json;
using FlowerLauncher.Core.Models;

namespace FlowerLauncher.Core;

/// <summary>
/// ランチャー実行ファイルと同じフォルダに settings.json を読み書きする。
/// ポータブル運用(フォルダ内完結)を前提とする。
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
        _filePath = filePath ?? Path.Combine(AppContext.BaseDirectory, "settings.json");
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
        var json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(_filePath, json);
    }
}
