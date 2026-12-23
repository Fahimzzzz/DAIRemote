namespace DAIRemote.Tests
{
    using System;
    using System.Reflection;
    using System.Threading;
    using System.Windows.Forms;
    using Xunit;

    public class SystemTrayTest
    {
        private static void RunOnSta(Action action)
        {
            Exception? captured = null;
            var thread = new Thread(() =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    captured = ex;
                }
            });

            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join(TimeSpan.FromSeconds(10));

            if (thread.IsAlive)
            {
                throw new TimeoutException("STA test operation stalled and did not finish within 10 seconds.");
            }

            if (captured is not null)
            {
                throw new AggregateException("STA test operation threw an exception.", captured);
            }
        }

        [Fact]
        public void HideIconTest()
        {
            RunOnSta(() =>
            {
                using var form = new Form();
                var manager = new TrayIconManager(form);
                var notifyIconField = typeof(TrayIconManager).GetField(
                    "trayIcon",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                Assert.NotNull(notifyIconField);

                var notifyIcon = notifyIconField.GetValue(manager) as NotifyIcon;
                Assert.NotNull(notifyIcon);

                notifyIcon.Visible = true;
                manager.HideIcon();
                Assert.False(notifyIcon.Visible);
            });
        }

        [Fact]
        public void ShowIconTest()
        {
            RunOnSta(() =>
            {
                using var form = new Form();
                var manager = new TrayIconManager(form);
                var notifyIconField = typeof(TrayIconManager).GetField(
                    "trayIcon",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                Assert.NotNull(notifyIconField);

                var notifyIcon = notifyIconField.GetValue(manager) as NotifyIcon;
                Assert.NotNull(notifyIcon);

                notifyIcon.Visible = false;
                manager.ShowIcon();
                Assert.True(notifyIcon.Visible);
            });
        }

        [Fact]
        public void Constructor_Completes()
        {
            RunOnSta(() =>
            {
                using var form = new Form();
                var manager = new TrayIconManager(form);
                Assert.NotNull(manager);
            });
        }

        [Fact]
        public void TrayMenu_Populates()
        {
            RunOnSta(() =>
            {
                using var form = new Form();
                using var trayMenu = new ContextMenuStrip();
                var manager = new TrayIconManager(form);

                var populateTrayMenuMethod = typeof(TrayIconManager).GetMethod(
                    "PopulateTrayMenu",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                Assert.NotNull(populateTrayMenuMethod);

                populateTrayMenuMethod.Invoke(manager, new object[] { trayMenu });
                Assert.NotEmpty(trayMenu.Items);
            });
        }

        [Fact]
        public void TrayIconManager_HasShowIcon()
        {
            RunOnSta(() =>
            {
                using var form = new Form();
                var manager = new TrayIconManager(form);

                var method = manager.GetType().GetMethod("ShowIcon");
                Assert.NotNull(method);
            });
        }

        [Fact]
        public void OnShow_SetsNormalWindowState()
        {
            RunOnSta(() =>
            {
                using var form = new Form { WindowState = FormWindowState.Minimized };
                var manager = new TrayIconManager(form);

                manager.OnShow(this, EventArgs.Empty);

                Assert.Equal(FormWindowState.Normal, form.WindowState);
            });
        }
    }
}