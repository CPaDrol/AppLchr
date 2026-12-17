namespace SessionLauncher.Core;

public sealed class SessionManager
{
    private readonly IProcessRunner _processRunner;
    private readonly object _lock = new();
    private readonly List<ProcessGroup> _groups = new();
    private readonly List<CancellationTokenSource> _watchers = new();

    public SessionManager(IProcessRunner processRunner)
    {
        _processRunner = processRunner;
    }

    public bool IsSessionActive
    {
        get
        {
            lock (_lock)
            {
                return _groups.Count > 0;
            }
        }
    }

    public int TrackedProcessCount
    {
        get
        {
            lock (_lock)
            {
                return _groups.Sum(g => g.GetProcessIds().Count);
            }
        }
    }

    public IReadOnlyList<string> TrackedGroupNames
    {
        get
        {
            lock (_lock)
            {
                return _groups.Select(g => g.App.Name).ToList();
            }
        }
    }

    public void StartSession(IReadOnlyList<AppEntry> apps, AppSettings settings, IProgress<LaunchProgress> progress)
    {
        var total = apps.Count;
        for (var index = 0; index < total; index++)
        {
            var app = apps[index];
            var result = _processRunner.Start(app);
            if (result.ProcessId is int processId)
            {
                var group = RegisterLaunch(app, processId);
                StartChildWatcher(group, processId, settings.ChildWatchSeconds);
                progress.Report(new LaunchProgress(index + 1, total, app.Name, true, null));
            }
            else
            {
                progress.Report(new LaunchProgress(index + 1, total, app.Name, false, result.Error));
            }

            if (index < total - 1 && settings.LaunchDelayMs > 0)
            {
                Thread.Sleep(settings.LaunchDelayMs);
            }
        }
    }

    public List<KillProgress> EndSession(IProgress<KillProgress>? progress = null)
    {
        StopChildWatchers();

        List<ProcessGroup> groups;
        lock (_lock)
        {
            groups = new List<ProcessGroup>(_groups);
            _groups.Clear();
        }

        var results = new List<KillProgress>();
        foreach (var group in groups)
        {
            var errors = new List<string>();
            foreach (var processId in group.GetProcessIds())
            {
                try
                {
                    if (!_processRunner.KillTree(processId) && _processRunner.IsRunning(processId))
                    {
                        errors.Add($"PID {processId}");
                    }
                }
                catch (Exception ex)
                {
                    errors.Add($"PID {processId} : {ex.Message}");
                }
            }

            var result = new KillProgress(group.App.Name, errors.Count == 0, errors.Count == 0 ? null : string.Join(", ", errors));
            results.Add(result);
            progress?.Report(result);
        }

        return results;
    }

    private ProcessGroup RegisterLaunch(AppEntry app, int rootProcessId)
    {
        lock (_lock)
        {
            var existing = _groups.FirstOrDefault(g => g.App.Id == app.Id);
            if (existing is null)
            {
                existing = new ProcessGroup(app);
                _groups.Add(existing);
            }

            existing.AddProcessId(rootProcessId);
            return existing;
        }
    }

    private void StartChildWatcher(ProcessGroup group, int rootProcessId, int watchSeconds)
    {
        if (watchSeconds <= 0 || !group.App.WatchChildren)
        {
            return;
        }

        var watcher = new CancellationTokenSource();
        lock (_lock)
        {
            _watchers.Add(watcher);
        }

        var knownRoots = new HashSet<int> { rootProcessId };
        Task.Run(async () =>
        {
            try
            {
                for (var elapsed = 0; elapsed < watchSeconds; elapsed++)
                {
                    await Task.Delay(1000, watcher.Token).ConfigureAwait(false);

                    var snapshot = _processRunner.GetRunningProcesses();
                    var childrenByParent = snapshot
                        .GroupBy(p => p.ParentProcessId)
                        .ToDictionary(g => g.Key, g => g.ToList());

                    var discovered = new List<ProcessInfo>();
                    var visited = new HashSet<int>(knownRoots);
                    var toVisit = new Queue<int>(knownRoots);
                    while (toVisit.Count > 0)
                    {
                        if (!childrenByParent.TryGetValue(toVisit.Dequeue(), out var children))
                        {
                            continue;
                        }

                        foreach (var child in children)
                        {
                            if (visited.Add(child.ProcessId))
                            {
                                discovered.Add(child);
                                toVisit.Enqueue(child.ProcessId);
                            }
                        }
                    }

                    foreach (var process in discovered)
                    {
                        group.AddProcessId(process.ProcessId);
                        knownRoots.Add(process.ProcessId);
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
        }, watcher.Token);
    }

    private void StopChildWatchers()
    {
        lock (_lock)
        {
            foreach (var watcher in _watchers)
            {
                watcher.Cancel();
            }

            _watchers.Clear();
        }
    }
}
