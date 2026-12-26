using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;

namespace DAIRemote;

// A named event marks the running instance. Setting it asks that instance to show its window.
internal static class SingleInstance
{
    private const string EventName = @"Local\DAIRemote.ShowWindow";

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);

    public static bool SignalRunningInstance()
    {
        if (!EventWaitHandle.TryOpenExisting(EventName, out EventWaitHandle? found)) return false;
        found.Dispose();

        // During a restart the old instance is still exiting, so look again.
        Thread.Sleep(750);
        if (!EventWaitHandle.TryOpenExisting(EventName, out EventWaitHandle? running)) return false;

        using (running)
        {
            _ = AllowSetForegroundWindow(-1); // Let the running instance take focus.
            _ = running.Set();
        }
        return true;
    }

    // The explicit access rule lets a non-elevated launch signal the elevated instance.
    public static EventWaitHandle Claim(out bool isFirst)
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        EventWaitHandleSecurity security = new();
        security.AddAccessRule(new EventWaitHandleAccessRule(
            identity.User!, EventWaitHandleRights.FullControl, AccessControlType.Allow));

        return EventWaitHandleAcl.Create(false, EventResetMode.AutoReset, EventName, out isFirst, security);
    }
}