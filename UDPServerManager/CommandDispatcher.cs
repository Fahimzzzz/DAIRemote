using DisplayProfileManager;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace UDPServerManager;

// Parses one client command and executes it.
internal sealed class CommandDispatcher(Action<string> reply)
{
    private static readonly Regex SendKeysSpecial = new("[+^%~(){}]");
    private float carryX, carryY;

    private static AudioManager.AudioDeviceManager Audio => AudioManager.AudioDeviceManager.GetInstance();

    public void Execute(string command)
    {
        string[] parts = command.Split(' ', 2);
        string arg = parts.Length > 1 ? parts[1] : "";

        switch (parts[0])
        {
            case "MOUSE_MOVE":
                string[] delta = arg.Split(' ');
                if (delta.Length >= 2 && TryNumber(delta[0], out float dx) && TryNumber(delta[1], out float dy))
                {
                    Move(dx, dy);
                }
                break;
            case "MOUSE_LMB":
                Click(MouseManager.MouseEventFlags.LeftDown, MouseManager.MouseEventFlags.LeftUp);
                break;
            case "MOUSE_RMB":
                Click(MouseManager.MouseEventFlags.RightDown, MouseManager.MouseEventFlags.RightUp);
                break;
            case "MOUSE_MMB":
                Click(MouseManager.MouseEventFlags.MiddleDown, MouseManager.MouseEventFlags.MiddleUp);
                break;
            case "MOUSE_LMB_HOLD":
                MouseManager.MouseEvent(MouseManager.MouseEventFlags.LeftDown);
                break;
            case "MOUSE_SCROLL":
                if (TryNumber(arg, out float scroll))
                {
                    MouseManager.MouseEvent(MouseManager.MouseEventFlags.Wheel, (int)scroll);
                }
                break;
            case "KEYBOARD_WRITE":
                Type(arg);
                break;
            case "AUDIO":
                ExecuteAudio(arg);
                break;
            case "AudioVolume":
                if (TryNumber(arg, out float volume))
                {
                    Audio.SetVolume(volume);
                }
                break;
            case "AudioConnect":
                Audio.SetDefaultAudioDevice(arg);
                break;
            case "DISPLAY":
                reply("DisplayProfiles: " + JoinProfiles(DisplayConfig.GetDisplayProfiles()));
                break;
            case "DisplayConnect":
                // GetFileName stops a client from leaving the profile folder.
                DisplayConfig.SetDisplaySettings(Path.Combine(DisplayConfig.GetDisplayProfilesDirectory(), Path.GetFileName(arg) + ".json"));
                break;
            case "RestartApplication":
                Application.Restart();
                Environment.Exit(0);
                break;
            case "HOST":
                reply("HostName: " + Environment.MachineName);
                break;
            default:
                Console.WriteLine("Unknown command: " + command);
                break;
        }
    }

    // The client always sends '.' decimals, whatever the Windows locale is.
    private static bool TryNumber(string text, out float value) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && float.IsFinite(value);

    // Carry the fraction so that small movements add up equally in both directions.
    private void Move(float dx, float dy)
    {
        carryX += dx;
        carryY += dy;
        int x = (int)carryX, y = (int)carryY;
        carryX -= x;
        carryY -= y;
        MouseManager.MoveBy(x, y);
    }

    private static void Click(MouseManager.MouseEventFlags down, MouseManager.MouseEventFlags up)
    {
        MouseManager.MouseEvent(down);
        Thread.Sleep(25); // Some applications miss a zero-length click.
        MouseManager.MouseEvent(up);
    }

    private static void Type(string keys)
    {
        if (keys.StartsWith("WIN(", StringComparison.Ordinal) && keys.EndsWith(')'))
        {
            string inner = keys[4..^1];
            if (inner.Length == 0)
            {
                SpecialKeys.PressKey(SpecialKeys.LWin);
                return;
            }

            SpecialKeys.KeyDown(SpecialKeys.LWin);
            try
            {
                SendKeys.SendWait(Escape(inner));
            }
            finally
            {
                SpecialKeys.KeyUp(SpecialKeys.LWin); // Never leave the key stuck.
            }
        }
        else if (keys.Length > 0)
        {
            SendKeys.SendWait(Escape(keys));
        }
    }

    // A single character is literal. A longer string is SendKeys syntax, such as {F1}.
    private static string Escape(string keys) => keys.Length == 1 ? SendKeysSpecial.Replace(keys, "{$0}") : keys;

    private static string JoinProfiles(string[] profiles)
    {
        var joined = new StringBuilder();
        foreach (var profile in profiles)
        {
            if (joined.Length > 0) joined.Append(',');
            joined.Append(Path.GetFileNameWithoutExtension(profile));
        }
        return joined.ToString();
    }

    private void ExecuteAudio(string action)
    {
        switch (action)
        {
            case "UP": Audio.IncreaseVolume(5); break;
            case "DOWN": Audio.DecreaseVolume(5); break;
            case "MUTE": Audio.ToggleAudioMute(); break;
            case "TogglePlay": SpecialKeys.PressKey(SpecialKeys.playPauseTrack); break;
            case "PreviousTrack": SpecialKeys.PressKey(SpecialKeys.previousTrack); break;
            case "NextTrack": SpecialKeys.PressKey(SpecialKeys.nextTrack); break;
            case "CycleDevices": Audio.CycleAudioDevice(); break;
            case "RefreshDevices": Audio.RefreshAudioDeviceSubscriptions(); break;
            case "Devices": SendAudioDevices(); break;
        }
    }

    private void SendAudioDevices()
    {
        var names = Audio.ActiveDeviceNames;
        var device = names.Count > 0 ? Audio.DefaultDeviceName : null;
        // The client reads the volume as an integer.
        int volume = device == null ? 0 : (int)Math.Round(Audio.GetVolume());

        reply($"AudioDevices: {string.Join(",", names)}|Volume: {volume}"
            + $"|DefaultAudioDevice: {Audio.DefaultDeviceName ?? "None"}|Mute: {Audio.IsMuted}");
    }
}