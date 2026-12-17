namespace SessionLauncher.SelfTest;

public static class Assert
{
    public static void True(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException("Échec : " + message);
        }
    }

    public static void Equal<T>(T expected, T actual, string message)
    {
        if (!Equals(expected, actual))
        {
            throw new InvalidOperationException($"Échec : {message} (attendu {expected}, obtenu {actual})");
        }
    }

    public static void All<T>(IEnumerable<T> items, Func<T, bool> predicate, string message)
    {
        if (!items.All(predicate))
        {
            throw new InvalidOperationException("Échec : " + message);
        }
    }
}
