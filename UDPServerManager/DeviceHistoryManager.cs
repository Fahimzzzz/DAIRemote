using System.Text.Json;

namespace UDPServerManager;

// Stores the allowed and blocked devices as JSON files.
public class DeviceHistoryManager(string? folderPath = null)
{
    private const string AllowedFile = "deviceHistory.json";
    private const string BlockedFile = "blockedDevices.json";
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly string folder = folderPath
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DAIRemote");

    public record DeviceHistoryEntry(string DeviceName, string IpAddress, DateTime Timestamp);

    public bool SearchDeviceHistory(string ipAddress) => Contains(AllowedFile, ipAddress);

    public bool IsDeviceBlocked(string ipAddress) => Contains(BlockedFile, ipAddress);

    public void SaveDeviceHistory(string ipAddress, string deviceName = "") => Add(AllowedFile, ipAddress, deviceName);

    public void BlockDevice(string ipAddress, string deviceName = "")
    {
        // Block first, so that a failure never leaves the device only removed.
        Add(BlockedFile, ipAddress, deviceName);

        var allowed = Load(AllowedFile);
        if (allowed.RemoveAll(e => e.IpAddress == ipAddress) > 0)
        {
            Save(AllowedFile, allowed);
        }
    }

    private bool Contains(string file, string ipAddress) => Load(file).Exists(e => e.IpAddress == ipAddress);

    private void Add(string file, string ipAddress, string deviceName)
    {
        var entries = Load(file);
        if (!entries.Exists(e => e.IpAddress == ipAddress))
        {
            entries.Add(new DeviceHistoryEntry(deviceName, ipAddress, DateTime.Now));
            Save(file, entries);
        }
    }

    // Corrupt JSON throws, so a damaged blocklist never allows a blocked device.
    private List<DeviceHistoryEntry> Load(string file)
    {
        string path = Path.Combine(folder, file);
        string json = File.Exists(path) ? File.ReadAllText(path) : "";
        return string.IsNullOrWhiteSpace(json) ? [] : JsonSerializer.Deserialize<List<DeviceHistoryEntry>>(json) ?? [];
    }

    // Write a temporary file, then replace, so that a crash cannot truncate the list.
    private void Save(string file, List<DeviceHistoryEntry> entries)
    {
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, file);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(entries, JsonOptions));
        File.Move(path + ".tmp", path, overwrite: true);
    }
}