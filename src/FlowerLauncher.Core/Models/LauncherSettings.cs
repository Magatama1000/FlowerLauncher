using System.Text.Json;
using System.Text.Json.Serialization;

namespace FlowerLauncher.Core.Models;

public enum LaunchMode
{
    Windowed,
    Borderless,
}

/// <summary>
/// アプリのテーマ設定。
/// </summary>
public enum AppTheme
{
    /// <summary>Windows のシステム設定（ライト/ダーク）に自動連動する。</summary>
    System,
    Light,
    Dark,
}

file class LaunchModeJsonConverter : JsonConverter<LaunchMode>
{
    public override LaunchMode Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => reader.GetString()?.ToLowerInvariant() switch
        {
            "windowed" => LaunchMode.Windowed,
            _ => LaunchMode.Borderless,
        };

    public override void Write(Utf8JsonWriter writer, LaunchMode value, JsonSerializerOptions options)
        => writer.WriteStringValue(value == LaunchMode.Windowed ? "windowed" : "borderless");
}

file class AppThemeJsonConverter : JsonConverter<AppTheme>
{
    public override AppTheme Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => reader.GetString()?.ToLowerInvariant() switch
        {
            "light" => AppTheme.Light,
            "dark" => AppTheme.Dark,
            _ => AppTheme.System,
        };

    public override void Write(Utf8JsonWriter writer, AppTheme value, JsonSerializerOptions options)
        => writer.WriteStringValue(value switch
        {
            AppTheme.Light => "light",
            AppTheme.Dark => "dark",
            _ => "system",
        });
}

/// <summary>
/// ランチャー全体で共通の設定(起動モード・ディスプレイ選択)。
/// タイトルごとではなく全体で1つを保持する。
/// </summary>
public class LauncherOptions
{
    [JsonPropertyName("mode")]
    [JsonConverter(typeof(LaunchModeJsonConverter))]
    public LaunchMode Mode { get; set; } = LaunchMode.Borderless;

    [JsonPropertyName("displayIndex")]
    public int DisplayIndex { get; set; } = 0;

    /// <summary>最後に選択していたタイトルのId。次回起動時の選択復元に使う。</summary>
    [JsonPropertyName("lastSelectedTitleId")]
    public string? LastSelectedTitleId { get; set; }

    /// <summary>外観テーマ。既定はシステム設定に一致。</summary>
    [JsonPropertyName("theme")]
    [JsonConverter(typeof(AppThemeJsonConverter))]
    public AppTheme Theme { get; set; } = AppTheme.System;
}

/// <summary>
/// 設定ファイル(JSON)全体のルート要素。
/// </summary>
public class LauncherSettings
{
    [JsonPropertyName("launcherSettings")]
    public LauncherOptions LauncherSettingsOptions { get; set; } = new();

    [JsonPropertyName("titles")]
    public List<GameTitle> Titles { get; set; } = new();
}
