using System.Runtime.InteropServices;

namespace UDPServerManager;

class MouseManager
{
    [Flags]
    public enum MouseEventFlags
    {
        LeftDown = 0x00000002,
        LeftUp = 0x00000004,
        RightDown = 0x00000008,
        RightUp = 0x00000010,
        MiddleDown = 0x00000020,
        MiddleUp = 0x00000040,
        Wheel = 0x00000800
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MousePoint
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out MousePoint point);

    [DllImport("user32.dll")]
    private static extern void mouse_event(int dwFlags, int dx, int dy, int dwData, int dwExtraInfo);

    public static void MoveBy(int dx, int dy)
    {
        if ((dx != 0 || dy != 0) && GetCursorPos(out MousePoint point))
        {
            _ = SetCursorPos(point.X + dx, point.Y + dy);
        }
    }

    // Button and wheel events act at the current cursor position.
    public static void MouseEvent(MouseEventFlags flags, int data = 0) => mouse_event((int)flags, 0, 0, data, 0);
}
