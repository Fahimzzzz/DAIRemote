using System.Text;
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

    private static readonly JsonWriterOptions WriterOptions = new() { Indented = true };

    [ThreadStatic] private static MemoryStream? ScratchBuffer;

    public static string Write(Profile profile)
    {
        MemoryStream buffer = ScratchBuffer ??= new MemoryStream();
        buffer.SetLength(0);

        using Utf8JsonWriter writer = new(buffer, WriterOptions);

        writer.WriteStartObject();

        writer.WriteStartArray("pathInfoArray");
        foreach (DisplayConfig.DISPLAYCONFIG_PATH_INFO path in profile.Paths)
        {
            WritePath(writer, path);
        }
        writer.WriteEndArray();

        writer.WriteStartArray("modeInfoArray");
        foreach (DisplayConfig.DISPLAYCONFIG_MODE_INFO mode in profile.Modes)
        {
            WriteMode(writer, mode);
        }
        writer.WriteEndArray();

        writer.WriteStartArray("additionalInfo");
        foreach (DisplayConfig.MonitorAdditionalInfo info in profile.Monitors)
        {
            WriteMonitor(writer, info);
        }
        writer.WriteEndArray();

        if (profile.AudioDevice == null)
        {
            writer.WriteNull("defaultAudioDevice");
        }
        else
        {
            writer.WriteString("defaultAudioDevice", profile.AudioDevice);
        }

        writer.WriteEndObject();
        writer.Flush();

        return Encoding.UTF8.GetString(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
    }

    private static void WritePath(Utf8JsonWriter writer, DisplayConfig.DISPLAYCONFIG_PATH_INFO path)
    {
        DisplayConfig.DISPLAYCONFIG_PATH_SOURCE_INFO source = path.sourceInfo;
        DisplayConfig.DISPLAYCONFIG_PATH_TARGET_INFO target = path.targetInfo;

        writer.WriteStartObject();

        writer.WriteStartObject("sourceInfo");
        WriteLuid(writer, "adapterId", source.adapterId);
        writer.WriteNumber("id", source.id);
        writer.WriteNumber("modeInfoIdx", source.modeInfoIdx);
        writer.WriteString("statusFlags", source.statusFlags.ToString());
        writer.WriteEndObject();

        writer.WriteStartObject("targetInfo");
        WriteLuid(writer, "adapterId", target.adapterId);
        writer.WriteNumber("id", target.id);
        writer.WriteNumber("modeInfoIdx", target.modeInfoIdx);
        writer.WriteString("outputTechnology", target.outputTechnology.ToString());
        writer.WriteString("rotation", target.rotation.ToString());
        writer.WriteString("scaling", target.scaling.ToString());
        writer.WriteStartObject("refreshRate");
        writer.WriteNumber("numerator", target.refreshRate.Numerator);
        writer.WriteNumber("denominator", target.refreshRate.Denominator);
        writer.WriteEndObject();
        writer.WriteString("scanLineOrdering", target.scanLineOrdering.ToString());
        writer.WriteBoolean("targetAvailable", target.targetAvailable);
        writer.WriteString("statusFlags", target.statusFlags.ToString());
        writer.WriteEndObject();

        writer.WriteNumber("flags", path.flags);

        writer.WriteEndObject();
    }

    private static void WriteMode(Utf8JsonWriter writer, DisplayConfig.DISPLAYCONFIG_MODE_INFO mode)
    {
        writer.WriteStartObject();

        writer.WriteNumber("id", mode.id);
        WriteLuid(writer, "adapterId", mode.adapterId);
        writer.WriteString("infoType", mode.infoType.ToString());

        writer.WriteStartObject("mode");
        if (mode.infoType == DisplayConfig.DISPLAYCONFIG_MODE_INFO_TYPE.DISPLAYCONFIG_MODE_INFO_TYPE_TARGET)
        {
            WriteTargetMode(writer, mode.targetMode.targetVideoSignalInfo);
        }
        else
        {
            WriteSourceMode(writer, mode.sourceMode);
        }
        writer.WriteEndObject();

        writer.WriteEndObject();
    }

    private static void WriteTargetMode(Utf8JsonWriter writer, DisplayConfig.DISPLAYCONFIG_VIDEO_SIGNAL_INFO signal)
    {
        writer.WriteStartObject("targetVideoSignalInfo");

        writer.WriteNumber("pixelRate", signal.pixelRate);
        writer.WriteStartObject("hSyncFreq");
        writer.WriteNumber("numerator", signal.hSyncFreq.Numerator);
        writer.WriteNumber("denominator", signal.hSyncFreq.Denominator);
        writer.WriteEndObject();
        writer.WriteStartObject("vSyncFreq");
        writer.WriteNumber("numerator", signal.vSyncFreq.Numerator);
        writer.WriteNumber("denominator", signal.vSyncFreq.Denominator);
        writer.WriteEndObject();
        WriteRegion(writer, "activeSize", signal.activeSize);
        WriteRegion(writer, "totalSize", signal.totalSize);
        writer.WriteString("videoStandard", signal.videoStandard.ToString());
        writer.WriteString("scanLineOrdering", signal.scanLineOrdering.ToString());

        writer.WriteEndObject();
    }

    private static void WriteSourceMode(Utf8JsonWriter writer, DisplayConfig.DISPLAYCONFIG_SOURCE_MODE source)
    {
        writer.WriteStartObject("sourceMode");

        writer.WriteNumber("width", source.width);
        writer.WriteNumber("height", source.height);
        writer.WriteString("pixelFormat", source.pixelFormat.ToString());
        writer.WriteStartObject("position");
        writer.WriteNumber("x", source.position.x);
        writer.WriteNumber("y", source.position.y);
        writer.WriteEndObject();

        writer.WriteEndObject();
    }

    private static void WriteMonitor(Utf8JsonWriter writer, DisplayConfig.MonitorAdditionalInfo info)
    {
        writer.WriteStartObject();

        writer.WriteNumber("manufactureId", (int)info.manufactureId);
        writer.WriteNumber("productCodeId", (int)info.productCodeId);
        writer.WriteBoolean("valid", info.valid);
        writer.WriteString("monitorDevicePath", info.monitorDevicePath ?? string.Empty);
        writer.WriteString("monitorFriendlyDevice", info.monitorFriendlyDevice ?? string.Empty);

        writer.WriteEndObject();
    }

    private static void WriteLuid(Utf8JsonWriter writer, string name, DisplayConfig.LUID luid)
    {
        writer.WriteStartObject(name);
        writer.WriteNumber("LowPart", luid.LowPart);
        writer.WriteNumber("HighPart", luid.HighPart);
        writer.WriteEndObject();
    }

    private static void WriteRegion(Utf8JsonWriter writer, string name, DisplayConfig.DISPLAYCONFIG_2DREGION region)
    {
        writer.WriteStartObject(name);
        writer.WriteNumber("cx", region.cx);
        writer.WriteNumber("cy", region.cy);
        writer.WriteEndObject();
    }

    /// <summary>Throws if the text is not a complete profile.</summary>
    public static Profile Read(Stream json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return ReadDocument(document.RootElement);
    }

    public static Profile ReadBytes(byte[] json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return ReadDocument(document.RootElement);
    }

    private static Profile ReadDocument(JsonElement root)
    {
        string? audioDevice = root.GetProperty("defaultAudioDevice").GetString();

        return new Profile(
            ReadArray(root, "pathInfoArray", ReadPath),
            ReadArray(root, "modeInfoArray", ReadMode),
            ReadArray(root, "additionalInfo", ReadMonitor),
            audioDevice);
    }

    private static T[] ReadArray<T>(JsonElement root, string name, Func<JsonElement, T> read)
    {
        JsonElement array = root.GetProperty(name);

        T[] items = new T[array.GetArrayLength()];
        int index = 0;
        foreach (JsonElement element in array.EnumerateArray())
        {
            items[index++] = read(element);
        }

        return items;
    }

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

        if (element.ValueKind == JsonValueKind.Number)
        {
            return (TEnum)Enum.ToObject(typeof(TEnum), element.GetInt64());
        }

        return EnumNames<TEnum>.Lookup(element.GetString()!);
    }

    private static class EnumNames<TEnum> where TEnum : struct, Enum
    {
        private static readonly Dictionary<string, TEnum> Index = Build();

        internal static TEnum Lookup(string text)
        {
            TEnum value;
            if (Index.TryGetValue(text, out value))
            {
                return value;
            }

            return Enum.Parse<TEnum>(text, ignoreCase: true);
        }

        private static Dictionary<string, TEnum> Build()
        {
            Dictionary<string, TEnum> index = new(StringComparer.OrdinalIgnoreCase);

            foreach (object boxed in Enum.GetNames(typeof(TEnum)))
            {
                string member = (string)boxed;
                if (!index.TryAdd(member, Enum.Parse<TEnum>(member, false)))
                {
                    return new Dictionary<string, TEnum>(StringComparer.OrdinalIgnoreCase);
                }
            }

            return index;
        }
    }
}