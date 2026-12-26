namespace AudioManager;

public sealed record AudioDevice(string Id, string Name);

/// <summary>Contract for the platform audio API. Volume and mute apply to the default playback device.</summary>
public interface IAudioBackend : IDisposable
{
    event Action? DevicesChanged;
    IReadOnlyList<AudioDevice> GetActiveDevices();
    string? DefaultDeviceId { get; }
    void SetDefault(string id);
    double Volume { get; set; }
    bool IsMuted { get; set; }
}