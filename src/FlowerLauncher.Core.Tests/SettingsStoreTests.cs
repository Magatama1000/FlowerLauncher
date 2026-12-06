using FlowerLauncher.Core.Models;
using Xunit;

namespace FlowerLauncher.Core.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("flower-launcher-tests-");

    private string SettingsPath => Path.Combine(_directory.FullName, "settings.json");

    [Theory]
    [InlineData("Id", "Name", "ExePath")]
    [InlineData("id", "name", "exePath")]
    public void LoadsBothTitleKeyCasingsAndRetainsTheExistingSaveFormat(string idKey, string nameKey, string pathKey)
    {
        File.WriteAllText(SettingsPath, $$"""
            {
              "launcherSettings": { "mode": "windowed", "displayIndex": 1, "lastSelectedTitleId": "game", "theme": "dark" },
              "titles": [{ "{{idKey}}": "game", "{{nameKey}}": "ゲーム", "{{pathKey}}": "C:\\Games\\Game.exe" }]
            }
            """);
        var store = new SettingsStore(SettingsPath);

        var settings = store.Load();
        Assert.Equal(SettingsLoadStatus.Ready, store.LastLoadStatus);
        Assert.Equal(LaunchMode.Windowed, settings.LauncherSettingsOptions.Mode);
        Assert.Equal(1, settings.LauncherSettingsOptions.DisplayIndex);
        Assert.Equal(AppTheme.Dark, settings.LauncherSettingsOptions.Theme);
        Assert.Equal("game", settings.LauncherSettingsOptions.LastSelectedTitleId);
        Assert.Equal(@"C:\Games\Game.exe", Assert.Single(settings.Titles).ExePath);

        store.Save(settings);
        Assert.Contains("\"ExePath\"", File.ReadAllText(SettingsPath));
        Assert.Equal("ゲーム", Assert.Single(store.Load().Titles).Name);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("{\"titles\":[null]}")]
    [InlineData("{\"launcherSettings\":{\"theme\":42}}")]
    public void PreservesCorruptContentsBeforeSavingDefaults(string contents)
    {
        File.WriteAllText(SettingsPath, contents);
        var store = new SettingsStore(SettingsPath);

        var settings = store.Load();

        Assert.Equal(SettingsLoadStatus.CorruptionBackedUp, store.LastLoadStatus);
        var backup = Assert.Single(_directory.GetFiles("settings.json.corrupted-*"));
        Assert.Equal(contents, File.ReadAllText(backup.FullName));
        store.Save(settings);
        store.Load();
        Assert.Equal(SettingsLoadStatus.Ready, store.LastLoadStatus);
    }

    [Fact]
    public void BlocksSavingIfTheBackupCannotBeCreated()
    {
        // The existing filename fits within the Windows component limit, but the backup suffix does not.
        var path = Path.Combine(_directory.FullName, new string('s', 230) + ".json");
        File.WriteAllText(path, "{");
        var store = new SettingsStore(path);
        var failures = 0;
        store.SaveFailed += (_, _) => failures++;

        var settings = store.Load();
        store.Save(settings);

        Assert.Equal(SettingsLoadStatus.BackupFailed, store.LastLoadStatus);
        Assert.Equal(1, failures);
        Assert.Equal("{", File.ReadAllText(path));
    }

    [Fact]
    public void BlocksSavingAfterAReadFailureEvenWhenTheFileBecomesAccessible()
    {
        const string original = """{"launcherSettings":{"theme":"dark"}}""";
        File.WriteAllText(SettingsPath, original);
        var store = new SettingsStore(SettingsPath);
        var failures = 0;
        store.SaveFailed += (_, _) => failures++;

        LauncherSettings defaults;
        using (File.Open(SettingsPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            defaults = store.Load();
        }
        store.Save(defaults);

        Assert.Equal(SettingsLoadStatus.ReadFailed, store.LastLoadStatus);
        Assert.Equal(1, failures);
        Assert.Equal(original, File.ReadAllText(SettingsPath));
        Assert.Empty(_directory.GetFiles("settings.json.corrupted-*"));
        Assert.Equal(AppTheme.Dark, store.Load().LauncherSettingsOptions.Theme);
    }

    [Fact]
    public void SavesWithoutTouchingAnExistingTemporaryFile()
    {
        var oldTempPath = SettingsPath + ".tmp";
        File.WriteAllText(oldTempPath, "previous temporary file");
        var store = new SettingsStore(SettingsPath);
        var settings = store.Load();
        settings.LauncherSettingsOptions.Theme = AppTheme.Light;

        using (File.Open(oldTempPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            store.Save(settings);
        }

        Assert.Equal(AppTheme.Light, store.Load().LauncherSettingsOptions.Theme);
        Assert.Equal("previous temporary file", File.ReadAllText(oldTempPath));
        Assert.Single(_directory.GetFiles("*.tmp"));
    }

    [Fact]
    public void RemovesItsTemporaryFileIfReplacingTheSettingsFails()
    {
        const string original = "{}";
        File.WriteAllText(SettingsPath, original);
        var store = new SettingsStore(SettingsPath);
        var settings = store.Load();
        var failures = 0;
        store.SaveFailed += (_, _) => failures++;

        using (File.Open(SettingsPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            store.Save(settings);
        }

        Assert.Equal(1, failures);
        Assert.Equal(original, File.ReadAllText(SettingsPath));
        Assert.Empty(_directory.GetFiles("*.tmp"));
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
