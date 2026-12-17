using SessionLauncher.Core;

namespace SessionLauncher.SelfTest;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        "session-launcher-selftest",
        Guid.NewGuid().ToString("N"));

    private string SettingsPath => Path.Combine(_directory, "settings.json");

    public void Run()
    {
        Directory.CreateDirectory(_directory);
        LoadMissingFileReturnsDefaultSettings();
        SaveThenLoadRoundTripsAllFields();
        LoadCorruptedFileReturnsDefaultSettings();
        LaunchDelayMsIsClampedToValidRange();
    }

    private void LoadMissingFileReturnsDefaultSettings()
    {
        var settings = new SettingsStore(SettingsPath).Load();

        Assert.Equal(0, settings.Apps.Count, "liste vide par défaut");
        Assert.Equal(1500, settings.LaunchDelayMs, "délai par défaut");
    }

    private void SaveThenLoadRoundTripsAllFields()
    {
        var store = new SettingsStore(SettingsPath);
        var settings = new AppSettings
        {
            LaunchDelayMs = 3000,
            ChildWatchSeconds = 20,
            Apps =
            {
                new AppEntry
                {
                    Name = "Navigateur",
                    ExecutablePath = @"C:\Program Files\Firefox\firefox.exe",
                    Arguments = "-P travail",
                    WorkingDirectory = @"C:\Program Files\Firefox",
                    Enabled = false,
                    WatchChildren = false,
                },
            },
        };

        store.Save(settings);
        var loaded = new SettingsStore(SettingsPath).Load();

        Assert.Equal(3000, loaded.LaunchDelayMs, "délai restitué");
        Assert.Equal(20, loaded.ChildWatchSeconds, "durée de surveillance restituée");
        Assert.Equal(1, loaded.Apps.Count, "une application restituée");
        Assert.Equal("Navigateur", loaded.Apps[0].Name, "nom restitué");
        Assert.Equal(@"C:\Program Files\Firefox\firefox.exe", loaded.Apps[0].ExecutablePath, "chemin restitué");
        Assert.Equal("-P travail", loaded.Apps[0].Arguments, "arguments restitués");
        Assert.True(!loaded.Apps[0].Enabled, "case activée restituée");
        Assert.True(!loaded.Apps[0].WatchChildren, "surveillance restituée");
    }

    private void LoadCorruptedFileReturnsDefaultSettings()
    {
        File.WriteAllText(SettingsPath, "{ ceci n'est pas du json");

        var settings = new SettingsStore(SettingsPath).Load();

        Assert.Equal(0, settings.Apps.Count, "fichier corrompu toléré");
    }

    private void LaunchDelayMsIsClampedToValidRange()
    {
        var settings = new AppSettings { LaunchDelayMs = -50 };

        Assert.Equal(0, settings.LaunchDelayMs, "délai négatif ramené à 0");

        settings.LaunchDelayMs = 999999;

        Assert.Equal(AppSettings.MaxLaunchDelayMs, settings.LaunchDelayMs, "délai plafonné");
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
