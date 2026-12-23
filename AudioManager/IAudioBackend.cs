namespace AudioManager;

public sealed record AudioDevice(Guid Id, string Name);

/// <summary>Contract for the platform audio API. Volume and mute apply to the default playback device.</summary>
public interface IAudioBackend : IDisposable
{
    event Action? DevicesChanged;
    IReadOnlyList<AudioDevice> GetActiveDevices();
    Guid? DefaultDeviceId { get; }
    void SetDefault(Guid id);
    double Volume { get; set; }
    bool IsMuted { get; set; }
}