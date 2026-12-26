using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Serialization;

namespace DisplayProfileManager;

// Win32 display configuration declarations. Member names and layouts mirror wingdi.h:
// https://learn.microsoft.com/en-us/windows/win32/api/wingdi/
public partial class DisplayConfig
{
    public const int ERROR_CONST = 0;

    public enum DISPLAYCONFIG_DEVICE_INFO_TYPE : uint
    {
        DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME = 1,
        DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME = 2,
        DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_PREFERRED_MODE = 3,
        DISPLAYCONFIG_DEVICE_INFO_GET_ADAPTER_NAME = 4,
        DISPLAYCONFIG_DEVICE_INFO_SET_TARGET_PERSISTENCE = 5,
        DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_BASE_TYPE = 6,
        DISPLAYCONFIG_DEVICE_INFO_GET_SUPPORT_VIRTUAL_RESOLUTION = 7,
        DISPLAYCONFIG_DEVICE_INFO_SET_SUPPORT_VIRTUAL_RESOLUTION = 8,
        DISPLAYCONFIG_DEVICE_INFO_GET_ADVANCED_COLOR_INFO = 9,
        DISPLAYCONFIG_DEVICE_INFO_SET_ADVANCED_COLOR_STATE = 10,
        DISPLAYCONFIG_DEVICE_INFO_GET_SDR_WHITE_LEVEL = 11,
        DISPLAYCONFIG_DEVICE_INFO_FORCE_UINT32 = 0xFFFFFFFF
    }

    public enum DISPLAYCONFIG_MODE_INFO_TYPE : uint
    {
        DISPLAYCONFIG_MODE_INFO_TYPE_ZERO = 0,
        DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE = 1,
        DISPLAYCONFIG_MODE_INFO_TYPE_TARGET = 2,
        DISPLAYCONFIG_MODE_INFO_TYPE_DESKTOP_IMAGE = 3,
        DISPLAYCONFIG_MODE_INFO_TYPE_FORCE_UINT32 = 0xFFFFFFFF
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct DISPLAYCONFIG_MODE_INFO
    {
        [FieldOffset(0)] public DISPLAYCONFIG_MODE_INFO_TYPE infoType;
        [FieldOffset(4)] public uint id;
        [FieldOffset(8)] public LUID adapterId;
        [FieldOffset(16)] public DISPLAYCONFIG_TARGET_MODE targetMode;
        [FieldOffset(16)] public DISPLAYCONFIG_SOURCE_MODE sourceMode;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DISPLAYCONFIG_SOURCE_MODE
    {
        public uint width;
        public uint height;
        public DISPLAYCONFIG_PIXELFORMAT pixelFormat;
        public POINTL position;
    }

    public enum DISPLAYCONFIG_PIXELFORMAT : uint
    {
        DISPLAYCONFIG_PIXELFORMAT_ZERO = 0x0,
        DISPLAYCONFIG_PIXELFORMAT_8BPP = 1,
        DISPLAYCONFIG_PIXELFORMAT_16BPP = 2,
        DISPLAYCONFIG_PIXELFORMAT_24BPP = 3,
        DISPLAYCONFIG_PIXELFORMAT_32BPP = 4,
        DISPLAYCONFIG_PIXELFORMAT_NONGDI = 5,
        DISPLAYCONFIG_PIXELFORMAT_FORCE_UINT32 = 0xFFFFFFFF
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DISPLAYCONFIG_TARGET_MODE
    {
        public DISPLAYCONFIG_VIDEO_SIGNAL_INFO targetVideoSignalInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DISPLAYCONFIG_VIDEO_SIGNAL_INFO
    {
        public ulong pixelRate;
        public DISPLAYCONFIG_RATIONAL hSyncFreq;
        public DISPLAYCONFIG_RATIONAL vSyncFreq;
        public DISPLAYCONFIG_2DREGION activeSize;
        public DISPLAYCONFIG_2DREGION totalSize;
        public D3DKMDT_VIDEO_SIGNAL_STANDARD videoStandard;
        public DISPLAYCONFIG_SCANLINE_ORDERING scanLineOrdering;
    }

    public enum D3DKMDT_VIDEO_SIGNAL_STANDARD : uint
    {
        D3DKMDT_VIDEO_SIGNAL_STANDARD_UNINITIALIZED = 0,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_VESADMT = 1,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_VESAGTF = 2,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_VESACVT = 3,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_IBM = 4,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_APPLE = 5,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_NTSCM = 6,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_NTSCJ = 7,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_NTSC443 = 8,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_PALB = 9,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_PALB1 = 10,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_PALG = 11,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_PALH = 12,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_PALI = 13,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_PALD = 14,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_PALN = 15,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_PALNC = 16,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_SECAMB = 17,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_SECAMD = 18,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_SECAMG = 19,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_SECAMH = 20,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_SECAMK = 21,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_SECAMK1 = 22,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_SECAML = 23,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_SECAML1 = 24,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_EIA861 = 25,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_EIA861A = 26,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_EIA861B = 27,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_PALK = 28,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_PALK1 = 29,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_PALL = 30,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_PALM = 31,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_OTHER = 255,
        D3DKMDT_VIDEO_SIGNAL_STANDARD_USB = 65791
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DISPLAYCONFIG_2DREGION
    {
        public uint cx; // Width
        public uint cy; // Height
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct DISPLAYCONFIG_DEVICE_INFO_HEADER
    {
        public DISPLAYCONFIG_DEVICE_INFO_TYPE type;
        public uint size;
        public LUID adapterId;
        public uint id;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct DISPLAYCONFIG_TARGET_DEVICE_NAME
    {
        public DISPLAYCONFIG_DEVICE_INFO_HEADER header;
        public DISPLAYCONFIG_TARGET_DEVICE_NAME_FLAGS flags;
        public DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY outputTechnology;
        public ushort edidManufactureId;
        public ushort edidProductCodeId;
        public uint connectorInstance;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string monitorFriendlyDeviceName;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string monitorDevicePath;
    }

    public enum DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY : uint
    {
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_OTHER = 4294967295, // Equivalent to -1
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_HD15 = 0,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_SVIDEO = 1,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_COMPOSITE_VIDEO = 2,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_COMPONENT_VIDEO = 3,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_DVI = 4,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_HDMI = 5,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_LVDS = 6,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_D_JPN = 8,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_SDI = 9,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_DISPLAYPORT_EXTERNAL = 10,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_DISPLAYPORT_EMBEDDED = 11,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_UDI_EXTERNAL = 12,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_UDI_EMBEDDED = 13,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_SDTVDONGLE = 14,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_MIRACAST = 15,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INDIRECT_WIRED = 16,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INDIRECT_VIRTUAL = 17,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INTERNAL = 0x80000000,
        DISPLAYCONFIG_OUTPUT_TECHNOLOGY_FORCE_UINT32 = 0xFFFFFFFF
    }

    [StructLayout(LayoutKind.Sequential)]
    public readonly struct DISPLAYCONFIG_TARGET_DEVICE_NAME_FLAGS
    {
        private readonly uint value;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINTL
    {
        public int x;
        public int y;
    }

    public enum DISPLAYCONFIG_SCALING : uint
    {
        DISPLAYCONFIG_SCALING_ZERO = 0x0,
        DISPLAYCONFIG_SCALING_IDENTITY = 1,
        DISPLAYCONFIG_SCALING_CENTERED = 2,
        DISPLAYCONFIG_SCALING_STRETCHED = 3,
        DISPLAYCONFIG_SCALING_ASPECTRATIOCENTEREDMAX = 4,
        DISPLAYCONFIG_SCALING_CUSTOM = 5,
        DISPLAYCONFIG_SCALING_PREFERRED = 128,
        DISPLAYCONFIG_SCALING_FORCE_UINT32 = 0xFFFFFFFF
    }

    [Flags]
    public enum SetDisplayConfigFlags : uint
    {
        SetDisplayConfigFlags_ZERO = 0,
        SetDisplayConfigFlags_TOPOLOGYINTERNAL = 0X00000001,
        SetDisplayConfigFlags_TOPOLOGYCLONE = 0X00000002,
        SetDisplayConfigFlags_TOPOLOGYEXTEND = 0X00000004,
        SetDisplayConfigFlags_TOPOLOGYEXTERNAL = 0X00000008,
        SetDisplayConfigFlags_TOPOLOGYSUPPLIED = 0X00000010,
        SetDisplayConfigFlags_USESUPPLIEDDISPLAYCONFIG = 0X00000020,
        SetDisplayConfigFlags_VALIDATE = 0X00000040,
        SetDisplayConfigFlags_APPLY = 0X00000080,
        SetDisplayConfigFlags_NOOPTIMIZATION = 0X00000100,
        SetDisplayConfigFlags_SAVETODATABASE = 0X00000200,
        SetDisplayConfigFlags_ALLOWCHANGES = 0X00000400,
        SetDisplayConfigFlags_PATHPERSISTIFREQUIRED = 0X00000800,
        SetDisplayConfigFlags_FORCEMODEENUMERATION = 0X00001000,
        SetDisplayConfigFlags_ALLOWPATHORDERCHANGES = 0X00002000,
        SetDisplayConfigFlags_VIRTUALMODEAWARE = 0X00008000,

        SetDisplayConfigFlags_USEDATABASECURRENT = SetDisplayConfigFlags_TOPOLOGYINTERNAL | SetDisplayConfigFlags_TOPOLOGYCLONE | SetDisplayConfigFlags_TOPOLOGYEXTEND | SetDisplayConfigFlags_TOPOLOGYEXTERNAL
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DISPLAYCONFIG_PATH_INFO
    {
        public DISPLAYCONFIG_PATH_SOURCE_INFO sourceInfo;
        public DISPLAYCONFIG_PATH_TARGET_INFO targetInfo;
        public uint flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct LUID
    {
        public uint LowPart;
        public int HighPart;
    }

    [Flags]
    public enum DISPLAYCONFIG_SOURCE_STATUS
    {
        DISPLAYCONFIG_SOURCE_STATUS_Zero = 0x0,
        DISPLAYCONFIG_SOURCE_STATUS_INUSE = 0x00000001
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DISPLAYCONFIG_PATH_SOURCE_INFO
    {
        public LUID adapterId;
        public uint id;
        public uint modeInfoIdx;
        public DISPLAYCONFIG_SOURCE_STATUS statusFlags;
    }

    [Flags]
    public enum DISPLAYCONFIG_PATH_TARGET_STATUS : uint
    {
        DISPLAYCONFIG_PATH_TARGET_STATUS_ZERO = 0X0,
        DISPLAYCONFIG_PATH_TARGET_STATUS_INUSE = 0X00000001,
        DISPLAYCONFIG_PATH_TARGET_STATUS_FORCIBLE = 0X00000002,
        DISPLAYCONFIG_PATH_TARGET_STATUS_FORCEDAVAILABILITYBOOT = 0X00000004,
        DISPLAYCONFIG_PATH_TARGET_STATUS_FORCEDAVAILABILITYPATH = 0X00000008,
        DISPLAYCONFIG_PATH_TARGET_STATUS_FORCEDAVAILABILITYSYSTEM = 0X00000010,
        DISPLAYCONFIG_PATH_TARGET_STATUS_IS_HMD = 0x00000020
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DISPLAYCONFIG_PATH_TARGET_INFO
    {
        public LUID adapterId;
        public uint id;
        public uint modeInfoIdx;
        public DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY outputTechnology;
        public DISPLAYCONFIG_ROTATION rotation;
        public DISPLAYCONFIG_SCALING scaling;
        public DISPLAYCONFIG_RATIONAL refreshRate;
        public DISPLAYCONFIG_SCANLINE_ORDERING scanLineOrdering;
        public bool targetAvailable;
        public DISPLAYCONFIG_PATH_TARGET_STATUS statusFlags;
    }

    [Flags]
    public enum DISPLAYCONFIG_ROTATION : uint
    {
        DISPLAYCONFIG_ROTATION_ZERO = 0x0,
        DISPLAYCONFIG_ROTATION_IDENTITY = 1,
        DISPLAYCONFIG_ROTATION_ROTATE90 = 2,
        DISPLAYCONFIG_ROTATION_ROTATE180 = 3,
        DISPLAYCONFIG_ROTATION_ROTATE270 = 4,
        DISPLAYCONFIG_ROTATION_FORCE_UINT32 = 0xFFFFFFFF
    }

    public enum DISPLAYCONFIG_SCANLINE_ORDERING : uint
    {
        DISPLAYCONFIG_SCANLINE_ORDERING_UNSPECIFIED = 0,
        DISPLAYCONFIG_SCANLINE_ORDERING_PROGRESSIVE = 1,
        DISPLAYCONFIG_SCANLINE_ORDERING_INTERLACED = 2,
        DISPLAYCONFIG_SCANLINE_ORDERING_INTERLACED_UPPERFIELDFIRST = DISPLAYCONFIG_SCANLINE_ORDERING_INTERLACED,
        DISPLAYCONFIG_SCANLINE_ORDERING_INTERLACED_LOWERFIELDFIRST = 3,
        DISPLAYCONFIG_SCANLINE_ORDERING_FORCE_UINT32 = 0xFFFFFFFF
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct DISPLAYCONFIG_RATIONAL
    {
        public uint Numerator;
        public uint Denominator;
    }

    [Flags]
    public enum QueryDisplayConfigFlags : uint
    {
        QueryDisplayConfigFlags_ZERO = 0X0,
        QueryDisplayConfigFlags_ALLPATHS = 0X00000001,
        QueryDisplayConfigFlags_ONLYACTIVEPATHS = 0X00000002,
        QueryDisplayConfigFlags_DATABASECURRENT = 0X00000004,
        QueryDisplayConfigFlags_VIRTUALMODEAWARE = 0X00000010,
        QueryDisplayConfigFlags_INCLUDEHMD = 0X00000020
    }

    [DllImport("User32.dll")]
    private static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_TARGET_DEVICE_NAME deviceName);

    [DllImport("User32.dll")]
    private static extern int SetDisplayConfig(
        uint numPathArrayElements,
        [In] DISPLAYCONFIG_PATH_INFO[] pathArray,
        uint numModeInfoArrayElements,
        [In] DISPLAYCONFIG_MODE_INFO[] modeInfoArray,
        SetDisplayConfigFlags flags);

    [DllImport("User32.dll")]
    private static extern int QueryDisplayConfig(
        QueryDisplayConfigFlags flags,
        ref uint numPathArrayElements,
        [Out] DISPLAYCONFIG_PATH_INFO[] pathInfoArray,
        ref uint numModeInfoArrayElements,
        [Out] DISPLAYCONFIG_MODE_INFO[] modeInfoArray,
        IntPtr z);

    [DllImport("User32.dll")]
    private static extern int GetDisplayConfigBufferSizes(QueryDisplayConfigFlags flags, out uint numPathArrayElements, out uint numModeInfoArrayElements);

    [StructLayout(LayoutKind.Sequential)]
    [Serializable]
    public struct MonitorAdditionalInfo
    {
        public ushort manufactureId { get; set; }
        public ushort productCodeId { get; set; }
        public bool valid { get; set; }

        [JsonPropertyName("monitorDevicePath")]
        public string monitorDevicePath64
        {
            readonly get => Convert.ToBase64String(Encoding.UTF32.GetBytes(monitorDevicePath ?? ""));
            set => monitorDevicePath = value == null ? null! : Encoding.UTF32.GetString(Convert.FromBase64String(value));
        }

        [JsonIgnore]
        public string monitorDevicePath;

        [JsonPropertyName("monitorFriendlyDevice")]
        public string monitorFriendlyDevice64
        {
            readonly get => Convert.ToBase64String(Encoding.UTF32.GetBytes(monitorFriendlyDevice ?? ""));
            set => monitorFriendlyDevice = value == null ? null! : Encoding.UTF32.GetString(Convert.FromBase64String(value));
        }

        [JsonIgnore]
        public string monitorFriendlyDevice;
    }
}