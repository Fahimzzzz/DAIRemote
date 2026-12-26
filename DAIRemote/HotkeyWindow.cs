namespace DAIRemote;

// A hidden window whose only job is to receive WM_HOTKEY.
internal sealed class HotkeyWindow : NativeWindow
{
    private const int WM_HOTKEY = 0x0312;
    private readonly Action<int> onHotkey;

    public HotkeyWindow(Action<int> onHotkey)
    {
        this.onHotkey = onHotkey;
        CreateHandle(new CreateParams());
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY)
        {
            onHotkey(m.WParam.ToInt32());
        }
        base.WndProc(ref m);
    }

    // NativeWindow ignores callback exceptions by default, so report them as a Form would.
    protected override void OnThreadException(Exception e) => Application.OnThreadException(e);
}