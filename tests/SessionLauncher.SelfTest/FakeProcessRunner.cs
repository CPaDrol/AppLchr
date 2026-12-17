using SessionLauncher.Core;

namespace SessionLauncher.SelfTest;

public sealed class FakeProcessRunner : IProcessRunner
{
    public Func<AppEntry, ProcessLaunchResult> OnStart { get; set; } = _ => new ProcessLaunchResult(1000, null);

    public Func<IReadOnlyList<ProcessInfo>> OnGetRunningProcesses { get; set; } = () => Array.Empty<ProcessInfo>();

    public Func<int, bool> OnKillTree { get; set; } = _ => true;

    public Func<int, bool> OnIsRunning { get; set; } = _ => false;

    public List<AppEntry> Started { get; } = new();

    public List<int> Killed { get; } = new();

    public ProcessLaunchResult Start(AppEntry app)
    {
        Started.Add(app);
        return OnStart(app);
    }

    public IReadOnlyList<ProcessInfo> GetRunningProcesses() => OnGetRunningProcesses();

    public bool KillTree(int processId)
    {
        Killed.Add(processId);
        return OnKillTree(processId);
    }

    public bool IsRunning(int processId) => OnIsRunning(processId);
}
