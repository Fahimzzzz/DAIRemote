using System.Text;
using DisplayProfileManager;

namespace DAIRemote;

public class SystemTray
{
    private NotifyIcon trayIcon;
    private ContextMenuStrip trayMenu;
    private readonly Form form;
    private readonly HotkeyManager hotkeyManager;
    private readonly AudioManager.AudioDeviceManager audioManager;
    public bool minimized = true;
    // Signature of the state the live tray menu currently renders.
    private string? renderedSignature;

    private static readonly Font MenuFontValue = new("Segoe UI Variable", 9, FontStyle.Regular);

    private readonly Image aboutIcon;
    private readonly Image deleteProfileIcon;
    private readonly Image exitIcon;
    private readonly Image monitorIcon;
    private readonly Image saveProfileIcon;
    private readonly Image addProfileIcon;
    private readonly Image setHotkeyIcon;
    private readonly Image audioCyclingIcon;
    private readonly Image audioIcon;
    private readonly Image restartIcon;

    public SystemTray(Form form)
    {
        this.form = form;

        aboutIcon = Properties.Resources.About.ToBitmap();
        deleteProfileIcon = Properties.Resources.DeleteProfile.ToBitmap();
        exitIcon = Properties.Resources.Exit.ToBitmap();
        monitorIcon = Properties.Resources.Monitor;
        saveProfileIcon = Properties.Resources.SaveProfile.ToBitmap();
        addProfileIcon = Properties.Resources.AddProfile.ToBitmap();
        setHotkeyIcon = Properties.Resources.MonitorSetHotkey.ToBitmap();
        audioCyclingIcon = Properties.Resources.AudioCycling.ToBitmap();
        audioIcon = Properties.Resources.Audio.ToBitmap();
        restartIcon = Properties.Resources.RestartApplication.ToBitmap();

        audioManager = AudioManager.AudioDeviceManager.GetInstance();
        // Registers any prexisting hotkeys, otherwise initializes
        // an empty dictionary in preparation for hotkeys.
        hotkeyManager = new HotkeyManager();
        hotkeyManager.InitializeHotkeys();

        InitializeTrayIcon();
        DisplayConfig.NotificationRequested += OnNotificationRequested;
        DAIRemoteApplicationUI.NotificationRequested += OnNotificationRequested;
    }

    public HotkeyManager GetHotkeyManager()
    {
        return this.hotkeyManager;
    }

    private void InitializeTrayIcon()
    {
        trayMenu = CreateTrayMenu();
        trayIcon = new NotifyIcon
        {
            Text = "DAIRemote",
            Icon = Properties.Resources.DAIRemoteLogoIcon,
            ContextMenuStrip = trayMenu,
            Visible = true
        };

        // Listen for display profile changes
        DisplayProfileWatcher.Initialize(DisplayConfig.GetDisplayProfilesDirectory());
        DisplayProfileWatcher.ProfileChanged += OnProfilesChanged;

        // Listen to AudioDeviceManager's event handler for changes
        audioManager.AudioDevicesUpdated += OnAudioDevicesChanged;

        trayIcon.DoubleClick += (s, e) => ShowForm();
    }

    private ContextMenuStrip CreateTrayMenu()
    {
        ContextMenuStrip menu = new()
        {
            ForeColor = Color.Black,
            ShowImageMargin = true,
            Font = MenuFontValue,
            AutoSize = true,
        };

        PopulateTrayMenu(menu);

        return menu;
    }

    public void RefreshSystemTray()
    {
        _ = form.BeginInvoke((System.Windows.Forms.MethodInvoker)delegate
        {
            hotkeyManager.InitializeHotkeys();
            PopulateTrayMenu(trayMenu);
        });
    }

    private void RestartApplication(object? sender, EventArgs e)
    {
        Application.Restart();
        Environment.Exit(0);
    }

    private void OnProfilesChanged(object sender, FileSystemEventArgs e) => RepopulateOnUiThread();

    private void OnAudioDevicesChanged(IReadOnlyList<string> devices) => RepopulateOnUiThread();

    private void RepopulateOnUiThread()
    {
        _ = form.BeginInvoke((System.Windows.Forms.MethodInvoker)delegate
        {
            if (renderedSignature == MenuSignature(DisplayConfig.GetDisplayProfiles(), audioManager.ActiveDeviceNames))
            {
                return;
            }

            PopulateTrayMenu(trayMenu);
        });
    }

    // Styles a disabled, grey caption.
    private static T Header<T>(T item) where T : ToolStripItem
    {
        item.Font = MenuFontValue;
        item.ForeColor = Color.Gray;
        item.Enabled = false;
        return item;
    }

    private string HotkeyLabel(string action) =>
        hotkeyManager.hotkeyConfigs.TryGetValue(action, out HotkeyConfig? config)
            ? $"{action} ({hotkeyManager.GetHotkeyText(config)})"
            : action;

    private ToolStripMenuItem HotkeyItem(string action, Image icon, Action callback) =>
        new(HotkeyLabel(action), icon, (sender, e) =>
        {
            hotkeyManager.ShowHotkeyInput(action, callback);

            // Refresh to show the updated hotkey
            ((ToolStripMenuItem)sender!).Text = HotkeyLabel(action);
        });

    private void PopulateTrayMenu(ContextMenuStrip menu)
    {
        var profiles = DisplayConfig.GetDisplayProfiles();
        var deviceNames = audioManager.ActiveDeviceNames;
        var topLevel = new List<ToolStripItem>(profiles.Length + 13);

        // Create the save, delete, sethotkey submenus
        ToolStripMenuItem saveMenu = new("Save Profile", saveProfileIcon);
        ToolStripMenuItem deleteMenu = new("Delete Profile", deleteProfileIcon);
        ToolStripMenuItem hotkeyMenu = new("Set Hotkeys", setHotkeyIcon);

        _ = saveMenu.DropDownItems.Add(new ToolStripMenuItem("Add New Profile", addProfileIcon,
            (sender, e) => SaveNewProfile(DisplayConfig.GetDisplayProfilesDirectory())));
        _ = saveMenu.DropDownItems.Add(new ToolStripSeparator());
        _ = saveMenu.DropDownItems.Add(Header(new ToolStripMenuItem("Overwrite Profile")));
        _ = saveMenu.DropDownItems.Add(new ToolStripSeparator());

        _ = deleteMenu.DropDownItems.Add(Header(new ToolStripMenuItem("Select Profile to Delete")));
        _ = deleteMenu.DropDownItems.Add(new ToolStripSeparator());

        _ = hotkeyMenu.DropDownItems.Add(Header(new ToolStripMenuItem("Set Hotkeys")));
        _ = hotkeyMenu.DropDownItems.Add(new ToolStripSeparator());
        _ = hotkeyMenu.DropDownItems.Add(HotkeyItem("Audio Cycling", audioCyclingIcon, audioManager.CycleAudioDevice));
        foreach (string device in deviceNames)
        {
            _ = hotkeyMenu.DropDownItems.Add(HotkeyItem(device, audioIcon, () => audioManager.SetDefaultAudioDevice(device)));
        }
        // Separate audio hotkeys from display hotkeys
        _ = hotkeyMenu.DropDownItems.Add(new ToolStripSeparator());

        topLevel.Add(Header(new ToolStripLabel("Loaded Profiles")));
        topLevel.Add(new ToolStripSeparator());

        // Add each profile to the load, save, delete, and sethotkey menus
        foreach (string profile in profiles)
        {
            string name = Path.GetFileNameWithoutExtension(profile);
            topLevel.Add(new ToolStripMenuItem(name, monitorIcon, (sender, e) => DisplayConfig.SetDisplaySettings(profile)));
            _ = saveMenu.DropDownItems.Add(new ToolStripMenuItem(name, monitorIcon, (sender, e) => SaveProfile(profile)));
            _ = deleteMenu.DropDownItems.Add(new ToolStripMenuItem(name, monitorIcon, (sender, e) => DeleteProfile(profile)));
            _ = hotkeyMenu.DropDownItems.Add(HotkeyItem(name, monitorIcon, () => DisplayConfig.SetDisplaySettings(profile)));
        }

        topLevel.Add(new ToolStripSeparator());
        topLevel.Add(saveMenu);
        topLevel.Add(deleteMenu);
        topLevel.Add(hotkeyMenu);

        topLevel.Add(new ToolStripSeparator());
        // For devices added after application initialization
        topLevel.Add(new ToolStripMenuItem("Refresh Audio Devices", audioIcon, RefreshAudioDevices));
        topLevel.Add(new ToolStripSeparator());
        topLevel.Add(new ToolStripMenuItem("About", aboutIcon, OnAboutClick));
        topLevel.Add(new ToolStripMenuItem("Restart Application", restartIcon, RestartApplication));
        topLevel.Add(new ToolStripMenuItem("Exit", exitIcon, OnExit));

        menu.Items.Clear();
        menu.Items.AddRange(topLevel.ToArray());

        if (ReferenceEquals(menu, trayMenu))
        {
            renderedSignature = MenuSignature(profiles, deviceNames);
        }
    }

    // The menu is a pure function of profile names, device names and hotkey labels,
    // so a watcher event that changes none of them needs no rebuild.
    private string MenuSignature(string[] profiles, IReadOnlyList<string> deviceNames)
    {
        var signature = new StringBuilder();
        foreach (var profile in profiles)
        {
            signature.Append(profile).Append('\n');
        }
        signature.Append('\n');
        foreach (var device in deviceNames)
        {
            signature.Append(device).Append('\n');
        }
        signature.Append('\n');
        foreach (var (action, config) in hotkeyManager.hotkeyConfigs)
        {
            signature.Append(action).Append('=').Append(hotkeyManager.GetHotkeyText(config)).Append('\n');
        }
        return signature.ToString();
    }

    public void ShowInputDialog(
    string title,
    string promptText,
    string inputHint,
    Action<string> onOkAction)
    {
        using Form inputForm = new()
        {
            Width = 400,
            Height = 150,
            Text = title,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterScreen,
            MinimizeBox = false,
            MaximizeBox = false
        };

        Label promptLabel = new()
        {
            Left = 20,
            Top = 20,
            Text = promptText,
            AutoSize = true
        };

        TextBox inputBox = new()
        {
            Left = 20,
            Top = 50,
            Width = 350,
            PlaceholderText = inputHint
        };

        Button okButton = new()
        {
            Text = "OK",
            Left = 190,
            Width = 80,
            Top = 80,
            DialogResult = DialogResult.OK
        };
        okButton.Click += (sender, e) =>
        {
            string userInput = inputBox.Text;

            if (string.IsNullOrWhiteSpace(userInput))
            {
                MessageBox.Show("Input cannot be empty.");
                return;
            }

            onOkAction?.Invoke(userInput); // Execute the provided function
            inputForm.Close();
        };

        Button cancelButton = new()
        {
            Text = "Cancel",
            Left = 290,
            Width = 80,
            Top = 80,
            DialogResult = DialogResult.Cancel
        };
        cancelButton.Click += (sender, e) => inputForm.Close();

        inputForm.Controls.Add(promptLabel);
        inputForm.Controls.Add(inputBox);
        inputForm.Controls.Add(okButton);
        inputForm.Controls.Add(cancelButton);

        inputForm.AcceptButton = okButton;
        inputForm.CancelButton = cancelButton;

        _ = inputForm.ShowDialog();
    }

    public void SaveNewProfile(string profilesFolderPath)
    {
        ShowInputDialog(
            "Save New Profile",
            "Please enter the profile name:",
            "New profile name here",
            userInput => DisplayConfig.SaveDisplaySettings(Path.Combine(profilesFolderPath, $"{userInput}.json")));
    }

    private void SaveProfile(string profilePath)
    {
        _ = DisplayConfig.SaveDisplaySettings(profilePath);
    }

    private void DeleteProfile(string profilePath)
    {
        _ = DisplayConfig.DeleteDisplaySettings(profilePath);
    }

    private void RefreshAudioDevices(object? sender, EventArgs e)
    {
        audioManager.RefreshAudioDeviceSubscriptions();
    }

    private void OnAboutClick(object? sender, EventArgs e)
    {
        string aboutMessage =
                      "DAIRemote is a versatile display, audio, and input remote for Windows desktops. It allows users to:\n\n" +
                      "• Save and load display profiles\n" +
                      "• Cycle through audio playback devices\n" +
                      "• Use an Android phone as a keyboard and mouse input\n\n" +
                      "All of these features can be controlled remotely, providing convenience from wherever you're sitting.";

        _ = MessageBox.Show(aboutMessage, "About DAIRemote", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    public void HideIcon()
    {
        trayIcon.Visible = false;
    }

    public void ShowIcon()
    {
        trayIcon.Visible = true;
    }

    public void OnShow(object sender, EventArgs e)
    {
        ShowForm();
    }

    private void ShowForm()
    {
        if (minimized)
        {
            ShowWindow();
        }
        else
        {
            minimized = true;
            form.ShowInTaskbar = false;
            form.Hide();
        }
    }

    public void ShowWindow()
    {
        minimized = false;
        form.ShowInTaskbar = true;
        form.Show();
        form.WindowState = FormWindowState.Normal;
        form.Activate();
    }

    private void OnExit(object sender, EventArgs e)
    {
        HideIcon();
        GetHotkeyManager().Dispose();
        Application.Exit();
    }

    private void OnNotificationRequested(object sender, NotificationEventArgs e)
    {
        SendNotification(trayIcon, e.NotificationText);
    }

    public void SendNotification(NotifyIcon trayIcon, string notificationText)
    {
        trayIcon.BalloonTipTitle = "DAIRemote";
        trayIcon.BalloonTipText = notificationText;
        trayIcon.BalloonTipIcon = ToolTipIcon.Error;
        trayIcon.ShowBalloonTip(3000);
    }
}