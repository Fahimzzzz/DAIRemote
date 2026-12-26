using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;

namespace DAIRemote
{
    internal static class Program
    {
        private const string ElevatedFlag = "--elevated";

        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            // Sets visual styles, text rendering and high DPI mode.
            // See https://aka.ms/applicationconfiguration.
            ApplicationConfiguration.Initialize();

            // Check before elevating, so a second launch shows no admin prompt.
            if (SingleInstance.SignalRunningInstance()) return;

            // The flag prevents a relaunch loop if elevation is not possible.
            if (!IsElevated() && !args.Contains(ElevatedFlag))
            {
                RelaunchElevated();
                return;
            }

            using EventWaitHandle showRequest = SingleInstance.Claim(out bool isFirst);
            if (!isFirst) return;

            DAIRemoteApplicationUI form = new();
            RegisteredWaitHandle wait = ThreadPool.RegisterWaitForSingleObject(showRequest, (_, _) =>
            {
                if (form.IsHandleCreated) form.BeginInvoke(form.ShowFromTray);
            }, null, Timeout.Infinite, executeOnlyOnce: false);

            Application.Run(form);
            _ = wait.Unregister(null);
        }

        private static bool IsElevated()
        {
            using WindowsIdentity identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }

        private static void RelaunchElevated()
        {
            try
            {
                using Process? process = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, ElevatedFlag)
                {
                    UseShellExecute = true,
                    Verb = "runas"
                });
            }
            catch (Win32Exception)
            {
                // The user declined the prompt.
            }
        }
    }
}