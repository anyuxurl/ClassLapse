using System.IO;
using TickLapse.Core;

namespace TickLapse.Tests;

public sealed class LegacyBrandMigrationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ticklapse-migration-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void Copies_existing_configuration_and_history_without_changing_photo_path_or_originals()
    {
        string legacy = LegacyBrandMigration.LegacyDataDirectory(_root);
        Directory.CreateDirectory(Path.Combine(legacy, "logs"));
        Directory.CreateDirectory(Path.Combine(legacy, "capture-journal"));
        const string configuration = "{\"Storage\":{\"OutputFolder\":\"D:\\\\existing-photos\"},\"AutoStartWithWindows\":false}";
        File.WriteAllText(Path.Combine(legacy, "config.json"), configuration);
        File.WriteAllText(Path.Combine(legacy, "config.json.bak.original"), "backup");
        File.WriteAllText(Path.Combine(legacy, "logs", "2026-12-31.log"), "old log");
        File.WriteAllText(Path.Combine(legacy, "capture-journal", "2026-12-31.jsonl"), "old capture");

        Assert.Empty(LegacyBrandMigration.CopyApplicationData(_root));

        string current = LegacyBrandMigration.DataDirectory(_root);
        Assert.Equal(configuration, File.ReadAllText(Path.Combine(current, "config.json")));
        Assert.Equal(configuration, File.ReadAllText(Path.Combine(legacy, "config.json")));
        Assert.Equal("backup", File.ReadAllText(Path.Combine(current, "config.json.bak.original")));
        Assert.Equal("old log", File.ReadAllText(Path.Combine(current, "logs", "2026-12-31.log")));
        Assert.Equal("old capture", File.ReadAllText(Path.Combine(current, "capture-journal", "2026-12-31.jsonl")));
        Assert.Equal(Path.Combine(current, "config.json"), LegacyBrandMigration.ResolveConfigPath(_root));
        Assert.Equal(@"D:\existing-photos", new ConfigStore(Path.Combine(current, "config.json")).Load().Storage.OutputFolder);
        Assert.False(new ConfigStore(Path.Combine(current, "config.json")).Load().AutoStartWithWindows);
    }

    [Fact]
    public void Repeated_migration_preserves_new_configuration_and_existing_history()
    {
        string legacy = LegacyBrandMigration.LegacyDataDirectory(_root);
        string current = LegacyBrandMigration.DataDirectory(_root);
        Directory.CreateDirectory(Path.Combine(legacy, "logs"));
        Directory.CreateDirectory(Path.Combine(current, "logs"));
        File.WriteAllText(Path.Combine(legacy, "config.json"), "old config");
        File.WriteAllText(Path.Combine(current, "config.json"), "new config");
        File.WriteAllText(Path.Combine(legacy, "logs", "same.log"), "old log");
        File.WriteAllText(Path.Combine(current, "logs", "same.log"), "new log");

        Assert.Empty(LegacyBrandMigration.CopyApplicationData(_root));
        Assert.Empty(LegacyBrandMigration.CopyApplicationData(_root));

        Assert.Equal("new config", File.ReadAllText(Path.Combine(current, "config.json")));
        Assert.Equal("new log", File.ReadAllText(Path.Combine(current, "logs", "same.log")));
        Assert.Empty(Directory.EnumerateFiles(current, "*.migration-*", SearchOption.AllDirectories));
    }

    [Fact]
    public void Failed_copy_reports_error_and_keeps_original_configuration_available()
    {
        string legacy = LegacyBrandMigration.LegacyDataDirectory(_root);
        Directory.CreateDirectory(legacy);
        string original = Path.Combine(legacy, "config.json");
        File.WriteAllText(original, "original configuration");
        // A regular file at the new directory path makes migration fail on Windows and Linux.
        File.WriteAllText(LegacyBrandMigration.DataDirectory(_root), "blocked directory");

        Assert.NotEmpty(LegacyBrandMigration.CopyApplicationData(_root));

        Assert.Equal(original, LegacyBrandMigration.ResolveConfigPath(_root));
        Assert.Equal("original configuration", File.ReadAllText(original));
    }

    [Fact]
    public void Fresh_installation_uses_new_configuration_path_without_creating_legacy_data()
    {
        Assert.Empty(LegacyBrandMigration.CopyApplicationData(_root));
        Assert.Equal(Path.Combine(LegacyBrandMigration.DataDirectory(_root), "config.json"), LegacyBrandMigration.ResolveConfigPath(_root));
        Assert.False(Directory.Exists(LegacyBrandMigration.LegacyDataDirectory(_root)));
    }
}
