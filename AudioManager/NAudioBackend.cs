using NAudio.CoreAudioApi;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace AudioManager;

[SupportedOSPlatform("windows")]
internal sealed class NAudioBackend : IAudioBackend
{
    private readonly object sync = new();
    private MMDeviceEnumerator? enumerator;
    private MMDeviceNotificationClient? notificationClient;
    private int disposed;

    // Cached snapshots. Every entry here replaces a COM round trip with an
    // invalidation driven by the notification client, so steady-state reads are free.
    private MMDevice? defaultDevice;
    private string? defaultDeviceId;
    private List<AudioDevice>? deviceList;

    public event Action? DevicesChanged;

    public NAudioBackend()
    {
        try
        {
            enumerator = new MMDeviceEnumerator();
            notificationClient = enumerator.CreateNotificationClient(useSynchronizationContext: false);
            notificationClient.DeviceStateChanged += OnDeviceStateChanged;
            notificationClient.DeviceAdded += OnDeviceAdded;
            notificationClient.DeviceRemoved += OnDeviceRemoved;
            notificationClient.DefaultDeviceChanged += OnDefaultDeviceChanged;
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"[NAudioBackend] Failed to initialize MMDeviceEnumerator: {ex}");
            CleanupNotifications();
            enumerator?.Dispose();
            enumerator = null;
        }
    }

    private bool IsDisposed => Volatile.Read(ref disposed) != 0;

    // Caller must hold 'sync'. Resolves the default endpoint only when the cache is
    // empty; notifications and SetDefault clear the cache, so it stays accurate.
    private MMDevice? EnsureDefaultDevice()
    {
        if (defaultDevice is not null) return defaultDevice;
        if (IsDisposed || enumerator is null) return null;

        try
        {
            var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            defaultDeviceId = device.ID;
            defaultDevice = device;
            return device;
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"[NAudioBackend] GetDefaultAudioEndpoint failed: {ex}");
            defaultDevice = null;
            defaultDeviceId = null;
            return null;
        }
    }

    // Caller must hold 'sync'. The cached device went stale (unplugged, default changed
    // outside our view); drop it so the retry resolves a fresh endpoint. The release is
    // deferred to the thread pool: disposing a MMDevice handle from inside a COM
    // notification callback can deadlock against the policy server that is mid-delivery
    // for that very device.
    private void InvalidateDefaultDevice()
    {
        var stale = defaultDevice;
        defaultDevice = null;
        defaultDeviceId = null;
        if (stale is null) return;

        Task.Run(() =>
        {
            try
            {
                stale.Dispose();
            }
            catch
            {
                // Ignore teardown races on COM callbacks.
            }
        });
    }

    // Runs an action against the cached default endpoint, retrying once against a
    // freshly resolved one if the cached handle turned out to be stale.
    private bool WithDefaultDevice(Func<MMDevice, bool> action)
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            lock (sync)
            {
                var device = EnsureDefaultDevice();
                if (device is null) return false;

                try
                {
                    if (action(device)) return true;
                }
                catch (Exception ex)
                {
                    Trace.WriteLine($"[NAudioBackend] Default device access failed: {ex}");
                }

                InvalidateDefaultDevice();
            }
        }

        return false;
    }

    public string? DefaultDeviceId
    {
        get
        {
            string? id = null;
            WithDefaultDevice((device) =>
            {
                id = device.ID;
                defaultDeviceId = id;
                return true;
            });
            return id;
        }
    }

    public IReadOnlyList<AudioDevice> GetActiveDevices()
    {
        lock (sync)
        {
            if (deviceList is not null) return deviceList;
            if (IsDisposed || enumerator is null) return [];

            try
            {
                using var collection = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
                var list = new List<AudioDevice>(collection.Count);
                for (int i = 0; i < collection.Count; i++)
                {
                    using var device = collection[i];
                    list.Add(new AudioDevice(device.ID, device.FriendlyName));
                }
                deviceList = list;
                return list;
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"[NAudioBackend] EnumerateAudioEndPoints failed: {ex}");
                return [];
            }
        }
    }

    public void SetDefault(string id)
    {
        if (IsDisposed || string.IsNullOrWhiteSpace(id)) return;

        try
        {
            var clsid = new Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9");
            var iid = typeof(IPolicyConfig).GUID;
            Marshal.ThrowExceptionForHR(CoCreateInstance(ref clsid, IntPtr.Zero, CLSCTX_INPROC_SERVER, ref iid, out var ppv));

            var policyConfig = (IPolicyConfig)Marshal.GetObjectForIUnknown(ppv);
            Marshal.Release(ppv);

            try
            {
                Marshal.ThrowExceptionForHR(policyConfig.SetDefaultEndpoint(id, Role.Multimedia));
                Marshal.ThrowExceptionForHR(policyConfig.SetDefaultEndpoint(id, Role.Console));
            }
            finally
            {
                if (Marshal.IsComObject(policyConfig))
                    Marshal.ReleaseComObject(policyConfig);
            }
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"[NAudioBackend] SetDefault failed: {ex}");
            return;
        }

        // The default endpoint changed: drop the cached handle so the next read
        // resolves the new one, then notify immediately instead of waiting on the
        // (asynchronous, and not always delivered) COM notification.
        lock (sync) { InvalidateDefaultDevice(); }
        RaiseDevicesChanged();
    }

    public double Volume
    {
        get
        {
            double volume = 0;
            WithDefaultDevice((device) =>
            {
                volume = device.AudioEndpointVolume.MasterVolumeLevelScalar * 100.0;
                return true;
            });
            return volume;
        }
        set
        {
            var scalar = (float)(Math.Clamp(value, 0.0, 100.0) / 100.0);
            WithDefaultDevice((device) =>
            {
                device.AudioEndpointVolume.MasterVolumeLevelScalar = scalar;
                return true;
            });
        }
    }

    public bool IsMuted
    {
        get
        {
            var muted = false;
            WithDefaultDevice((device) =>
            {
                muted = device.AudioEndpointVolume.Mute;
                return true;
            });
            return muted;
        }
        set
        {
            WithDefaultDevice((device) =>
            {
                device.AudioEndpointVolume.Mute = value;
                return true;
            });
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;

        CleanupNotifications();

        lock (sync)
        {
            InvalidateDefaultDevice();
            deviceList = null;
            enumerator?.Dispose();
            enumerator = null;
        }
    }

    private void CleanupNotifications()
    {
        var client = Interlocked.Exchange(ref notificationClient, null);
        if (client is null) return;

        client.DeviceStateChanged -= OnDeviceStateChanged;
        client.DeviceAdded -= OnDeviceAdded;
        client.DeviceRemoved -= OnDeviceRemoved;
        client.DefaultDeviceChanged -= OnDefaultDeviceChanged;

        try
        {
            client.Dispose();
        }
        catch
        {
            // Ignore teardown races on COM callbacks.
        }
    }

    private void RaiseDevicesChanged()
    {
        if (!IsDisposed)
            DevicesChanged?.Invoke();
    }

    private void OnDeviceStateChanged(object? sender, DeviceStateChangedEventArgs e)
    {
        lock (sync) { deviceList = null; }
        RaiseDevicesChanged();
    }

    private void OnDeviceAdded(object? sender, DeviceNotificationEventArgs e)
    {
        lock (sync) { deviceList = null; }
        RaiseDevicesChanged();
    }

    private void OnDeviceRemoved(object? sender, DeviceNotificationEventArgs e)
    {
        lock (sync)
        {
            deviceList = null;
            InvalidateDefaultDevice();
        }
        RaiseDevicesChanged();
    }

    private void OnDefaultDeviceChanged(object? sender, DefaultDeviceChangedEventArgs e)
    {
        lock (sync) { InvalidateDefaultDevice(); }
        RaiseDevicesChanged();
    }

    private const uint CLSCTX_INPROC_SERVER = 0x1;

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern int CoCreateInstance(
        ref Guid rclsid,
        IntPtr pUnkOuter,
        uint dwClsContext,
        ref Guid riid,
        out IntPtr ppv);

    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, out IntPtr ppFormat);
        [PreserveSig] int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bDefault, out IntPtr ppFormat);
        [PreserveSig] int ResetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName);
        [PreserveSig] int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr pEndpointFormat, IntPtr pMixFormat);
        [PreserveSig] int GetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bDefault, out long pmftDefaultPeriod, out long pmftMinimumPeriod);
        [PreserveSig] int SetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, long pmftPeriod);
        [PreserveSig] int GetShareMode([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, out int pMode);
        [PreserveSig] int SetShareMode([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int mode);
        [PreserveSig] int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, ref PropertyKey key, out IntPtr pv);
        [PreserveSig] int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, ref PropertyKey key, ref IntPtr pv);
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, Role role);
        [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int bVisible);
    }
}