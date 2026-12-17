using SessionLauncher.Core;

namespace SessionLauncher.SelfTest;

public sealed class SyncProgress<T> : IProgress<T>
{
    private readonly List<T> _items = new();

    public void Report(T value)
    {
        lock (_items)
        {
            _items.Add(value);
        }
    }

    public List<T> Snapshot()
    {
        lock (_items)
        {
            return new List<T>(_items);
        }
    }
}
