using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using RDR2Coop.Net;

static class Program
{
    [STAThread]
    static void Main()
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
        {
            var owner = Form.ActiveForm;
            if (owner == null) MessageBox.Show("Unexpected launcher error. " + e.Exception.Message);
            else ActionError.Show(owner, "Launcher", "Unexpected error during a launcher action.", e.Exception);
        };
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (var icon = new Icon(typeof(Program), "Launcher.ico"))
        using (var picker = new CharacterPicker() { Icon = icon })
            Application.Run(picker);
    }
}

sealed partial class CharacterPicker : Form
{
    const string IniName = "RDR2Coop.ini";
    readonly FrontierPages _tabs = new FrontierPages { Dock = DockStyle.Fill };
    readonly ConnectionPage _connection = new ConnectionPage();
    readonly RoomRegistriesPage _registries = new RoomRegistriesPage();
    readonly DiagnosticsPage _diagnostics;
    readonly SettingsPage[] _settings;
    readonly Label _status = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    readonly Button _save = new FrontierButton { Text = "&Save settings", Accent = true, Size = new Size(166, 42), Enabled = false, Anchor = AnchorStyles.Right };
    string _iniPath;

    public CharacterPicker()
    {
        using (var version = new StreamReader(typeof(CharacterPicker).Assembly.GetManifestResourceStream("CoopVersion")))
            Text = "RDR2 Co-op Settings v" + version.ReadToEnd().Trim();
        StartPosition = FormStartPosition.CenterScreen;
        // A system UI font keeps labels readable at Windows desktop DPI.
        // The game still uses its own native fonts independently.
        Font = new Font("Segoe UI", 12f, FontStyle.Regular, GraphicsUnit.Point);
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(1420, 870);
        MinimumSize = SizeFromClientSize(new Size(960 + FrontierPhoto.MinimumPanelWidth, 680));

        var grid = new TableLayoutPanel { Padding = new Padding(16, 12, 16, 12), ColumnCount = 2, RowCount = 2 };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _connection.SaveForServer = SaveAndReadSettings;
        _connection.SettingsPath = () => _iniPath;
        _connection.OnlineChanged += (_, __) => _save.Enabled = _iniPath != null && !_connection.Online.Running;
        FormClosing += (_, e) =>
        {
            if ((_connection.LocalRunning || _connection.Online.Running) && e.CloseReason == CloseReason.UserClosing &&
                MessageBox.Show(this, "Closing ends your active connection or local server. Continue?",
                    "Local server", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                e.Cancel = true;
        };
        _save.Click += (_, __) => SaveSettings();

        grid.Controls.Add(_tabs, 0, 0);
        grid.SetColumnSpan(_tabs, 2);
        _status.AutoEllipsis = true;
        grid.Controls.Add(_status, 0, 1);
        grid.Controls.Add(_save, 1, 1);
        var maintenance = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, WrapContents = true };
        AddUpdates(maintenance);
        var uninstall = new FrontierButton { Text = "Uninstall co-op…", AutoSize = true, Height = 42 };
        uninstall.Click += (_, __) =>
        {
            string target = ChooseGameDirectory(_diagnostics.GameDirectory, "Uninstall co-op");
            if (target != null && UninstallDialog.ConfirmAndStart(this, target)) Close();
        };
        maintenance.Controls.Add(uninstall);
        var photo = new FrontierPhoto();
        grid.Dock = DockStyle.None;
        // Windows may constrain the form to a smaller desktop than MinimumSize.
        // Scroll settings independently so the fixed photo never covers a control.
        var viewport = new Panel { AutoScroll = true };
        viewport.Controls.Add(grid);
        Controls.Add(viewport);
        Controls.Add(photo);
        void SizePhoto()
        {
            // Reserve the launcher's original minimum usable width for settings.
            int available = ClientSize.Width - 960;
            int width = Math.Min(available, Math.Min(ClientSize.Width / 4, ClientSize.Height / 3));
            width = Math.Max(FrontierPhoto.MinimumPanelWidth, width);
            int split = ClientSize.Width - width;
            viewport.SetBounds(0, 0, split, ClientSize.Height);
            int scrollBar = split < 960 ? SystemInformation.HorizontalScrollBarHeight : 0;
            grid.Size = new Size(Math.Max(960, split), Math.Max(0, ClientSize.Height - scrollBar));
            photo.SetBounds(split, 0, width, ClientSize.Height);
        }
        ClientSizeChanged += (_, __) => SizePhoto();
        Shown += (_, __) => SizePhoto();
        SizePhoto();

        var supported = Setting.FromTemplate(DefaultSettings.ReadTemplate())
            .Concat(Setting.Additional()).Where(s => s.Section != "Voice");
        _settings = supported.GroupBy(setting => setting.Section).Select(group =>
            new SettingsPage(TabTitle(group.Key), group)).ToArray();

        _diagnostics = new DiagnosticsPage(SelectGameFolder);
        _diagnostics.Controls.Add(maintenance);
        maintenance.SendToBack();
        foreach (var page in new FrontierPage[] { _connection, _registries, _connection.RemotePage, _diagnostics })
            page.HelpText = TabHelp(page.Text);
        foreach (var page in _settings) page.HelpText = TabHelp(page.Text);
        _tabs.AddPage(_connection);
        _tabs.AddPage(_connection.RemotePage);
        _tabs.AddPage(_registries);
        // Connection and diagnostics stay in the launcher; character selection is in-game.
        foreach (var page in _settings.Where(s => s.Text == "Visuals")) _tabs.AddPage(page);
        foreach (var page in _settings.Where(s => s.Text == "Network")) _tabs.AddPage(page);
        foreach (var page in _settings.Where(s => s.Text != "Visuals" && s.Text != "Network")) _tabs.AddPage(page);
        _tabs.AddPage(_diagnostics);
        _tabs.SelectedIndexChanged += async (_, __) =>
        {
            if (_tabs.SelectedTab == _diagnostics) await _diagnostics.RefreshReport();
        };
        FrontierTheme.Apply(this);
        Words.Install(this, _tabs.LanguageSlot, _connection.RefreshStatus);
        ActiveControl = null;
        SetEditingEnabled(false);

        string folder = AppDomain.CurrentDomain.BaseDirectory;
        if (File.Exists(Path.Combine(folder, "RDR2.exe")))
        {
            SetGameFolder(folder);
            if (_iniPath == null) _tabs.SelectedTab = _diagnostics;
        }
        else
        {
            _tabs.SelectedTab = _diagnostics;
            _status.Text = "Choose the game folder in Diagnostics.";
        }
    }

    static string TabTitle(string section)
    {
        switch (section)
        {
            case "Keys": return "Key bindings";
            case "Net": return "Network";
            default: return section;
        }
    }

    // A short "what this tab does" line shown at the top of every tab page.
    static string TabHelp(string title)
    {
        switch (title)
        {
            case "Connection": return "Use Direct IP for servers or Online Co-op for public rooms and private invites.";
            case "Room registries": return "Add or remove registry URLs and pick the primary one. The Games browser searches every registry plus LAN. Remove all URLs for LAN-only play.";
            case "Visuals": return "What you see of your partners: aim, horses, stance, carrying, name tags, wear, emotes and mission objectives.";
            case "VPS server": return "Check the remote game relay and Mumble over SSH. Test connection and Test voice use the address in Connection.";
            case "Diagnostics": return "Check voice files, ports and installed components. Open the game folder, read recent logs or save a report.";
            case "Network": return "Configure network logging, update rates, smoothing and vehicle following. Lower the rates if CPU or network load is high.";
            case "Gameplay": return "Share the world with your partners: mission markers and steps, cutscenes, host story, world physics, explosions and mini-games.";
            case "Convenience": return "In-game conveniences: chat, waypoints, the party list, riding double, money gifts, scoreboard, spectate and the emote menu.";
            case "Key bindings": return "Assign keyboard shortcuts to co-op actions. Use None to disable a shortcut.";
            case "Games": return "Enable or disable the co-op table games and contests: poker, blackjack, dominoes, dice and races.";
            default: return "";
        }
    }

    bool RequireStoppedServer()
    {
        if (!_connection.LocalRunning && !_connection.Online.Running) return false;
        MessageBox.Show(this, "Disconnect or stop the local server in Connection first.");
        return true;
    }

    async void SelectGameFolder(string folder)
    {
        if (RequireStoppedServer()) return;
        SetGameFolder(folder);
        if (_iniPath == null) ActionError.Show(this, "Game folder", _status.Text, settingsError);
        if (_tabs.SelectedTab == _diagnostics) await _diagnostics.RefreshReport();
        else _tabs.SelectedTab = _diagnostics;
    }

    Exception settingsError;
    void SetGameFolder(string folder)
    {
        settingsError = null;
        try
        {
            string path = InstallationDiagnostics.EnsureActiveIni(folder);
            if (OpenSettings(path)) return;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
        {
            settingsError = ex;
            _status.Text = "Could not prepare settings. " + ex.Message;
        }
        _iniPath = null;
        SetEditingEnabled(false);
        _diagnostics.SetTarget(folder);
    }

    void SetEditingEnabled(bool enabled)
    {
        _connection.Enabled = _registries.Enabled = _save.Enabled = enabled;
        foreach (var page in _settings) page.Enabled = enabled;
    }

    bool OpenSettings(string path)
    {
        if (!string.Equals(Path.GetFileName(path), IniName, StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
        {
            _status.Text = "Choose an existing RDR2Coop.ini file.";
            return false;
        }

        try
        {
            string folder = InstallationDiagnostics.GameDirectoryForIni(path);
            if (folder == null || !File.Exists(Path.Combine(folder, "RDR2.exe")))
            {
                _status.Text = "That INI is outside the installed game folder. Choose the folder containing RDR2.exe.";
                return false;
            }
            string active = InstallationDiagnostics.FindActiveIni(folder);
            if (active == null)
            {
                _status.Text = "The loader cannot find this INI. Check the game folder in Diagnostics.";
                return false;
            }
            bool redirected = !string.Equals(Path.GetFullPath(path), active, StringComparison.OrdinalIgnoreCase);
            path = active;
            var ini = Ini.Load(path);
            _connection.LoadSettings(ini);
            _registries.LoadSettings(ini);
            foreach (var settings in _settings) settings.LoadSettings(ini);
            _iniPath = path;
            SetEditingEnabled(true);
            _diagnostics.SetTarget(folder);
            _status.Text = redirected ? "Opened the INI used by the active loader." : "Settings loaded.";
            return true;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            settingsError = ex;
            _status.Text = "Could not load settings. " + ex.Message;
            return false;
        }
    }

    string ChooseGameDirectory(string game, string title)
    {
        if (RequireStoppedServer()) return null;
        if (game == null || !File.Exists(Path.Combine(game, "RDR2.exe")))
        {
            using (var folder = new FolderBrowserDialog { Description = "Choose the folder containing RDR2.exe.", ShowNewFolderButton = false })
            {
                if (folder.ShowDialog(this) != DialogResult.OK) return null;
                game = folder.SelectedPath;
            }
        }
        if (!File.Exists(Path.Combine(game, "RDR2.exe")))
        {
            MessageBox.Show(this, "Choose the folder containing RDR2.exe.", title);
            return null;
        }
        return Path.GetDirectoryName(Path.GetFullPath(Path.Combine(game, "RDR2.exe")));
    }

    void SaveSettings()
    {
        SaveAndReadSettings();
    }

    Ini SaveAndReadSettings()
    {
        if (_iniPath == null) { ActionError.Show(this, "Save settings", "Choose your game folder first."); return null; }
        try
        {
            var profile = _connection.Read();
            var sections = profile.ToSections();
            _connection.ExportVoice(sections);
            _registries.ExportChanges(sections);
            foreach (var settings in _settings) settings.ExportChanges(sections);
            Ini.SetSections(_iniPath, sections);
            var updated = Ini.Load(_iniPath);
            _registries.LoadSettings(updated);
            foreach (var settings in _settings) settings.LoadSettings(updated);
            _status.Text = (profile.Hosting ? "Host" : "Guest") + " settings saved. Restart RDR2 to apply.";
            return updated;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
        {
            _status.Text = "Could not save settings. " + ex.Message;
            ActionError.Show(this, "Save settings", "Could not save settings.", ex);
            return null;
        }
    }

}
