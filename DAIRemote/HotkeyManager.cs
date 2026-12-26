using DisplayProfileManager;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace DAIRemote;

// Owns the hotkey settings, registrations and callbacks.
public class HotkeyManager : IDisposable
{
    // Modifier keys
    internal const uint MOD_ALT = 0x0001;
    internal const uint MOD_CONTROL = 0x0002;
    internal const uint MOD_SHIFT = 0x0004;

    private readonly AudioManager.AudioDeviceManager audioManager = AudioManager.AudioDeviceManager.GetInstance();
    public Dictionary<string, HotkeyConfig> hotkeyConfigs;
    private readonly string ConfigFilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DAIRemote/hotkeys.json");

    private readonly HotkeyWindow window;

    public HotkeyManager()
    {
        window = new HotkeyWindow(OnHotkeyPressed);
        LoadHotkeyConfigs();
    }

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private static int HotkeyId(string action) => action.GetHashCode();

    private void Register(HotkeyConfig config) =>
        _ = RegisterHotKey(window.Handle, HotkeyId(config.Action), config.Modifiers, config.Key);

    private void Unregister(HotkeyConfig config) =>
        _ = UnregisterHotKey(window.Handle, HotkeyId(config.Action));

    private void UnregisterHotkey(string action)
    {
        if (hotkeyConfigs.TryGetValue(action, out HotkeyConfig? config))
        {
            Unregister(config);
            hotkeyConfigs.Remove(action);
            SaveHotkeyConfigs();
        }
    }

    public string GetHotkeyText(HotkeyConfig config)
    {
        List<string> keys = [];
        if ((config.Modifiers & MOD_CONTROL) != 0) keys.Add("CTRL");
        if ((config.Modifiers & MOD_ALT) != 0) keys.Add("ALT");
        if ((config.Modifiers & MOD_SHIFT) != 0) keys.Add("SHIFT");
        keys.Add(((Keys)config.Key).ToString());
        return string.Join(" + ", keys);
    }

    public void LoadHotkeyConfigs()
    {
        if (!File.Exists(ConfigFilePath))
        {
            hotkeyConfigs = [];
            return;
        }

        using FileStream fs = File.OpenRead(ConfigFilePath);
        hotkeyConfigs = JsonSerializer.Deserialize<Dictionary<string, HotkeyConfig>>(fs) ?? [];
    }

    private void SaveHotkeyConfigs()
    {
        File.WriteAllText(ConfigFilePath, JsonSerializer.Serialize(hotkeyConfigs));
    }

    public void InitializeHotkeys()
    {
        RegisterHotkeys();
        RegisterCallbacks();
    }

    public void RegisterHotkeys()
    {
        foreach (var config in hotkeyConfigs.Values)
        {
            Register(config);
        }
    }

    public void UnregisterHotkeys()
    {
        foreach (var config in hotkeyConfigs.Values)
        {
            Unregister(config);
        }
    }

    public void RegisterCallbacks()
    {
        // Register Display Callbacks
        foreach (string profile in DisplayConfig.GetDisplayProfiles())
        {
            SetCallback(Path.GetFileNameWithoutExtension(profile), () => DisplayConfig.SetDisplaySettings(profile));
        }

        // Register Audio Cycling Callback
        SetCallback("Audio Cycling", audioManager.CycleAudioDevice);

        // Register Audio Callbacks
        foreach (string device in audioManager.ActiveDeviceNames)
        {
            SetCallback(device, () => audioManager.SetDefaultAudioDevice(device));
        }
    }

    private void SetCallback(string action, Action callback)
    {
        if (hotkeyConfigs.TryGetValue(action, out HotkeyConfig? config))
        {
            config.Callback = callback;
        }
    }

    public void ShowHotkeyInput(string action, Action functionAction)
    {
        string current = hotkeyConfigs.TryGetValue(action, out HotkeyConfig? config) ? GetHotkeyText(config) : "";

        using HotkeyInputDialog dialog = new(action, current);
        dialog.Cleared += () => UnregisterHotkey(action);

        if (dialog.ShowDialog() == DialogResult.OK && dialog.KeyCode != 0)
        {
            RegisterNewHotkey(action, new HotkeyConfig
            {
                Action = action,
                Modifiers = dialog.Modifiers,
                Key = dialog.KeyCode,
                Callback = functionAction
            });
        }
    }

    private void RegisterNewHotkey(string action, HotkeyConfig newConfig)
    {
        UnregisterHotkey(action);
        hotkeyConfigs[action] = newConfig;
        SaveHotkeyConfigs();
        Register(newConfig);
    }

    private void OnHotkeyPressed(int id) =>
        hotkeyConfigs.Values.FirstOrDefault(h => HotkeyId(h.Action) == id)?.Callback?.Invoke();

    public void Dispose()
    {
        UnregisterHotkeys();
        window.DestroyHandle();
    }
}