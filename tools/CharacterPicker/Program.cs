using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using RDR2Coop.Net;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string game = args.Length == 2 && args[0] == "--install-character-mods" ? args[1] : null;
        using (var icon = new Icon(typeof(Program), "Launcher.ico"))
        using (var picker = new CharacterPicker(game) { Icon = icon })
            Application.Run(picker);
    }
}

sealed partial class CharacterPicker : Form
{
    const string IniName = "RDR2Coop.ini";
    readonly TextBox _location = new TextBox { ReadOnly = true, Dock = DockStyle.Fill, AccessibleName = "Settings file" };
    readonly FrontierPages _tabs = new FrontierPages { Dock = DockStyle.Fill };
    readonly ConnectionPage _connection = new ConnectionPage();
    readonly RoomRegistriesPage _registries = new RoomRegistriesPage();
    readonly DiagnosticsPage _diagnostics;
    readonly DebugPage _debugPage = new DebugPage();
    readonly SettingsPage[] _settings;
    readonly Label _status = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    readonly Button _save = new FrontierButton { Text = "&Save settings", Accent = true, Size = new Size(166, 42), Enabled = false, Anchor = AnchorStyles.Right };
    string _iniPath;

    public CharacterPicker(string installModsIn)
    {
        using (var version = new StreamReader(typeof(CharacterPicker).Assembly.GetManifestResourceStream("CoopVersion")))
            Text = "RDR2 Co-op Settings v" + version.ReadToEnd().Trim();
        StartPosition = FormStartPosition.CenterScreen;
        // A system UI font keeps labels readable at Windows desktop DPI.
        // The game still uses its own native fonts independently.
        Font = new Font("Segoe UI", 12f, FontStyle.Regular, GraphicsUnit.Point);
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(1200, 820);
        MinimumSize = SizeFromClientSize(new Size(960, 680));

        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18, 16, 18, 12), ColumnCount = 2, RowCount = 5 };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        grid.RowStyles.Insert(0, new RowStyle(SizeType.Absolute, 112));
        var banner = new FrontierBanner(Text);
        grid.Controls.Add(banner, 0, 0);
        grid.SetColumnSpan(banner, 2);

        var browse = new FrontierButton { Text = "&Browse…", Size = new Size(122, 38), Anchor = AnchorStyles.Right };
        browse.Click += (_, __) => Browse();
        _connection.SaveForServer = SaveAndReadSettings;
        FormClosing += (_, e) =>
        {
            if (_connection.LocalRunning && e.CloseReason == CloseReason.UserClosing &&
                MessageBox.Show(this, "Closing stops the local server and disconnects all players. Continue?",
                    "Local server", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                e.Cancel = true;
        };
        _save.Click += (_, __) => SaveSettings();

        var header = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        header.Controls.Add(new Label { Text = "Co-op settings file", AutoSize = true, Margin = new Padding(3, 10, 20, 3) });
        AddUpdates(header);
        grid.Controls.Add(header, 0, 1);
        grid.SetColumnSpan(header, 2);
        grid.Controls.Add(_location, 0, 2);
        grid.Controls.Add(browse, 1, 2);
        grid.Controls.Add(_tabs, 0, 3);
        grid.SetColumnSpan(_tabs, 2);
        grid.Controls.Add(_status, 0, 4);
        var install = new FrontierButton { Text = "Install co-op…", AutoSize = true, Height = 42 };
        install.Click += (_, __) => InstallCoop();
        var installMods = new FrontierButton { Text = "Install character mods…", AutoSize = true, Height = 42 };
        installMods.Click += (_, __) => InstallCharacterMods(null);
        var uninstall = new FrontierButton { Text = "Uninstall co-op…", AutoSize = true, Height = 42 };
        uninstall.Click += (_, __) =>
        {
            string target = ChooseGameDirectory(_diagnostics.GameDirectory, "Uninstall co-op");
            if (target != null && UninstallDialog.ConfirmAndStart(this, target)) Close();
        };
        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right };
        actions.Controls.AddRange(new Control[] { install, uninstall, installMods, _save });
        grid.Controls.Add(actions, 1, 4);
        Controls.Add(grid);

        var supported = Setting.FromTemplate(DefaultSettings.ReadTemplate())
            .Concat(Setting.Additional()).Where(s => s.Section != "Voice");
        _settings = supported.GroupBy(setting => setting.Section).Select(group =>
            new SettingsPage(TabTitle(group.Key), group)).ToArray();

        _diagnostics = new DiagnosticsPage(SelectGameFolder);
        foreach (var page in new FrontierPage[] { _connection, _registries, _debugPage, _diagnostics })
            page.HelpText = TabHelp(page.Text);
        foreach (var page in _settings) page.HelpText = TabHelp(page.Text);
        _tabs.AddPage(_connection);
        _tabs.AddPage(_registries);
        // Connection and diagnostics stay in the launcher; character selection is in-game.
        foreach (var page in _settings.Where(s => s.Text == "Visuals")) _tabs.AddPage(page);
        _tabs.AddPage(_debugPage, "God Mode / Debug");
        _tabs.AddPage(_diagnostics);
        foreach (var page in _settings.Where(s => s.Text == "Network")) _tabs.AddPage(page);
        foreach (var page in _settings.Where(s => s.Text != "Visuals" && s.Text != "Network")) _tabs.AddPage(page);
        _tabs.SelectedIndexChanged += async (_, __) =>
        {
            if (_tabs.SelectedTab == _diagnostics) await _diagnostics.RefreshReport();
        };
        FrontierTheme.Apply(this);
        ActiveControl = null;
        SetEditingEnabled(false);

        string folder = AppDomain.CurrentDomain.BaseDirectory;
        if (installModsIn != null)
            Shown += (_, __) => InstallCharacterMods(installModsIn);
        else if (File.Exists(Path.Combine(folder, "RDR2.exe")))
        {
            string path = InstallationDiagnostics.FindActiveIni(folder);
            if (path != null) OpenSettings(path);
            else SelectGameFolder(folder);
        }
        else
        {
            _tabs.SelectedTab = _diagnostics;
            _status.Text = "Choose the game folder or browse to its installed RDR2Coop.ini.";
        }
    }

    static string TabTitle(string section)
    {
        switch (section)
        {
            case "Coop": return "General";
            case "Keys": return "Key bindings";
            case "Net": return "Network";
            case "Testing": return "Advanced";
            default: return section;
        }
    }

    // A short "what this tab does" line shown at the top of every tab page.
    static string TabHelp(string title)
    {
        switch (title)
        {
            case "Connection": return "Choose Host or Guest, then set your player name, room name, port and password. Test a UDP connection here; save settings and restart RDR2 to apply.";
            case "Room registries": return "Add or remove registry URLs and pick the primary one. The Games browser searches every registry plus LAN. Remove all URLs for LAN-only play.";
            case "Visuals": return "What you see of your partners: aim, horses, stance, carrying, name tags, wear, emotes and mission objectives.";
            case "God Mode / Debug": return "Save a network log or test god mode and healing. The gameplay tools require a local relay with no remote players.";
            case "Diagnostics": return "Check the installed files, read recent local logs and copy network reports for the selected game folder.";
            case "Network": return "Configure network logging, update rates, smoothing and vehicle following. Lower the rates if CPU or network load is high.";
            case "General": return "Check for updates and configure reload recovery for guest characters.";
            case "Gameplay": return "Share the world with your partners: mission markers and steps, cutscenes, host story, world physics, explosions and mini-games.";
            case "Convenience": return "In-game conveniences: chat, waypoints, the party list, riding double, money gifts, scoreboard, spectate and the emote menu.";
            case "Key bindings": return "Assign keyboard shortcuts to co-op actions. Use None to disable a shortcut.";
            case "Advanced": return "Testing and developer options: logging, recordings, travel and other experimental shortcuts.";
            case "Games": return "Enable or disable the co-op table games and contests: poker, blackjack, dominoes, dice and races.";
            default: return "";
        }
    }

    bool RequireStoppedServer()
    {
        if (!_connection.LocalRunning) return false;
        MessageBox.Show(this, "Stop the local server in Connection first.");
        return true;
    }

    async void Browse()
    {
        if (RequireStoppedServer()) return;
        using (var dialog = new OpenFileDialog { FileName = IniName, Filter = "RDR2 Co-op settings|RDR2Coop.ini", CheckFileExists = true })
        {
            if (_iniPath != null) dialog.InitialDirectory = Path.GetDirectoryName(_iniPath);
            if (dialog.ShowDialog(this) == DialogResult.OK && OpenSettings(dialog.FileName) && _tabs.SelectedTab == _diagnostics)
                await _diagnostics.RefreshReport();
        }
    }

    async void SelectGameFolder(string folder)
    {
        if (RequireStoppedServer()) return;
        SetGameFolder(folder);
        if (_tabs.SelectedTab == _diagnostics) await _diagnostics.RefreshReport();
        else _tabs.SelectedTab = _diagnostics;
    }

    void SetGameFolder(string folder)
    {
        string path = File.Exists(Path.Combine(folder, "RDR2.exe")) ? InstallationDiagnostics.FindActiveIni(folder) : null;
        if (path == null || !OpenSettings(path))
        {
            _iniPath = null;
            _location.Clear();
            SetEditingEnabled(false);
            _diagnostics.SetTarget(folder);
            if (path == null) _status.Text = "Choose an installed RDR2Coop.ini to edit settings or review the file checks.";
        }
    }

    void SetEditingEnabled(bool enabled)
    {
        _connection.Enabled = _registries.Enabled = _debugPage.Enabled = _save.Enabled = enabled;
        if (!enabled) _debugPage.SetTarget(null);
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
            _location.Text = path;
            SetEditingEnabled(true);
            _diagnostics.SetTarget(folder);
            _debugPage.SetTarget(path);
            _status.Text = redirected ? "Opened the INI used by the active loader." : "Settings loaded.";
            return true;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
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

    async void InstallCoop()
    {
        string game = ChooseGameDirectory(_diagnostics.GameDirectory, "Install co-op");
        if (game == null) return;
        string source = AppDomain.CurrentDomain.BaseDirectory;
        if (File.Exists(Path.Combine(source, "RDR2.exe")) || !File.Exists(Path.Combine(source, "RDR2Coop.asi")))
        {
            using (var folder = new FolderBrowserDialog { Description = "Choose the extracted full RDR2-Coop package of this launcher version.", ShowNewFolderButton = false })
            {
                if (folder.ShowDialog(this) != DialogResult.OK) return;
                source = folder.SelectedPath;
            }
        }
        if (MessageBox.Show(this, "Install the modern co-op loader from:\n" + source + "\n\nInto:\n" + game
            + "\n\nClose RDR2 and back up your saves first. Existing shared loaders and settings will be kept. Different co-op files require a manual update.",
            "Install co-op", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
        Enabled = false;
        try
        {
            string result = await System.Threading.Tasks.Task.Run(() =>
            {
                if (!CoopInstaller.Same(Path.Combine(source, "RDR2-COOP.exe"), Application.ExecutablePath))
                    throw new IOException("Use the extracted package matching this launcher version.");
                return CoopInstaller.Install(source, game);
            });
            if (IsDisposed || Disposing) return;
            SetGameFolder(game);
            _status.Text = result;
            MessageBox.Show(this, result, "Install co-op");
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is System.Security.SecurityException)
        {
            if (!IsDisposed && !Disposing) MessageBox.Show(this, ex.Message, "Installation incomplete");
        }
        finally { if (!IsDisposed && !Disposing) Enabled = true; }
    }

    void InstallCharacterMods(string game)
    {
        game = ChooseGameDirectory(game ?? _diagnostics.GameDirectory, "Install character mods");
        if (game == null) return;
        if (!string.Equals(game, _diagnostics.GameDirectory, StringComparison.OrdinalIgnoreCase)) SetGameFolder(game);
        using (var dialog = new PlayableNpcDialog(game))
            if (dialog.ShowDialog(this) == DialogResult.OK)
                _status.Text = "Playable profiles installed. Restart RDR2 to use them.";
    }

    void SaveSettings()
    {
        SaveAndReadSettings();
    }

    Ini SaveAndReadSettings()
    {
        if (_iniPath == null) return null;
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
            return null;
        }
    }

}
