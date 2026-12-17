using System.Text.Json;
using System.Text.Json.Serialization;

namespace SessionLauncher.Core;

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly string _settingsPath;

    public SettingsStore(string? settingsPath = null)
    {
        _settingsPath = settingsPath ?? ResolveDefaultSettingsPath();
    }

    public string SettingsPath => _settingsPath;

    public static string ResolveDefaultSettingsPath()
    {
        var exeDirectory = GetExecutableDirectory();
        if (exeDirectory is not null && IsDirectoryWritable(exeDirectory))
        {
            return Path.Combine(exeDirectory, "session-launcher.json");
        }

        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, "SessionLauncher", "session-launcher.json");
    }

    public AppSettings Load()
    {
        AppSettings? settings = null;
        try
        {
            if (File.Exists(_settingsPath))
            {
                using var stream = File.OpenRead(_settingsPath);
                settings = JsonSerializer.Deserialize<AppSettings>(stream, SerializerOptions);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            settings = null;
        }

        settings ??= new AppSettings();
        settings.EnsureDefaults();
        return settings;
    }

    public void Save(AppSettings settings)
    {
        var directory = Path.GetDirectoryName(_settingsPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = _settingsPath + ".tmp";
        using (var stream = File.Create(tempPath))
        {
            JsonSerializer.Serialize(stream, settings, SerializerOptions);
        }

        File.Move(tempPath, _settingsPath, overwrite: true);
    }

    private static string? GetExecutableDirectory()
    {
        try
        {
            return Path.GetDirectoryName(Environment.ProcessPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or System.Security.SecurityException)
        {
            return null;
        }
    }

    private static bool IsDirectoryWritable(string directory)
    {
        try
        {
            var probe = Path.Combine(directory, ".session-launcher-write-test");
            using (File.Create(probe))
            {
            }

            File.Delete(probe);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return false;
        }
    }
}
