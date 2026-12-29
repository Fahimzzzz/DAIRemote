using System.Text.Json;

namespace UDPServerManager;

// Stores the allowed and blocked devices as JSON files.
public class DeviceHistoryManager(string? folderPath = null)
{
    private const string AllowedFile = "deviceHistory.json";
    private const string BlockedFile = "blockedDevices.json";
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly string folder = folderPath ?? DefaultFolder();

    private static string DefaultFolder()
        => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DAIRemote");

    public record DeviceHistoryEntry(string DeviceName, string IpAddress, DateTime Timestamp);

    private sealed class FileState(string filePath)
    {
        public string FilePath = filePath;
        public List<DeviceHistoryEntry> Entries = [];
        public HashSet<string> IpAddresses = [];
        public long Size = long.MinValue;      // long.MinValue = never read
        public long ModifiedTicks = long.MinValue;
        public long CheckedAt = long.MinValue; // Stopwatch timestamp of the last stat
    }

    private static readonly long ValidateWindow = System.Diagnostics.Stopwatch.Frequency / 5;

    private readonly FileState allowed = new(Path.Combine(folderPath ?? DefaultFolder(), AllowedFile));
    private readonly FileState blocked = new(Path.Combine(folderPath ?? DefaultFolder(), BlockedFile));

    public bool SearchDeviceHistory(string ipAddress) => Contains(allowed, ipAddress);

    public bool IsDeviceBlocked(string ipAddress) => Contains(blocked, ipAddress);

    public void SaveDeviceHistory(string ipAddress, string deviceName = "") => Add(allowed, ipAddress, deviceName);

    public void BlockDevice(string ipAddress, string deviceName = "")
    {
        // Block first, so that a failure never leaves the device only removed.
        Add(blocked, ipAddress, deviceName);

        if (Read(allowed).Entries.RemoveAll(e => e.IpAddress == ipAddress) > 0)
        {
            allowed.IpAddresses.Remove(ipAddress);
            Save(allowed);
        }
    }

    private bool Contains(FileState state, string ipAddress) => Read(state).IpAddresses.Contains(ipAddress);

    private void Add(FileState state, string ipAddress, string deviceName)
    {
        if (Read(state).IpAddresses.Contains(ipAddress)) return;

        state.IpAddresses.Add(ipAddress);
        state.Entries.Add(new DeviceHistoryEntry(deviceName, ipAddress, DateTime.Now));
        Save(state);
    }

    private FileState Read(FileState state)
    {
        var timestamp = System.Diagnostics.Stopwatch.GetTimestamp();
        if (state.CheckedAt != long.MinValue && timestamp - state.CheckedAt < ValidateWindow) return state;

        var info = new FileInfo(state.FilePath);
        var size = info.Exists ? info.Length : -1;
        var modifiedTicks = info.Exists ? info.LastWriteTimeUtc.Ticks : -1;
        if (state.Size == size && state.ModifiedTicks == modifiedTicks)
        {
            state.CheckedAt = timestamp;
            return state;
        }

        string json = size < 0 ? "" : File.ReadAllText(state.FilePath);
        var entries = string.IsNullOrWhiteSpace(json)
            ? []
            : JsonSerializer.Deserialize<List<DeviceHistoryEntry>>(json) ?? [];

        var ipAddresses = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            ipAddresses.Add(entry.IpAddress);
        }

        state.Entries = entries;
        state.IpAddresses = ipAddresses;
        state.Size = size;
        state.ModifiedTicks = modifiedTicks;
        return state;
    }

    // Write a temporary file, then replace, so that a crash cannot truncate the list.
    private void Save(FileState state)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(state.FilePath + ".tmp", JsonSerializer.Serialize(state.Entries, JsonOptions));
        File.Move(state.FilePath + ".tmp", state.FilePath, overwrite: true);

        // Take the new signature from the file we just wrote, so the next check
        // recognises our own write instead of re-reading it.
        var info = new FileInfo(state.FilePath);
        state.Size = info.Exists ? info.Length : -1;
        state.ModifiedTicks = info.Exists ? info.LastWriteTimeUtc.Ticks : -1;
        state.CheckedAt = System.Diagnostics.Stopwatch.GetTimestamp();
    }
}