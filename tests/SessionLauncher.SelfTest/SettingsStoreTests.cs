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
        LoadMissingFileReturnsDefaultProfiles();
        LegacyFileIsMigratedToGeneralProfile();
        SaveThenLoadRoundTripsProfiles();
        LoadCorruptedFileReturnsDefaultSettings();
        LaunchDelayMsIsClampedToValidRange();
    }

    private void LoadMissingFileReturnsDefaultProfiles()
    {
        var settings = new SettingsStore(SettingsPath).Load();

        Assert.Equal(3, settings.Profiles.Count, "trois profils par défaut");
        Assert.Equal("Travail", settings.Profiles[0].Name, "premier profil Travail");
        Assert.Equal("Jeu", settings.Profiles[1].Name, "second profil Jeu");
        Assert.Equal("Autre", settings.Profiles[2].Name, "troisième profil Autre");
        Assert.Equal(settings.Profiles[0].Id, settings.ActiveProfileId, "profil actif défini");
        Assert.True(settings.ActiveProfile is not null, "profil actif accessible");
    }

    private void LegacyFileIsMigratedToGeneralProfile()
    {
        File.WriteAllText(SettingsPath, """
        {
          "LaunchDelayMs": 2500,
          "Apps": [
            {
              "Id": "11111111-1111-1111-1111-111111111111",
              "Name": "Navigateur",
              "ExecutablePath": "C:\\Program Files\\Firefox\\firefox.exe",
              "Arguments": "",
              "WorkingDirectory": "",
              "Enabled": true,
              "WatchChildren": true
            }
          ]
        }
        """);

        var settings = new SettingsStore(SettingsPath).Load();

        Assert.Equal(1, settings.Profiles.Count, "un seul profil après migration");
        Assert.Equal("Général", settings.Profiles[0].Name, "profil migré nommé Général");
        Assert.Equal(2500, settings.LaunchDelayMs, "délai conservé");
        var app = AssertSingle(settings.Profiles[0].Apps, "application migrée");
        Assert.Equal("Navigateur", app.Name, "nom de l'application migrée");
        Assert.True(settings.ActiveProfileId == settings.Profiles[0].Id, "profil migré actif");
    }

    private void SaveThenLoadRoundTripsProfiles()
    {
        var store = new SettingsStore(SettingsPath);
        var profileJeu = new Profile
        {
            Name = "Jeu",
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
        var settings = new AppSettings
        {
            LaunchDelayMs = 3000,
            ChildWatchSeconds = 20,
            Profiles = { profileJeu, new Profile { Name = "Travail" } },
            ActiveProfileId = profileJeu.Id,
        };

        store.Save(settings);
        var loaded = new SettingsStore(SettingsPath).Load();

        Assert.Equal(3000, loaded.LaunchDelayMs, "délai restitué");
        Assert.Equal(20, loaded.ChildWatchSeconds, "durée de surveillance restituée");
        Assert.Equal(2, loaded.Profiles.Count, "deux profils restitués");
        Assert.Equal("Jeu", loaded.Profiles[0].Name, "nom du profil restitué");
        Assert.Equal(profileJeu.Id, loaded.ActiveProfileId, "profil actif restitué");
        var app = AssertSingle(loaded.Profiles[0].Apps, "application restituée");
        Assert.Equal("Steam", app.Name, "nom de l'application restitué");
        Assert.Equal("-silent", app.Arguments, "arguments restitués");
        Assert.True(!app.WatchChildren, "surveillance restituée");
        Assert.True(app.LaunchInBackground, "lancement en arrière-plan restitué");
        Assert.True(loaded.Apps is null, "champ hérité non sérialisé");
    }

    private void LoadCorruptedFileReturnsDefaultSettings()
    {
        File.WriteAllText(SettingsPath, "{ ceci n'est pas du json");

        var settings = new SettingsStore(SettingsPath).Load();

        Assert.Equal(3, settings.Profiles.Count, "fichier corrompu toléré, profils par défaut");
    }

    private void LaunchDelayMsIsClampedToValidRange()
    {
        var settings = new AppSettings { LaunchDelayMs = -50 };

        Assert.Equal(0, settings.LaunchDelayMs, "délai négatif ramené à 0");

        settings.LaunchDelayMs = 999999;

        Assert.Equal(AppSettings.MaxLaunchDelayMs, settings.LaunchDelayMs, "délai plafonné");
    }

    private static AppEntry AssertSingle(List<AppEntry> list, string message)
    {
        Assert.Equal(1, list.Count, message);
        return list[0];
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
