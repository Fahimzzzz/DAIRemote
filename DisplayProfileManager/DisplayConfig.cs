using System.ComponentModel;
using System.Runtime.InteropServices;

namespace DisplayProfileManager;

// Saves, applies, and manages display profiles.
public partial class DisplayConfig
{
    private static AudioManager.AudioDeviceManager audioManager = AudioManager.AudioDeviceManager.GetInstance();
    public static event EventHandler<NotificationEventArgs> NotificationRequested;

    public static void RequestNotification(string notificationText)
    {
        NotificationRequested?.Invoke(null, new NotificationEventArgs(notificationText));
    }

    private static readonly string ProfilesDirectory = CreateProfilesDirectory();

    private static string CreateProfilesDirectory()
    {
        string folderPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DAIRemote/DisplayProfiles");
        _ = Directory.CreateDirectory(folderPath);
        return folderPath;
    }

    public static string GetDisplayProfilesDirectory() => ProfilesDirectory;

    public static string[] GetDisplayProfiles() => Directory.GetFiles(ProfilesDirectory, "*.json");

    public static string GetFullDisplayProfilePath(string profileName)
    {
        if (string.IsNullOrEmpty(profileName))
        {
            return null;
        }

        string fullPath = Path.Combine(ProfilesDirectory, profileName + ".json");
        return File.Exists(fullPath) ? fullPath : null;
    }

    public static bool DeleteDisplaySettings(string fileName)
    {
        fileName = Path.Combine(GetDisplayProfilesDirectory(), fileName);

        if (!File.Exists(fileName))
        {
            return false;
        }

        File.Delete(fileName);
        return true;
    }

    public static bool RenameDisplayProfile(string fileName, string newFileName)
    {
        if (!File.Exists(fileName))
        {
            return false;
        }

        File.Move(Path.Combine(GetDisplayProfilesDirectory(), fileName), Path.Combine(GetDisplayProfilesDirectory(), newFileName + ".json"));
        return true;
    }

    public static bool SaveDisplaySettings(string fileName)
    {
        DisplayConfig.DISPLAYCONFIG_PATH_INFO[] paths = [];
        DisplayConfig.DISPLAYCONFIG_MODE_INFO[] modes = [];
        DisplayConfig.MonitorAdditionalInfo[] monitors = [];

        if (!GetDisplaySettings(ref paths, ref modes, ref monitors, true))
        {
            RequestNotification("Failed to save display settings");
            return false;
        }

        ProfileSerializer.Profile profile = new(paths, modes, monitors, audioManager.DefaultDeviceName);
        File.WriteAllText(Path.Combine(GetDisplayProfilesDirectory(), fileName), ProfileSerializer.Write(profile));
        return true;
    }

    public static bool LoadDisplaySettings(string fileName, out DisplayConfig.DISPLAYCONFIG_PATH_INFO[] pathInfoArray, out DisplayConfig.DISPLAYCONFIG_MODE_INFO[] modeInfoArray, out DisplayConfig.MonitorAdditionalInfo[] additionalInfo)
    {
        ProfileSerializer.Profile? profile = TryLoad(fileName);
        pathInfoArray = profile?.Paths ?? [];
        modeInfoArray = profile?.Modes ?? [];
        additionalInfo = profile?.Monitors ?? [];
        return profile != null;
    }

    private static ProfileSerializer.Profile? TryLoad(string fileName)
    {
        try
        {
            return ProfileSerializer.ReadBytes(File.ReadAllBytes(fileName));
        }
        catch (Exception)
        {
            RequestNotification("Error loading display profile");
            return null;
        }
    }

    public static bool SetDisplaySettings(string fileName)
    {
        if (!File.Exists(fileName))
        {
            RequestNotification("Display profile {" + fileName + "} does not exist");
            return false;
        }

        ProfileSerializer.Profile? profile = TryLoad(fileName);
        if (profile == null)
        {
            return false;
        }

        DisplayConfig.DISPLAYCONFIG_PATH_INFO[] currentPaths = [];
        DisplayConfig.DISPLAYCONFIG_MODE_INFO[] currentModes = [];
        DisplayConfig.MonitorAdditionalInfo[] currentMonitors = [];
        if (!GetDisplaySettings(ref currentPaths, ref currentModes, ref currentMonitors, false))
        {
            return false;
        }

        AdapterRemapper.RemapByPathId(profile.Paths, profile.Modes, currentPaths);

        if (!TryApply(profile))
        {
            if (currentMonitors.Length == 0 || profile.Monitors.Length == 0)
            {
                return false;
            }

            AdapterRemapper.RemapByMonitorName(profile.Paths, profile.Modes, profile.Monitors, currentModes, currentMonitors);

            if (!TryApply(profile))
            {
                RequestNotification("Failed to apply display profile");
                return false;
            }
        }

        SetAudioDevice(profile.AudioDevice);
        return true;
    }

    private static bool TryApply(ProfileSerializer.Profile profile) =>
        SetDisplayConfig(
            (uint)profile.Paths.Length, profile.Paths,
            (uint)profile.Modes.Length, profile.Modes,
            SetDisplayConfigFlags.SetDisplayConfigFlags_APPLY
            | SetDisplayConfigFlags.SetDisplayConfigFlags_USESUPPLIEDDISPLAYCONFIG
            | SetDisplayConfigFlags.SetDisplayConfigFlags_SAVETODATABASE
            | SetDisplayConfigFlags.SetDisplayConfigFlags_NOOPTIMIZATION
            | SetDisplayConfigFlags.SetDisplayConfigFlags_ALLOWCHANGES) == 0;

    private static void SetAudioDevice(string? device)
    {
        if (device != null)
        {
            audioManager.RefreshAudioDeviceSubscriptions();
            audioManager.SetDefaultAudioDevice(device);
        }
    }

    public static bool GetDisplaySettings(ref DISPLAYCONFIG_PATH_INFO[] pathInfoArray, ref DISPLAYCONFIG_MODE_INFO[] modeInfoArray, ref MonitorAdditionalInfo[] additionalInfo, bool ActiveOnly)
    {
        QueryDisplayConfigFlags flags = ActiveOnly
            ? QueryDisplayConfigFlags.QueryDisplayConfigFlags_ONLYACTIVEPATHS
            : QueryDisplayConfigFlags.QueryDisplayConfigFlags_ALLPATHS;

        if (GetDisplayConfigBufferSizes(flags, out uint pathCount, out uint modeCount) != 0)
        {
            return false;
        }

        pathInfoArray = new DISPLAYCONFIG_PATH_INFO[pathCount];
        modeInfoArray = new DISPLAYCONFIG_MODE_INFO[modeCount];
        additionalInfo = new MonitorAdditionalInfo[modeCount];

        if (QueryDisplayConfig(flags, ref pathCount, pathInfoArray, ref modeCount, modeInfoArray, IntPtr.Zero) != 0)
        {
            return false;
        }

        modeInfoArray = KeepMatching(modeInfoArray, mode => mode.infoType != DISPLAYCONFIG_MODE_INFO_TYPE.DISPLAYCONFIG_MODE_INFO_TYPE_ZERO);
        pathInfoArray = KeepMatching(pathInfoArray, path => path.targetInfo.targetAvailable);

        for (int i = 0; i < modeInfoArray.Length; i++)
        {
            if (modeInfoArray[i].infoType != DISPLAYCONFIG_MODE_INFO_TYPE.DISPLAYCONFIG_MODE_INFO_TYPE_TARGET)
            {
                continue;
            }

            try
            {
                additionalInfo[i] = GetMonitorAdditionalInfo(modeInfoArray[i].adapterId, modeInfoArray[i].id);
            }
            catch (Exception)
            {
                additionalInfo[i].valid = false;
            }
        }

        return true;
    }

    private static T[] KeepMatching<T>(T[] items, Predicate<T> match)
    {
        int matches = 0;
        for (int i = 0; i < items.Length; i++)
        {
            if (match(items[i]))
            {
                matches++;
            }
        }

        if (matches == 0 || matches == items.Length)
        {
            return items;
        }

        T[] kept = new T[matches];
        int index = 0;
        for (int i = 0; i < items.Length; i++)
        {
            if (match(items[i]))
            {
                kept[index++] = items[i];
            }
        }

        return kept;
    }

    public static MonitorAdditionalInfo GetMonitorAdditionalInfo(LUID adapterId, uint targetId)
    {
        DISPLAYCONFIG_TARGET_DEVICE_NAME name = GetTargetDeviceName(adapterId, targetId);

        return new MonitorAdditionalInfo
        {
            valid = true,
            manufactureId = name.edidManufactureId,
            productCodeId = name.edidProductCodeId,
            monitorDevicePath = name.monitorDevicePath,
            monitorFriendlyDevice = name.monitorFriendlyDeviceName
        };
    }

    private static readonly int TargetDeviceNameSize = Marshal.SizeOf<DISPLAYCONFIG_TARGET_DEVICE_NAME>();

    private static DISPLAYCONFIG_TARGET_DEVICE_NAME GetTargetDeviceName(LUID adapterId, uint targetId)
    {
        DISPLAYCONFIG_TARGET_DEVICE_NAME name = new()
        {
            header =
            {
                size = (uint)TargetDeviceNameSize,
                adapterId = adapterId,
                id = targetId,
                type = DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME
            }
        };

        int error = DisplayConfigGetDeviceInfo(ref name);
        return error == ERROR_CONST ? name : throw new Win32Exception(error);
    }
}