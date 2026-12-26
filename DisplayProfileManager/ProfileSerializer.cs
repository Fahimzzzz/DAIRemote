using System.Text.Json;

namespace DisplayProfileManager;

// The on-disk profile format. Existing user profiles depend on these property names.
internal static class ProfileSerializer
{
    internal sealed record Profile(
        DisplayConfig.DISPLAYCONFIG_PATH_INFO[] Paths,
        DisplayConfig.DISPLAYCONFIG_MODE_INFO[] Modes,
        DisplayConfig.MonitorAdditionalInfo[] Monitors,
        string? AudioDevice);

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static string Write(Profile profile) => JsonSerializer.Serialize(new
    {
        pathInfoArray = profile.Paths.Select(WritePath).ToList(),
        modeInfoArray = profile.Modes.Select(WriteMode).ToList(),
        additionalInfo = profile.Monitors,
        defaultAudioDevice = profile.AudioDevice
    }, Options);

    private static object WritePath(DisplayConfig.DISPLAYCONFIG_PATH_INFO path)
    {
        var source = path.sourceInfo;
        var target = path.targetInfo;

        return new
        {
            sourceInfo = new
            {
                adapterId = WriteLuid(source.adapterId),
                source.id,
                source.modeInfoIdx,
                statusFlags = source.statusFlags.ToString()
            },
            targetInfo = new
            {
                adapterId = WriteLuid(target.adapterId),
                target.id,
                target.modeInfoIdx,
                outputTechnology = target.outputTechnology.ToString(),
                rotation = target.rotation.ToString(),
                scaling = target.scaling.ToString(),
                refreshRate = WriteRational(target.refreshRate),
                scanLineOrdering = target.scanLineOrdering.ToString(),
                target.targetAvailable,
                statusFlags = target.statusFlags.ToString()
            },
            path.flags
        };
    }

    private static object WriteMode(DisplayConfig.DISPLAYCONFIG_MODE_INFO mode) => new
    {
        mode.id,
        adapterId = WriteLuid(mode.adapterId),
        infoType = mode.infoType.ToString(),
        mode = mode.infoType == DisplayConfig.DISPLAYCONFIG_MODE_INFO_TYPE.DISPLAYCONFIG_MODE_INFO_TYPE_TARGET
            ? WriteTargetMode(mode.targetMode.targetVideoSignalInfo)
            : WriteSourceMode(mode.sourceMode)
    };

    private static object WriteTargetMode(DisplayConfig.DISPLAYCONFIG_VIDEO_SIGNAL_INFO signal) => new
    {
        targetVideoSignalInfo = new
        {
            signal.pixelRate,
            hSyncFreq = WriteRational(signal.hSyncFreq),
            vSyncFreq = WriteRational(signal.vSyncFreq),
            activeSize = WriteRegion(signal.activeSize),
            totalSize = WriteRegion(signal.totalSize),
            videoStandard = signal.videoStandard.ToString(),
            scanLineOrdering = signal.scanLineOrdering.ToString()
        }
    };

    private static object WriteSourceMode(DisplayConfig.DISPLAYCONFIG_SOURCE_MODE source) => new
    {
        sourceMode = new
        {
            source.width,
            source.height,
            pixelFormat = source.pixelFormat.ToString(),
            position = new { source.position.x, source.position.y }
        }
    };

    private static object WriteLuid(DisplayConfig.LUID luid) => new { luid.LowPart, luid.HighPart };

    private static object WriteRational(DisplayConfig.DISPLAYCONFIG_RATIONAL value) =>
        new { numerator = value.Numerator, denominator = value.Denominator };

    private static object WriteRegion(DisplayConfig.DISPLAYCONFIG_2DREGION region) => new { region.cx, region.cy };

    /// <summary>Throws if the text is not a complete profile.</summary>
    public static Profile Read(Stream json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;

        string? audioDevice = root.GetProperty("defaultAudioDevice").GetString();

        return new Profile(
            ReadArray(root, "pathInfoArray", ReadPath),
            ReadArray(root, "modeInfoArray", ReadMode),
            ReadArray(root, "additionalInfo", ReadMonitor),
            audioDevice);
    }

    private static T[] ReadArray<T>(JsonElement root, string name, Func<JsonElement, T> read) =>
        root.GetProperty(name).EnumerateArray().Select(read).ToArray();

    private static DisplayConfig.DISPLAYCONFIG_PATH_INFO ReadPath(JsonElement path)
    {
        JsonElement source = path.GetProperty("sourceInfo");
        JsonElement target = path.GetProperty("targetInfo");

        return new DisplayConfig.DISPLAYCONFIG_PATH_INFO
        {
            sourceInfo = new DisplayConfig.DISPLAYCONFIG_PATH_SOURCE_INFO
            {
                adapterId = ReadLuid(source.GetProperty("adapterId")),
                id = ReadUInt(source, "id"),
                modeInfoIdx = ReadUInt(source, "modeInfoIdx"),
                statusFlags = ReadEnum<DisplayConfig.DISPLAYCONFIG_SOURCE_STATUS>(source, "statusFlags")
            },
            targetInfo = new DisplayConfig.DISPLAYCONFIG_PATH_TARGET_INFO
            {
                adapterId = ReadLuid(target.GetProperty("adapterId")),
                id = ReadUInt(target, "id"),
                modeInfoIdx = ReadUInt(target, "modeInfoIdx"),
                outputTechnology = ReadEnum<DisplayConfig.DISPLAYCONFIG_VIDEO_OUTPUT_TECHNOLOGY>(target, "outputTechnology"),
                rotation = ReadEnum<DisplayConfig.DISPLAYCONFIG_ROTATION>(target, "rotation"),
                scaling = ReadEnum<DisplayConfig.DISPLAYCONFIG_SCALING>(target, "scaling"),
                refreshRate = ReadRational(target.GetProperty("refreshRate")),
                scanLineOrdering = ReadEnum<DisplayConfig.DISPLAYCONFIG_SCANLINE_ORDERING>(target, "scanLineOrdering"),
                targetAvailable = target.GetProperty("targetAvailable").GetBoolean(),
                statusFlags = ReadEnum<DisplayConfig.DISPLAYCONFIG_PATH_TARGET_STATUS>(target, "statusFlags")
            },
            flags = ReadUInt(path, "flags")
        };
    }

    private static DisplayConfig.DISPLAYCONFIG_MODE_INFO ReadMode(JsonElement element)
    {
        DisplayConfig.DISPLAYCONFIG_MODE_INFO mode = new()
        {
            id = ReadUInt(element, "id"),
            adapterId = ReadLuid(element.GetProperty("adapterId")),
            infoType = ReadEnum<DisplayConfig.DISPLAYCONFIG_MODE_INFO_TYPE>(element, "infoType")
        };

        JsonElement union = element.GetProperty("mode");

        if (mode.infoType == DisplayConfig.DISPLAYCONFIG_MODE_INFO_TYPE.DISPLAYCONFIG_MODE_INFO_TYPE_TARGET)
        {
            JsonElement signal = union.GetProperty("targetVideoSignalInfo");
            mode.targetMode.targetVideoSignalInfo = new DisplayConfig.DISPLAYCONFIG_VIDEO_SIGNAL_INFO
            {
                pixelRate = signal.GetProperty("pixelRate").GetUInt64(),
                hSyncFreq = ReadRational(signal.GetProperty("hSyncFreq")),
                vSyncFreq = ReadRational(signal.GetProperty("vSyncFreq")),
                activeSize = ReadRegion(signal.GetProperty("activeSize")),
                totalSize = ReadRegion(signal.GetProperty("totalSize")),
                videoStandard = ReadEnum<DisplayConfig.D3DKMDT_VIDEO_SIGNAL_STANDARD>(signal, "videoStandard"),
                scanLineOrdering = ReadEnum<DisplayConfig.DISPLAYCONFIG_SCANLINE_ORDERING>(signal, "scanLineOrdering")
            };
        }
        else if (mode.infoType == DisplayConfig.DISPLAYCONFIG_MODE_INFO_TYPE.DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE)
        {
            JsonElement source = union.GetProperty("sourceMode");
            JsonElement position = source.GetProperty("position");
            mode.sourceMode = new DisplayConfig.DISPLAYCONFIG_SOURCE_MODE
            {
                width = ReadUInt(source, "width"),
                height = ReadUInt(source, "height"),
                pixelFormat = ReadEnum<DisplayConfig.DISPLAYCONFIG_PIXELFORMAT>(source, "pixelFormat"),
                position = new DisplayConfig.POINTL
                {
                    x = position.GetProperty("x").GetInt32(),
                    y = position.GetProperty("y").GetInt32()
                }
            };
        }

        return mode;
    }

    // The names stay Base64 encoded here, as before. See the note on RemapByMonitorName.
    private static DisplayConfig.MonitorAdditionalInfo ReadMonitor(JsonElement info) => new()
    {
        manufactureId = info.GetProperty("manufactureId").GetUInt16(),
        productCodeId = info.GetProperty("productCodeId").GetUInt16(),
        valid = info.GetProperty("valid").GetBoolean(),
        monitorDevicePath = info.GetProperty("monitorDevicePath").GetString()!,
        monitorFriendlyDevice = info.GetProperty("monitorFriendlyDevice").GetString()!
    };

    private static uint ReadUInt(JsonElement parent, string name) => parent.GetProperty(name).GetUInt32();

    private static DisplayConfig.LUID ReadLuid(JsonElement element) => new()
    {
        LowPart = ReadUInt(element, "LowPart"),
        HighPart = element.GetProperty("HighPart").GetInt32()
    };

    private static DisplayConfig.DISPLAYCONFIG_RATIONAL ReadRational(JsonElement element) => new()
    {
        Numerator = ReadUInt(element, "numerator"),
        Denominator = ReadUInt(element, "denominator")
    };

    private static DisplayConfig.DISPLAYCONFIG_2DREGION ReadRegion(JsonElement element) => new()
    {
        cx = ReadUInt(element, "cx"),
        cy = ReadUInt(element, "cy")
    };

    private static TEnum ReadEnum<TEnum>(JsonElement parent, string name) where TEnum : struct, Enum
    {
        JsonElement element = parent.GetProperty(name);
        return element.ValueKind == JsonValueKind.Number
            ? (TEnum)Enum.ToObject(typeof(TEnum), element.GetInt64())
            : Enum.Parse<TEnum>(element.GetString()!, ignoreCase: true);
    }
}