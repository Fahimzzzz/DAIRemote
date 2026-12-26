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

    private MMDevice? GetDefaultDevice()
    {
        lock (sync)
        {
            if (IsDisposed || enumerator is null) return null;
            try
            {
                return enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            }
            catch (COMException)
            {
                return null;
            }
            catch (ObjectDisposedException)
            {
                return null;
            }
        }
    }

    public string? DefaultDeviceId
    {
        get
        {
            using var device = GetDefaultDevice();
            try
            {
                return device?.ID;
            }
            catch (COMException)
            {
                return null;
            }
        }
    }

    public IReadOnlyList<AudioDevice> GetActiveDevices()
    {
        lock (sync)
        {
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
        }
    }

    public double Volume
    {
        get
        {
            using var device = GetDefaultDevice();
            if (device is null) return 0;

            try
            {
                return device.AudioEndpointVolume.MasterVolumeLevelScalar * 100.0;
            }
            catch (COMException ex)
            {
                Trace.WriteLine($"[NAudioBackend] Reading Volume failed: {ex}");
                return 0;
            }
        }
        set
        {
            using var device = GetDefaultDevice();
            if (device is null) return;

            try
            {
                device.AudioEndpointVolume.MasterVolumeLevelScalar =
                    (float)(Math.Clamp(value, 0.0, 100.0) / 100.0);
            }
            catch (COMException ex)
            {
                Trace.WriteLine($"[NAudioBackend] Setting Volume failed: {ex}");
            }
        }
    }

    public bool IsMuted
    {
        get
        {
            using var device = GetDefaultDevice();
            if (device is null) return false;

            try
            {
                return device.AudioEndpointVolume.Mute;
            }
            catch (COMException ex)
            {
                Trace.WriteLine($"[NAudioBackend] Reading IsMuted failed: {ex}");
                return false;
            }
        }
        set
        {
            using var device = GetDefaultDevice();
            if (device is null) return;

            try
            {
                device.AudioEndpointVolume.Mute = value;
            }
            catch (COMException ex)
            {
                Trace.WriteLine($"[NAudioBackend] Setting IsMuted failed: {ex}");
            }
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;

        CleanupNotifications();

        lock (sync)
        {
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

    private void OnDeviceStateChanged(object? sender, DeviceStateChangedEventArgs e) =>
        RaiseDevicesChanged();

    private void OnDeviceAdded(object? sender, DeviceNotificationEventArgs e) =>
        RaiseDevicesChanged();

    private void OnDeviceRemoved(object? sender, DeviceNotificationEventArgs e) =>
        RaiseDevicesChanged();

    private void OnDefaultDeviceChanged(object? sender, DefaultDeviceChangedEventArgs e) =>
        RaiseDevicesChanged();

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