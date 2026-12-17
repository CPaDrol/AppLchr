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
        FlatFileLoads();
        ProfilesFileIsMigratedToActiveProfileApps();
        SaveThenLoadRoundTripsAllFields();
        LoadCorruptedFileReturnsDefaultSettings();
        LaunchDelayMsIsClampedToValidRange();
    }

    private void LoadMissingFileReturnsDefaultSettings()
    {
        var settings = new SettingsStore(SettingsPath).Load();

        Assert.Equal(0, settings.Apps.Count, "liste vide par défaut");
        Assert.Equal(1500, settings.LaunchDelayMs, "délai par défaut");
        Assert.Equal(10, settings.ChildWatchSeconds, "surveillance par défaut");
    }

    private void FlatFileLoads()
    {
        File.WriteAllText(SettingsPath, """
        {
          "LaunchDelayMs": 2500,
          "Apps": [
            {
              "Id": "11111111-1111-1111-1111-111111111111",
              "Name": "Navigateur",
              "ExecutablePath": "C:\\Program Files\\Firefox\\firefox.exe",
              "Enabled": true
            }
          ]
        }
        """);

        var settings = new SettingsStore(SettingsPath).Load();

        Assert.Equal(2500, settings.LaunchDelayMs, "délai conservé");
        Assert.Equal(1, settings.Apps.Count, "application chargée");
        Assert.Equal("Navigateur", settings.Apps[0].Name, "nom de l'application");
    }

    private void ProfilesFileIsMigratedToActiveProfileApps()
    {
        File.WriteAllText(SettingsPath, """
        {
          "LaunchDelayMs": 3000,
          "ActiveProfileId": "22222222-2222-2222-2222-222222222222",
          "Profiles": [
            {
              "Id": "11111111-1111-1111-1111-111111111111",
              "Name": "Travail",
              "Apps": [
                { "Id": "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa", "Name": "Bloc-notes", "ExecutablePath": "C:\\Windows\\notepad.exe" }
              ]
            },
            {
              "Id": "22222222-2222-2222-2222-222222222222",
              "Name": "Jeu",
              "Apps": [
                { "Id": "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb", "Name": "Steam", "ExecutablePath": "C:\\Steam\\steam.exe" }
              ]
            }
          ]
        }
        """);

        var settings = new SettingsStore(SettingsPath).Load();

        Assert.Equal(3000, settings.LaunchDelayMs, "délai conservé");
        Assert.Equal(1, settings.Apps.Count, "applications du profil actif uniquement");
        Assert.Equal("Steam", settings.Apps[0].Name, "profil actif = Jeu");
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
                    Name = "Steam",
                    ExecutablePath = @"C:\Program Files (x86)\Steam\steam.exe",
                    Arguments = "-silent",
                    Enabled = true,
                    WatchChildren = false,
                    LaunchInBackground = true,
                },
            },
        };

        store.Save(settings);
        var loaded = new SettingsStore(SettingsPath).Load();

        Assert.Equal(3000, loaded.LaunchDelayMs, "délai restitué");
        Assert.Equal(20, loaded.ChildWatchSeconds, "durée de surveillance restituée");
        Assert.Equal(1, loaded.Apps.Count, "application restituée");
        var app = loaded.Apps[0];
        Assert.Equal("Steam", app.Name, "nom restitué");
        Assert.Equal(@"C:\Program Files (x86)\Steam\steam.exe", app.ExecutablePath, "chemin restitué");
        Assert.Equal("-silent", app.Arguments, "arguments restitués");
        Assert.True(app.Enabled, "état coché restitué");
        Assert.True(!app.WatchChildren, "surveillance restituée");
        Assert.True(app.LaunchInBackground, "lancement en arrière-plan restitué");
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
