using SessionLauncher.SelfTest;

var failures = new List<string>();
var tests = new (string Name, Action Run)[]
{
    ("Session : lancement de toutes les applications", SessionManagerTests.LaunchesAllEnabledAppsAndTracksRootPids),
    ("Session : erreur de lancement signalée, la suite continue", SessionManagerTests.ReportsErrorForFailedLaunchAndContinues),
    ("Session : processus enfants liés suivis", SessionManagerTests.RelatedChildProcessesAreTracked),
    ("Session : relance d'une même application regroupée", SessionManagerTests.SameAppRelaunchedGroupsPidsUnderSameApp),
    ("Session : fermeture de tous les processus suivis", SessionManagerTests.EndSessionKillsEveryTrackedProcessAndClearsSession),
    ("Session : fermeture impossible signalée", SessionManagerTests.EndSessionReportsProcessesThatCouldNotBeKilled),
    ("Réglages : fichier absent", () => new SettingsStoreTests().Run()),
};

var passed = 0;
foreach (var (name, run) in tests)
{
    try
    {
        run();
        passed++;
        Console.WriteLine("[OK]   " + name);
    }
    catch (Exception ex)
    {
        failures.Add(name + " — " + ex.Message);
        Console.WriteLine("[ÉCHEC] " + name);
        Console.WriteLine("        " + ex.Message);
    }
}

Console.WriteLine();
Console.WriteLine($"{passed}/{tests.Length} tests réussis.");

if (failures.Count > 0)
{
    Console.Error.WriteLine("Échecs :");
    foreach (var failure in failures)
    {
        Console.Error.WriteLine("  - " + failure);
    }

    return 1;
}

return 0;
