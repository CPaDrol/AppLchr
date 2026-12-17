using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace SessionLauncher.Core;

public sealed class AppEntry : INotifyPropertyChanged
{
    private string _name = string.Empty;
    private string _executablePath = string.Empty;
    private string _arguments = string.Empty;
    private string _workingDirectory = string.Empty;
    private bool _enabled = true;
    private bool _watchChildren = true;
    private bool _launchInBackground;

    public event PropertyChangedEventHandler? PropertyChanged;

    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name
    {
        get => _name;
        set => SetField(ref _name, value);
    }

    public string ExecutablePath
    {
        get => _executablePath;
        set
        {
            if (SetField(ref _executablePath, value))
            {
                OnPropertyChanged(nameof(PathAndArguments));
            }
        }
    }

    public string Arguments
    {
        get => _arguments;
        set
        {
            if (SetField(ref _arguments, value))
            {
                OnPropertyChanged(nameof(PathAndArguments));
            }
        }
    }

    public string WorkingDirectory
    {
        get => _workingDirectory;
        set => SetField(ref _workingDirectory, value);
    }

    public bool Enabled
    {
        get => _enabled;
        set => SetField(ref _enabled, value);
    }

    public bool WatchChildren
    {
        get => _watchChildren;
        set => SetField(ref _watchChildren, value);
    }

    public bool LaunchInBackground
    {
        get => _launchInBackground;
        set => SetField(ref _launchInBackground, value);
    }

    public string PathAndArguments => string.IsNullOrWhiteSpace(Arguments)
        ? ExecutablePath
        : ExecutablePath + "   —   " + Arguments;

    public AppEntry Clone() => new()
    {
        Id = Id,
        Name = Name,
        ExecutablePath = ExecutablePath,
        Arguments = Arguments,
        WorkingDirectory = WorkingDirectory,
        Enabled = Enabled,
        WatchChildren = WatchChildren,
        LaunchInBackground = LaunchInBackground,
    };

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}

public sealed class Profile : INotifyPropertyChanged
{
    private string _name = string.Empty;

    public event PropertyChangedEventHandler? PropertyChanged;

    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name
    {
        get => _name;
        set => SetField(ref _name, value);
    }

    public List<AppEntry> Apps { get; set; } = new();

    public Profile Clone() => new()
    {
        Id = Id,
        Name = Name,
        Apps = Apps.Select(a => a.Clone()).ToList(),
    };

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}

public sealed class AppSettings
{
    public const int MinLaunchDelayMs = 0;
    public const int MaxLaunchDelayMs = 60000;

    public static readonly string[] DefaultProfileNames = { "Travail", "Jeu", "Autre" };

    private int _launchDelayMs = 1500;

    public int LaunchDelayMs
    {
        get => _launchDelayMs;
        set => _launchDelayMs = Math.Clamp(value, MinLaunchDelayMs, MaxLaunchDelayMs);
    }

    private int _childWatchSeconds = 10;

    public int ChildWatchSeconds
    {
        get => _childWatchSeconds;
        set => _childWatchSeconds = Math.Clamp(value, 0, 120);
    }

    public List<Profile> Profiles { get; set; } = new();

    public Guid? ActiveProfileId { get; set; }

    public List<AppEntry>? Apps { get; set; }

    public Profile? ActiveProfile =>
        Profiles.FirstOrDefault(p => p.Id == ActiveProfileId) ?? Profiles.FirstOrDefault();

    public void EnsureDefaults()
    {
        if (Profiles.Count == 0)
        {
            if (Apps is { Count: > 0 })
            {
                Profiles.Add(new Profile { Name = "Général", Apps = Apps });
            }
            else
            {
                foreach (var name in DefaultProfileNames)
                {
                    Profiles.Add(new Profile { Name = name });
                }
            }
        }

        if (ActiveProfileId is null || Profiles.All(p => p.Id != ActiveProfileId))
        {
            ActiveProfileId = Profiles[0].Id;
        }

        Apps = null;
    }

    public AppSettings Clone() => new()
    {
        LaunchDelayMs = LaunchDelayMs,
        ChildWatchSeconds = ChildWatchSeconds,
        Profiles = Profiles.Select(p => p.Clone()).ToList(),
        ActiveProfileId = ActiveProfileId,
        Apps = Apps?.Select(a => a.Clone()).ToList(),
    };
}
