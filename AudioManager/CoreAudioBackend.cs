using AudioSwitcher.AudioApi;
using AudioSwitcher.AudioApi.CoreAudio;
using AudioSwitcher.AudioApi.Observables;

namespace AudioManager;

internal sealed class CoreAudioBackend : IAudioBackend
{
    private readonly CoreAudioController controller = new(); // Slow: enumerates every endpoint.
    private readonly IDisposable subscription;

    public event Action? DevicesChanged;

    // The controller reports state, default, property, add, and remove changes on this one stream.
    public CoreAudioBackend() =>
        subscription = controller.AudioDeviceChanged.Subscribe(_ => DevicesChanged?.Invoke());

    private CoreAudioDevice? Default => controller.DefaultPlaybackDevice;

    public Guid? DefaultDeviceId => Default?.Id;

    public IReadOnlyList<AudioDevice> GetActiveDevices() =>
        controller.GetPlaybackDevices()
            .Where(d => d.State == DeviceState.Active)
            .Select(d => new AudioDevice(d.Id, d.FullName))
            .ToList();

    public void SetDefault(Guid id) =>
        controller.GetPlaybackDevices().FirstOrDefault(d => d.Id == id)?.SetAsDefault();

    public double Volume
    {
        get => Default?.Volume ?? 0;
        set { if (Default is { } device) device.Volume = value; }
    }

    public bool IsMuted
    {
        get => Default?.IsMuted ?? false;
        set => Default?.Mute(value);
    }

    public void Dispose()
    {
        subscription.Dispose();
        controller.Dispose();
    }
}