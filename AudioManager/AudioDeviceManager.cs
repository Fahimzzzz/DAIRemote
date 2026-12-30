using System.Runtime.Versioning;

namespace AudioManager;

[SupportedOSPlatform("windows")]
public sealed class AudioDeviceManager : IDisposable
{
    private static AudioDeviceManager? instance;
    private static object? instanceLock;

    private readonly object gate = new();
    private readonly IAudioBackend backend;
    private IReadOnlyList<AudioDevice> devices = [];
    private string? defaultId;
    private bool disposed;

    /// <summary>Fires on a background or caller thread. UI subscribers must marshal.</summary>
    public event Action<IReadOnlyList<string>>? AudioDevicesUpdated;

    public AudioDeviceManager(IAudioBackend backend)
    {
        this.backend = backend ?? throw new ArgumentNullException(nameof(backend));
        this.backend.DevicesChanged += RefreshAudioDeviceSubscriptions;
        RefreshAudioDeviceSubscriptions();
    }

    public static AudioDeviceManager GetInstance() =>
        LazyInitializer.EnsureInitialized(ref instance, ref instanceLock,
            () => new AudioDeviceManager(new NAudioBackend()));

    public IReadOnlyList<string> ActiveDeviceNames
    {
        get { lock (gate) return Names(); }
    }

    public string? DefaultDeviceName
    {
        get { lock (gate) return devices.FirstOrDefault(d => d.Id == defaultId)?.Name; }
    }

    public bool IsMuted => backend.IsMuted;

    /// <summary>Reloads the snapshot. Raises the event only if the devices or the default changed.</summary>
    public void RefreshAudioDeviceSubscriptions()
    {
        IReadOnlyList<string> names;
        lock (gate)
        {
            if (disposed) return;
            var latest = backend.GetActiveDevices();
            var latestDefault = backend.DefaultDeviceId;
            if (latestDefault == defaultId && latest.SequenceEqual(devices)) return;
            (devices, defaultId) = (latest, latestDefault);
            names = Names();
        }

        AudioDevicesUpdated?.Invoke(names);
    }

    public void SetDefaultAudioDevice(string deviceName)
    {
        AudioDevice? match;
        lock (gate)
        {
            if (disposed) return;
            match = devices.FirstOrDefault(d => d.Name == deviceName);
        }

        if (match is not null) SwitchTo(match.Id);
    }

    public void CycleAudioDevice()
    {
        string next;
        lock (gate)
        {
            if (disposed || devices.Count <= 1) return;
            int current = -1;
            for (int i = 0; i < devices.Count; i++)
            {
                if (devices[i].Id == defaultId)
                {
                    current = i;
                    break;
                }
            }
            next = devices[(current + 1) % devices.Count].Id; // Unknown default (-1) selects the first.
        }

        SwitchTo(next);
    }

    private void SwitchTo(string id)
    {
        lock (gate)
        {
            if (disposed || string.IsNullOrWhiteSpace(id) || id == defaultId) return;
        }

        backend.SetDefault(id);
    }

    public double GetVolume() => backend.Volume;

    public void SetVolume(double volume) => backend.Volume = Math.Clamp(volume, 0, 100);

    public void IncreaseVolume(int increment = 1)
    {
        if (increment > 0) SetVolume(GetVolume() + increment);
    }

    public void DecreaseVolume(int decrement = 1)
    {
        if (decrement > 0) SetVolume(GetVolume() - decrement);
    }

    public void ToggleAudioMute() => backend.IsMuted = !backend.IsMuted;

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
        }

        backend.DevicesChanged -= RefreshAudioDeviceSubscriptions;
        backend.Dispose();
    }

    private IReadOnlyList<string> Names() => devices.Select(d => d.Name).ToList();
}