using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using RDR2Coop.Net;

sealed class PlayableNpcDialog : Form
{
    readonly ComboBox _character = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
    readonly CheckBox _playerAnimations = new CheckBox { Text = "Force player weapon animations for this guest", AutoSize = true, Enabled = false };
    readonly Button _install = new FrontierButton { Text = "&Install", AutoSize = true, Padding = new Padding(12, 4, 12, 4), Enabled = false, Accent = true };
    readonly string _gameDirectory;
    readonly string _iniPath;
    readonly LmlInstallPanel _loader;
    readonly (string name, string model)[] _guests;

    public string[] NativeReloadModels { get; private set; }

    public PlayableNpcDialog(string gameDirectory, string iniPath)
    {
        _gameDirectory = gameDirectory;
        _iniPath = iniPath;
        Text = "Install character mods";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Font = new Font("Segoe UI", 10f);
        string[] models = PlayableNpcProfiles.BuiltInModels();
        _guests = CharacterPolicy.Guests.Where(guest => CharacterPolicy.NeedsDefaultOutfit(guest.model)
            && models.Contains(guest.model, StringComparer.OrdinalIgnoreCase)).ToArray();
        _character.Items.Add($"All {_guests.Length} built-in guests");
        _character.Items.AddRange(_guests.Select(guest => guest.name).ToArray());
        _character.SelectedIndex = 0;
        _character.AccessibleName = "Guest character";

        var layout = new TableLayoutPanel
        {
            AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 2,
            MinimumSize = new Size(620, 0)
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var help = new Label
        {
            Text = "Close RDR2 and click Install to apply the built-in character profiles.",
            AutoSize = true, MaximumSize = new Size(580, 0), Margin = new Padding(3, 3, 3, 12)
        };
        var intro = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Dock = DockStyle.Fill };
        _loader = new LmlInstallPanel(gameDirectory);
        intro.Controls.Add(_loader);
        intro.Controls.Add(help);
        layout.Controls.Add(intro, 0, 0);
        layout.SetColumnSpan(intro, 2);
        layout.Controls.Add(new Label { Text = "Guest character", AutoSize = true }, 0, 1);
        layout.Controls.Add(_character, 0, 2);
        layout.SetColumnSpan(_character, 2);
        layout.Controls.Add(_playerAnimations, 0, 3);
        layout.SetColumnSpan(_playerAnimations, 2);
        _character.SelectedIndexChanged += (_, __) =>
        {
            _playerAnimations.Checked = false;
            _playerAnimations.Enabled = _character.SelectedIndex > 0;
        };

        var companions = new FrontierButton { Text = "Install experimental animation resources (ZIP)", AutoSize = true, Padding = new Padding(12, 4, 12, 4) };
        companions.Click += (_, __) => InstallCompanions();
        layout.Controls.Add(companions, 0, 4);
        layout.SetColumnSpan(companions, 2);
        var cancel = new FrontierButton { Text = "Cancel", AutoSize = true, Padding = new Padding(12, 4, 12, 4), DialogResult = DialogResult.Cancel };
        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        buttons.Controls.AddRange(new Control[] { _install, cancel });
        layout.Controls.Add(buttons, 0, 5);
        layout.SetColumnSpan(buttons, 2);
        Controls.Add(layout);
        CancelButton = cancel;
        AcceptButton = _install;
        _loader.InstallationChanged += (_, __) => _install.Enabled = _loader.Ready;
        _install.Click += (_, __) => Install();
        _install.Enabled = _loader.Ready;
        FrontierTheme.Apply(this);
    }

    void InstallCompanions()
    {
        using (var dialog = new OpenFileDialog { Filter = "Character archive (*.zip)|*.zip", Title = "Choose original VDL ZIP or companion test ZIP" })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                _loader.InstallBuiltInIfNeeded();
                var added = CharacterCompanionInstaller.Install(_gameDirectory, dialog.FileName);
                MessageBox.Show(this, "Verified all eight animation resources. Added " + added.Length + " new files; identical existing files reused.\n\n"
                    + (added.Length == 0 ? "" : "To undo this test, close the game and remove only these newly added files:\n" + string.Join("\n", added) + "\n\n")
                    + "Restart RDR2. The model table and guest settings are unchanged. Test free roam with a disposable save.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException || ex is ArgumentException)
            { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }

    void Install()
    {
        try
        {
            string model = _character.SelectedIndex == 0 ? null : _guests[_character.SelectedIndex - 1].model;
            _loader.InstallBuiltInIfNeeded();
            var installed = PlayableNpcProfiles.InstallBuiltIn(_gameDirectory, model, _playerAnimations.Checked);
            NativeReloadModels = installed.models.Where(m => !CharacterPolicy.IsSadie(m)).ToArray();
            if (_iniPath != null && NativeReloadModels.Length != 0)
                Ini.AddCoopListValues(_iniPath, "GuestNativeReloadModels", NativeReloadModels);
            string settings = NativeReloadModels.Length == 0
                ? "Sadie uses on-foot recovery when Guest Reload Fix is enabled."
                : _iniPath != null
                ? "Guest reload settings saved."
                : "Open the installed RDR2Coop.ini in the app and add these models to Guest Native Reload Models.\n"
                    + string.Join(", ", NativeReloadModels);
            MessageBox.Show(this, "Playable guest profiles are available at\n" + installed.path
                + "\n\nLenny's Mod Loader loads this replacement when RDR2 starts. Ensure no other mod takes priority for metapeds.ymt. " + settings
                + "\n\nRestart RDR2 and choose your guest in the in-game Character tab.",
                Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException || ex is ArgumentException)
        {
            MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
