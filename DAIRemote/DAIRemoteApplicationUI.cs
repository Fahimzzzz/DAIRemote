using DisplayProfileManager;
using Microsoft.Win32;
using System.Text.Json;
using System.Text.Json.Nodes;
using UDPServerManagerForm;

namespace DAIRemote;

public partial class DAIRemoteApplicationUI : Form
{
    private const string StartupKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string AppName = "DAIRemote";

    private static readonly Font TileFont = new(FontFamily.GenericSansSerif, 10, FontStyle.Bold);
    private static readonly Image TileBackgroundImage = Properties.Resources.Monitor;

    private string renderedProfileSignature = string.Empty;
    private int rebuildQueued = 0;

    private readonly SystemTray trayIconManager;
    private Form profileDialog;
    private Form audioDialog;
    private ListBox profileListBox;
    private ListBox audioListBox;
    private AudioManager.AudioDeviceManager audioManager;
    public static event EventHandler<NotificationEventArgs> NotificationRequested;

    public static void RequestNotification(string notificationText)
    {
        NotificationRequested?.Invoke(null, new NotificationEventArgs(notificationText));
    }

    public DAIRemoteApplicationUI()
    {
        UDPServerHost udpServer = new();
        Thread udpThread = new(() => udpServer.HostUDPServer())
        {
            IsBackground = true
        };
        udpThread.Start();

        InitializeComponent();

        this.Icon = Properties.Resources.DAIRemoteLogoIcon;
        trayIconManager = new SystemTray(this);

        this.FormClosing += DAIRemoteApplicationUI_FormClosing;
        this.StartPosition = FormStartPosition.CenterScreen;

        SetStartupStatus();   // Checks onStartup default value to set
        InitializeDisplayProfilesLayouts(); // Initialize load and delete display profile flow layouts
        (profileDialog, profileListBox) = CreateListDialog("Display Profiles", "Select Profile", "Please select a profile.");
        (audioDialog, audioListBox) = CreateListDialog("Audio Devices", "Select Device", "Please select a new default audio device.");

        // Listen for display profile changes
        DisplayProfileWatcher.Initialize(DisplayConfig.GetDisplayProfilesDirectory());
        DisplayProfileWatcher.ProfileChanged += OnProfilesChanged;
    }

    private bool startHidden = true;

    // Start in the tray without ever showing a minimized window.
    protected override void SetVisibleCore(bool value)
    {
        if (startHidden)
        {
            startHidden = false;
            if (!IsHandleCreated) CreateHandle();
            value = false;
        }
        base.SetVisibleCore(value);
    }

    // Runs when the window is first shown. Displays may have changed since startup.
    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        CenterToScreen();
    }

    public void ShowFromTray() => trayIconManager.ShowWindow();

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);

        _ = BeginInvoke((MethodInvoker)InitializeAudioDropDown);
    }

    private void OnProfilesChanged(object sender, FileSystemEventArgs e)
    {
        if (Interlocked.Exchange(ref rebuildQueued, 1) == 0)
        {
            _ = this.BeginInvoke((MethodInvoker)RefreshProfileTiles);
        }
    }

    private void RefreshProfileTiles()
    {
        Interlocked.Exchange(ref rebuildQueued, 0);

        string[] profiles = DisplayConfig.GetDisplayProfiles();
        string signature = string.Join("\n", profiles);

        if (signature != renderedProfileSignature)
        {
            RenderProfileTiles(profiles, signature);
        }
    }

    private void InitializeDisplayProfilesLayouts()
    {
        string[] profiles = DisplayConfig.GetDisplayProfiles();
        RenderProfileTiles(profiles, string.Join("\n", profiles));
    }

    private void RenderProfileTiles(string[] profiles, string signature)
    {
        Panel[] profileTiles = new Panel[profiles.Length];
        for (int index = 0; index < profiles.Length; index++)
        {
            profileTiles[index] = CreateProfileTile(profiles[index]);
        }

        DisplayLoadProfilesLayout.Controls.Clear();
        DisplayLoadProfilesLayout.Controls.AddRange(profileTiles);

        renderedProfileSignature = signature;
    }

    // Panel to represent a profile tile
    private Panel CreateProfileTile(string profile)
    {
        Panel profileTile = new()
        {
            Width = 100,
            Height = 100,
            BackgroundImage = TileBackgroundImage,
            BackgroundImageLayout = ImageLayout.Center
        };

        // Setting default click action for the panel (Load Profile)
        profileTile.Click += (s, e) => LoadProfile_Click(profile);

        // Border color using a Paint event
        profileTile.Paint += (s, e) => ControlPaint.DrawBorder(
                e.Graphics,
                profileTile.ClientRectangle,
                Color.LightSlateGray,  // Border color
                ButtonBorderStyle.Solid);

        // Label for the profile name
        Label profileNameLabel = new()
        {
            Text = Path.GetFileNameWithoutExtension(profile),
            AutoSize = false,
            TextAlign = ContentAlignment.TopCenter,
            BackColor = Color.Transparent,
            Font = TileFont,
            Width = 90,
            Height = 85,
            Top = 15,
            Left = (100 - 90) / 2 // Center horizontally within the panel
        };
        profileNameLabel.Click += (s, e) => LoadProfile_Click(profile);

        // Create a button for additional options
        Button optionsButton = new()
        {
            Text = "⋮",
            Width = 22,
            Height = 22,
            BackColor = Color.DarkGray,
            ForeColor = Color.White,
            Top = 78,
            Left = 78
        };
        optionsButton.Click += (s, e) => ShowProfileOptionsMenu(optionsButton, profile);

        profileTile.Controls.Add(optionsButton);
        profileTile.Controls.Add(profileNameLabel);
        return profileTile;
    }

    private void ShowProfileOptionsMenu(Control anchor, string profile)
    {
        ContextMenuStrip optionsMenu = new();

        _ = optionsMenu.Items.Add("Rename", null, (s, e) => RenameProfile(profile));
        _ = optionsMenu.Items.Add("Set Hotkey", null, (s, e) => SetProfileHotkey(Path.GetFileNameWithoutExtension(profile), profile));
        _ = optionsMenu.Items.Add("Set Audio", null, (s, e) => ShowAudioDevicesList(profile));
        _ = optionsMenu.Items.Add("Overwrite", null, (s, e) => DisplayConfig.SaveDisplaySettings(profile));
        _ = optionsMenu.Items.Add("Delete", null, (s, e) => DisplayConfig.DeleteDisplaySettings(profile));

        // Show the menu at the button's location
        optionsMenu.Show(anchor, new Point(0, anchor.Height));
    }

    // Named to avoid a clash with the LoadProfile text box in the designer file.
    private static void LoadProfile_Click(string profilePath)
    {
        _ = DisplayConfig.SetDisplaySettings(profilePath);
    }

    private void RenameProfile(string profilePath)
    {
        trayIconManager.ShowInputDialog(
            "Rename Profile",
            "Please enter the new profile name:",
            "New name for profile here",
            userInput => _ = DisplayConfig.RenameDisplayProfile(profilePath, userInput));
    }

    private void SetProfileHotkey(string name, string profilePath)
    {
        trayIconManager.GetHotkeyManager().ShowHotkeyInput(name, () => DisplayConfig.SetDisplaySettings(profilePath));
        trayIconManager.RefreshSystemTray();
    }

    // Set hotkey main application pop up function to allow choosing a profile from a list and setting the hotkey.
    private void BtnSetDisplayProfileHotkey_click(object sender, EventArgs e)
    {
        string fileName = ShowDisplayProfilesList(DisplayConfig.GetDisplayProfilesDirectory());
        if (!string.IsNullOrEmpty(fileName))
        {
            SetProfileHotkey(fileName, DisplayConfig.GetFullDisplayProfilePath(fileName));
        }
    }

    private void DAIRemoteApplicationUI_FormClosing(object sender, FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            HideToTray();
            e.Cancel = true;
        }
    }

    private void HideToTray()
    {
        this.Hide();
        this.ShowInTaskbar = false;
        trayIconManager.minimized = true;
    }

    private void InitializeAudioDropDown()
    {
        this.audioManager = AudioManager.AudioDeviceManager.GetInstance();

        // SelectedIndexChanged is already wired in the designer file.
        audioManager.AudioDevicesUpdated += OnAudioDevicesUpdated;
        PopulateAudioComboBox(audioManager.ActiveDeviceNames);
    }

    private void OnAudioDevicesUpdated(IReadOnlyList<string> devices)
    {
        Invoke(new Action(() => PopulateAudioComboBox(audioManager.ActiveDeviceNames)));
    }

    private void PopulateAudioComboBox(IReadOnlyList<string> audioDevices)
    {
        AudioComboBox.Items.Clear();
        AudioComboBox.Items.AddRange(audioDevices.Cast<object>().ToArray());

        string? defaultDevice = audioManager.DefaultDeviceName;
        if (defaultDevice != null)
        {
            // -1 leaves the selection empty, as after Clear().
            AudioComboBox.SelectedIndex = AudioComboBox.Items.IndexOf(defaultDevice);
        }
    }

    private void AudioComboBox_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (AudioComboBox.SelectedItem is string selectedDevice && selectedDevice != audioManager.DefaultDeviceName)
        {
            audioManager.SetDefaultAudioDevice(selectedDevice);
        }
    }

    private void BtnAddDisplayConfig_Click(object sender, EventArgs e)
    {
        trayIconManager.SaveNewProfile(DisplayConfig.GetDisplayProfilesDirectory());
        InitializeDisplayProfilesLayouts();
    }

    private void CheckBoxStartup_CheckedChanged(object sender, EventArgs e)
    {
        if (checkBoxStartup.Checked)
        {
            AddToStartup();
        }
        else
        {
            RemoveFromStartup();
        }
    }

    private static void AddToStartup()
    {
        try
        {
            using RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupKey, true);
            key.SetValue(AppName, $"\"{Application.ExecutablePath}\"");
        }
        catch (Exception)
        {
            RequestNotification("Error adding to startup");
        }
    }

    private static void RemoveFromStartup()
    {
        try
        {
            using RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupKey, true);
            key.DeleteValue(AppName, throwOnMissingValue: false);
        }
        catch (Exception)
        {
            RequestNotification("Error removing from startup");
        }
    }

    private void SetStartupStatus()
    {
        using RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupKey, false);
        checkBoxStartup.Checked = key.GetValue(AppName) != null;
    }

    private void BtnCycleAudioOutputs_Click(object sender, EventArgs e)
    {
        audioManager.CycleAudioDevice();
    }

    private void BtnSetAudioHotkey_Click(object sender, EventArgs e)
    {
        trayIconManager.GetHotkeyManager().ShowHotkeyInput("Audio Cycling", audioManager.CycleAudioDevice);
        trayIconManager.RefreshSystemTray();
    }

    // A reusable list picker. The button closes it with DialogResult.OK.
    private static (Form Dialog, ListBox List) CreateListDialog(string title, string buttonText, string emptyMessage)
    {
        Form dialog = new()
        {
            Text = title,
            Size = new Size(400, 300),
            StartPosition = FormStartPosition.CenterScreen
        };

        ListBox listBox = new()
        {
            Dock = DockStyle.Fill
        };
        dialog.Controls.Add(listBox);

        Button actionButton = new()
        {
            Text = buttonText,
            Dock = DockStyle.Bottom,
            Height = 50,
            FlatStyle = FlatStyle.Flat,
        };

        actionButton.Click += (s, e) =>
        {
            if (listBox.SelectedItem == null)
            {
                _ = MessageBox.Show(emptyMessage);
                return;
            }
            dialog.DialogResult = DialogResult.OK;
            dialog.Close();
        };
        dialog.Controls.Add(actionButton);

        return (dialog, listBox);
    }

    private string ShowDisplayProfilesList(string folderPath)
    {
        if (!Directory.Exists(folderPath))
        {
            _ = Directory.CreateDirectory(folderPath);
        }

        profileListBox.Items.Clear();
        profileListBox.Items.AddRange(DisplayConfig.GetDisplayProfiles().Select(profile => Path.GetFileNameWithoutExtension(profile)).ToArray());

        _ = profileDialog.ShowDialog();
        return profileListBox.SelectedItem?.ToString();
    }

    private void ShowAudioDevicesList(string profilePath)
    {
        // Read current settings first
        JsonNode displaySettings;
        using (FileStream fs = File.OpenRead(profilePath))
        {
            displaySettings = JsonNode.Parse(fs) ?? new JsonObject();
        }

        string? currentDefaultDevice = displaySettings["defaultAudioDevice"]?.GetValue<string>();

        // Populate the list
        audioListBox.Items.Clear();
        audioListBox.Items.AddRange(audioManager.ActiveDeviceNames.Cast<object>().ToArray());

        // Set the current default device as selected if it exists in the list
        if (!string.IsNullOrEmpty(currentDefaultDevice))
        {
            audioListBox.SelectedIndex = audioListBox.Items.IndexOf(currentDefaultDevice);
        }

        // Show dialog and check result
        if (audioDialog.ShowDialog() == DialogResult.OK && audioListBox.SelectedItem != null)
        {
            displaySettings["defaultAudioDevice"] = audioListBox.SelectedItem.ToString();

            using FileStream writeStream = File.Create(profilePath);
            using Utf8JsonWriter writer = new(writeStream, new JsonWriterOptions { Indented = true });
            displaySettings.WriteTo(writer);
        }
    }

    private void DAIRemoteApplicationUI_Resize(object sender, EventArgs e)
    {
        if (FormWindowState.Minimized == this.WindowState)
        {
            HideToTray();
        }
    }
}