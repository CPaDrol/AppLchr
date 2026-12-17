namespace SessionLauncher.Core;

public sealed record ProcessLaunchResult(int? ProcessId, string? Error);

public sealed record ProcessInfo(int ProcessId, int ParentProcessId, string Name);

public interface IProcessRunner
{
    ProcessLaunchResult Start(AppEntry app);

    IReadOnlyList<ProcessInfo> GetRunningProcesses();

    bool KillTree(int processId);

    bool IsRunning(int processId);
}

public sealed record LaunchProgress(int Index, int Total, string AppName, bool Started, string? Error);

public sealed record KillProgress(string AppName, bool Killed, string? Error);

public sealed class ProcessGroup
{
    public ProcessGroup(AppEntry app)
    {
        App = app;
    }

    public AppEntry App { get; }

    public DateTime StartedAt { get; } = DateTime.Now;

    private readonly object _lock = new();

    private readonly HashSet<int> _processIds = new();

    public void AddProcessId(int processId)
    {
        lock (_lock)
        {
            _processIds.Add(processId);
        }
    }

    public List<int> GetProcessIds()
    {
        lock (_lock)
        {
            return _processIds.ToList();
        }
    }

    public bool ContainsProcessId(int processId)
    {
        lock (_lock)
        {
            return _processIds.Contains(processId);
        }
    }
}
