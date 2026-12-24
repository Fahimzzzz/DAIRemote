using System.Runtime.InteropServices;

namespace UDPServerManager;

public class SpecialKeys
{
    private const int ExtendedKey = 0x1;
    private const int KeyReleased = 0x2;

    // Windows key
    public const byte LWin = 0x5B;

    // Media keys
    public const byte nextTrack = 0xB0;
    public const byte previousTrack = 0xB1;
    public const byte playPauseTrack = 0xB3;

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte bVk, byte bScan, int dwFlags, int dwExtraInfo);

    public static void PressKey(byte key)
    {
        KeyDown(key);
        KeyUp(key);
    }

    public static void KeyDown(byte key) => keybd_event(key, 0, ExtendedKey, 0);

    public static void KeyUp(byte key) => keybd_event(key, 0, ExtendedKey | KeyReleased, 0);
}