using AudioManager;

namespace DAIRemote.Tests;

public sealed class AudioDeviceManagerTests : IDisposable
{
    private sealed class FakeBackend : IAudioBackend
    {
        public List<AudioDevice> Devices = [new("dev-a", "A"), new("dev-b", "B")];
        public event Action? DevicesChanged;
        public string? DefaultDeviceId { get; set; }
        public double Volume { get; set; }
        public bool IsMuted { get; set; }
        public IReadOnlyList<AudioDevice> GetActiveDevices() => Devices.ToList();
        public void SetDefault(string id) { DefaultDeviceId = id; Raise(); }
        public void Raise() => DevicesChanged?.Invoke();
        public void Dispose() { }
    }

    private readonly FakeBackend backend = new();
    private readonly AudioDeviceManager manager;

    public AudioDeviceManagerTests()
    {
        backend.DefaultDeviceId = backend.Devices[0].Id;
        manager = new AudioDeviceManager(backend);
    }

    [Fact]
    public void Cycle_Wraps_AndRaisesOncePerSwitch()
    {
        var events = 0;
        manager.AudioDevicesUpdated += _ => events++;

        manager.CycleAudioDevice();
        Assert.Equal("B", manager.DefaultDeviceName);
        manager.CycleAudioDevice();
        Assert.Equal("A", manager.DefaultDeviceName);
        Assert.Equal(2, events);
    }

    [Fact]
    public void UnchangedDevices_DoNotRaise()
    {
        var events = 0;
        manager.AudioDevicesUpdated += _ => events++;

        backend.Raise();
        manager.RefreshAudioDeviceSubscriptions();
        Assert.Equal(0, events);
    }

    [Fact]
    public void Volume_IsClamped()
    {
        manager.SetVolume(150);
        Assert.Equal(100d, manager.GetVolume());
        manager.DecreaseVolume(500);
        Assert.Equal(0d, manager.GetVolume());
    }

    [Fact]
    public void NoDevices_GivesNullDefault()
    {
        backend.Devices.Clear();
        backend.DefaultDeviceId = null;
        backend.Raise();

        Assert.Null(manager.DefaultDeviceName);
        manager.CycleAudioDevice();
    }

    [Fact]
    public void SetDefaultDevice_WithInvalidName_DoesNotChangeDefault()
    {
        var initialDefaultName = manager.DefaultDeviceName;
        string invalidName = "NonExistentDevice";

        manager.SetDefaultAudioDevice(invalidName);

        Assert.Equal(initialDefaultName, manager.DefaultDeviceName);
    }

    public void Dispose() => manager.Dispose();
}