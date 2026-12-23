using AudioSwitcher.AudioApi;
using AudioSwitcher.AudioApi.CoreAudio;
using AudioSwitcher.AudioApi.Observables;

namespace AudioManager;

public interface IAudioDeviceManager : IDisposable
{
    event Action<IReadOnlyList<string>>? AudioDevicesUpdated;
    IReadOnlyList<string> ActiveDeviceNames { get; }
    CoreAudioDevice? GetDefaultAudioDevice();
    void SetDefaultAudioDevice(CoreAudioDevice audioDevice);
    void SetDefaultAudioDevice(string deviceFullName);
    void SetVolume(double volume);
    double GetVolume();
    void IncreaseVolume(int increment = 1);
    void DecreaseVolume(int decrement = 1);
    void SetAudioMute(bool mute = true);
    void ToggleAudioMute();
    void CycleAudioDevice();
    void RefreshAudioDeviceSubscriptions();
}

public class AudioDeviceManager : IAudioDeviceManager
{
    private static readonly object InstanceLock = new();
    private static AudioDeviceManager? instance;

    private readonly object gate = new();
    private readonly CoreAudioController audioController;
    private readonly List<IDisposable> deviceSubscriptions = new();
    private readonly IDisposable? defaultDeviceSubscription;

    private CoreAudioDevice? defaultAudioDevice;
    private List<CoreAudioDevice> audioDevices = new();
    private bool disposed;

    public event Action<IReadOnlyList<string>>? AudioDevicesUpdated;

    public AudioDeviceManager()
    {
        // Initialize CoreAudioController, which combs through
        // all the available audio sources, hence the slow
        // initialization.
        audioController = new CoreAudioController();

        // Subscribe to default device changes
        defaultDeviceSubscription = audioController.AudioDeviceChanged.Subscribe(OnDefaultDeviceChanged);

        // Set the initial values for variables needed for functions
        lock (gate)
        {
            SetAudioDefaultsLocked();
            SubscribeAudioDevicesLocked();
        }
    }
    public static AudioDeviceManager GetInstance()
    {
        lock (InstanceLock)
        {
            instance ??= new AudioDeviceManager();
            return instance;
        }
    }

    public IReadOnlyList<string> ActiveDeviceNames
    {
        get
        {
            lock (gate)
            {
                return audioDevices.Select(d => d.FullName).ToList();
            }
        }
    }

    private void OnDefaultDeviceChanged(DeviceChangedArgs args)
    {
        if (disposed || args.ChangedType != DeviceChangedType.DefaultChanged)
            return;

        IReadOnlyList<string> snapshot;
        lock (gate)
        {
            if (disposed) return;
            SetAudioDefaultsLocked();
            snapshot = audioDevices.Select(d => d.FullName).ToList();
        }

        AudioDevicesUpdated?.Invoke(snapshot);
    }

    private void OnAudioDeviceChanged(DeviceChangedArgs args)
    {
        if (disposed || args.ChangedType != DeviceChangedType.StateChanged)
            return;

        IReadOnlyList<string> snapshot;
        lock (gate)
        {
            if (disposed) return;
            SetAudioDefaultsLocked();
            snapshot = audioDevices.Select(d => d.FullName).ToList();
        }

        AudioDevicesUpdated?.Invoke(snapshot);
    }

    private void SubscribeAudioDevicesLocked()
    {
        ClearDeviceSubscriptionsLocked();

        var playbackDevices = audioController.GetPlaybackDevices();
        if (playbackDevices is null) return;

        foreach (var device in playbackDevices)
        {
            if (device?.StateChanged is null) continue;
            deviceSubscriptions.Add(device.StateChanged.Subscribe(OnAudioDeviceChanged));
        }
    }

    private void ClearDeviceSubscriptionsLocked()
    {
        foreach (var sub in deviceSubscriptions)
        {
            sub?.Dispose();
        }
        deviceSubscriptions.Clear();
    }

    private void SetAudioDefaultsLocked()
    {
        defaultAudioDevice = audioController.DefaultPlaybackDevice;
        var active = audioController.GetPlaybackDevices()?
            .Where(d => d.State == DeviceState.Active)
            .ToList();
        audioDevices = active ?? new List<CoreAudioDevice>();
    }

    public void RefreshAudioDeviceSubscriptions()
    {
        IReadOnlyList<string> snapshot;
        lock (gate)
        {
            if (disposed) return;
            SetAudioDefaultsLocked();
            SubscribeAudioDevicesLocked();
            snapshot = audioDevices.Select(d => d.FullName).ToList();
        }

        AudioDevicesUpdated?.Invoke(snapshot);
    }

    public CoreAudioDevice? GetDefaultAudioDevice()
    {
        lock (gate)
        {
            return defaultAudioDevice;
        }
    }

    public void SetDefaultAudioDevice(CoreAudioDevice audioDevice)
    {
        if (audioDevice is null) return;

        lock (gate)
        {
            if (ReferenceEquals(audioDevice, defaultAudioDevice)) return;
            defaultAudioDevice = audioDevice;
            defaultAudioDevice.SetAsDefault();
        }
    }

    public void SetDefaultAudioDevice(string deviceFullName)
    {
        CoreAudioDevice? matched;
        lock (gate)
        {
            matched = audioDevices.FirstOrDefault(d => d.FullName == deviceFullName);
        }

        if (matched is not null)
        {
            SetDefaultAudioDevice(matched);
        }
    }

    public void SetVolume(double volume)
    {
        var device = GetDefaultAudioDevice();
        if (device is not null)
        {
            device.Volume = Math.Clamp(volume, 0, 100);
        }
    }

    public double GetVolume() => GetDefaultAudioDevice()?.Volume ?? 0;

    public void IncreaseVolume(int increment = 1)
    {
        if (increment <= 0) return;
        SetVolume(GetVolume() + increment);
    }

    public void DecreaseVolume(int decrement = 1)
    {
        if (decrement <= 0) return;
        SetVolume(GetVolume() - decrement);
    }

    public void SetAudioMute(bool mute = true) => GetDefaultAudioDevice()?.Mute(mute);

    public void ToggleAudioMute()
    {
        var device = GetDefaultAudioDevice();
        if (device is not null)
        {
            device.Mute(!device.IsMuted);
        }
    }

    public void CycleAudioDevice()
    {
        CoreAudioDevice? next;
        IReadOnlyList<string> snapshot;

        lock (gate)
        {
            if (audioDevices.Count <= 1 || defaultAudioDevice is null) return;
            int currentIndex = audioDevices.FindIndex(d => d.Id == defaultAudioDevice.Id);
            int nextIndex = currentIndex < 0 ? 0 : (currentIndex + 1) % audioDevices.Count;
            next = audioDevices[nextIndex];
            defaultAudioDevice = next;
            next.SetAsDefault();
            snapshot = audioDevices.Select(d => d.FullName).ToList();
        }

        AudioDevicesUpdated?.Invoke(snapshot);
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            defaultDeviceSubscription?.Dispose();
            ClearDeviceSubscriptionsLocked();
            audioController.Dispose();
        }

        lock (InstanceLock)
        {
            if (ReferenceEquals(instance, this))
            {
                instance = null;
            }
        }
    }
}
