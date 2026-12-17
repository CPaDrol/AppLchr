using SessionLauncher.Core;

namespace SessionLauncher.SelfTest;

public static class SessionManagerTests
{
    private static AppSettings Settings(int delayMs = 0, int watchSeconds = 0) => new()
    {
        LaunchDelayMs = delayMs,
        ChildWatchSeconds = watchSeconds,
    };

    private static AppEntry App(string name, Guid? id = null) => new()
    {
        Name = name,
        ExecutablePath = @"C:\Apps\" + name + ".exe",
        Id = id ?? Guid.NewGuid(),
    };

    private static List<LaunchProgress> Launch(SessionManager manager, IReadOnlyList<AppEntry> apps, AppSettings settings)
    {
        var progress = new SyncProgress<LaunchProgress>();
        manager.StartSession(apps, settings, progress);
        return progress.Snapshot();
    }

    private static void WaitFor(Func<int> actual, int expected, string message)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline)
        {
            if (actual() >= expected)
            {
                return;
            }

            Thread.Sleep(100);
        }

        Assert.Equal(expected, actual(), message);
    }

    public static void LaunchesAllEnabledAppsAndTracksRootPids()
    {
        var runner = new FakeProcessRunner { OnStart = app => new ProcessLaunchResult(100 + app.Name.Length, null) };
        var manager = new SessionManager(runner);

        var progress = Launch(manager, new List<AppEntry> { App("un"), App("deux") }, Settings());

        Assert.Equal(2, runner.Started.Count, "deux applications démarrées");
        Assert.Equal(2, manager.TrackedProcessCount, "deux processus suivis");
        Assert.All(progress, p => p.Started, "tous les lancements réussis");
    }

    public static void ReportsErrorForFailedLaunchAndContinues()
    {
        var runner = new FakeProcessRunner
        {
            OnStart = app => app.Name == "cassé"
                ? new ProcessLaunchResult(null, "introuvable")
                : new ProcessLaunchResult(42, null),
        };
        var manager = new SessionManager(runner);

        var progress = Launch(manager, new List<AppEntry> { App("cassé"), App("ok") }, Settings());

        Assert.Equal(2, progress.Count, "deux rapports de progression");
        Assert.True(!progress[0].Started, "le premier lancement échoué");
        Assert.Equal("introuvable", progress[0].Error, "message d'erreur transmis");
        Assert.True(progress[1].Started, "le second lancement réussi");
        Assert.Equal(1, manager.TrackedProcessCount, "un seul processus suivi");
    }

    public static void RelatedChildProcessesAreTracked()
    {
        var runner = new FakeProcessRunner
        {
            OnStart = _ => new ProcessLaunchResult(1, null),
            OnGetRunningProcesses = () => new[]
            {
                new ProcessInfo(1, 0, "racine.exe"),
                new ProcessInfo(2, 1, "enfant.exe"),
                new ProcessInfo(3, 2, "petit-enfant.exe"),
                new ProcessInfo(4, 999, "hors-session.exe"),
            },
        };
        var manager = new SessionManager(runner);

        Launch(manager, new List<AppEntry> { App("un") }, Settings(watchSeconds: 2));

        WaitFor(() => manager.TrackedProcessCount, 3, "racine + enfants suivis, processus externe ignoré");
    }

    public static void SameAppRelaunchedGroupsPidsUnderSameApp()
    {
        var nextId = 10;
        var runner = new FakeProcessRunner { OnStart = _ => new ProcessLaunchResult(nextId++, null) };
        var manager = new SessionManager(runner);
        var app = App("récurrent", Guid.NewGuid());

        Launch(manager, new List<AppEntry> { app }, Settings());
        Launch(manager, new List<AppEntry> { app }, Settings());

        Assert.Equal(1, manager.TrackedGroupNames.Count, "un seul groupe pour l'application relancée");
        Assert.Equal(2, manager.TrackedProcessCount, "deux PID regroupés");
    }

    public static void EndSessionKillsEveryTrackedProcessAndClearsSession()
    {
        var runner = new FakeProcessRunner
        {
            OnStart = app => new ProcessLaunchResult(app.Name.Length, null),
        };
        var manager = new SessionManager(runner);

        Launch(manager, new List<AppEntry> { App("aa"), App("bbb") }, Settings(watchSeconds: 1));
        var results = manager.EndSession();

        Assert.Equal(2, results.Count, "deux groupes fermés");
        Assert.All(results, r => r.Killed, "toutes les fermetures réussies");
        Assert.Equal(2, runner.Killed.Count, "deux PID tués");
        Assert.True(!manager.IsSessionActive, "session vidée");
        Assert.Equal(0, manager.TrackedProcessCount, "plus aucun processus suivi");
    }

    public static void EndSessionReportsProcessesThatCouldNotBeKilled()
    {
        var runner = new FakeProcessRunner
        {
            OnStart = _ => new ProcessLaunchResult(7, null),
            OnKillTree = _ => false,
            OnIsRunning = _ => true,
        };
        var manager = new SessionManager(runner);

        Launch(manager, new List<AppEntry> { App("bloqué") }, Settings());
        var results = manager.EndSession();

        Assert.Equal(1, results.Count, "un seul groupe");
        Assert.True(!results[0].Killed, "fermeture signalée en échec");
        Assert.True(results[0].Error!.Contains("PID 7"), "erreur mentionne le PID");
    }
}
