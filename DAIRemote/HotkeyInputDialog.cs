namespace DAIRemote;

// Captures a key combination. It does not register or save anything.
public partial class HotkeyInputDialog : Form
{
    public uint Modifiers { get; private set; }
    public uint KeyCode { get; private set; }

    /// <summary>Raised when the user clicks Clear. The dialog stays open.</summary>
    public event Action? Cleared;

    public HotkeyInputDialog(string action, string currentHotkey)
    {
        InitializeComponent();
        Text = $"Set Hotkey for {action}";
        HotkeyInputBox.Text = currentHotkey;

        HotkeyInputBox.KeyDown += (s, e) => CaptureKeys(e);
        HotkeyFormClearBtn.Click += (s, e) => Clear();

        // Enter means OK and Esc means Cancel
        AcceptButton = HotkeyFormOkBtn;
        CancelButton = HotkeyFormCancelBtn;
    }

    private void CaptureKeys(KeyEventArgs e)
    {
        Modifiers = 0;
        if (e.Control) Modifiers |= HotkeyManager.MOD_CONTROL;
        if (e.Alt) Modifiers |= HotkeyManager.MOD_ALT;
        if (e.Shift) Modifiers |= HotkeyManager.MOD_SHIFT;
        KeyCode = (uint)e.KeyCode;

        HotkeyInputBox.Text = $"{(e.Control ? "Ctrl+" : "")}{(e.Alt ? "Alt+" : "")}{(e.Shift ? "Shift+" : "")}{e.KeyCode}";
    }

    private void Clear()
    {
        HotkeyInputBox.Text = "Cleared";
        Modifiers = 0;
        KeyCode = 0;
        Cleared?.Invoke();
        HotkeyInputBox.Focus();
    }
}