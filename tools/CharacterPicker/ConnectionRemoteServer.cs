using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

sealed partial class ConnectionPage
{
    const string RemoteKey = @"Software\RDR2Coop\RemoteRelay";
    readonly TextBox _sshHost = new TextBox(), _sshUser = new TextBox(), _sshPort = new TextBox { Text = "22" };
    readonly ComboBox _auth = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    readonly Label _service = new Label { AutoSize = true, MaximumSize = new Size(540, 0) };
    readonly CheckBox _manage = new CheckBox { AutoSize = true, Text = "Manage a remote server (SSH)" };
    readonly ComboBox _voiceService = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    readonly CheckBox _voiceOn = new CheckBox { Text = "Enable voice server", AutoSize = true, AutoCheck = false, CheckState = CheckState.Indeterminate };
    readonly TableLayoutPanel _remote = CreateLayout();

    void AddRemoteServer(TableLayoutPanel guest)
    {
        AddWide(guest, _manage);
        _auth.Items.AddRange(new object[] { "SSH key / agent", "Password (in OpenSSH)" });
        _auth.SelectedIndex = 0;
        AddRow(_remote, "VPS address", _sshHost);
        AddRow(_remote, "SSH port", _sshPort);
        AddRow(_remote, "Linux username", _sshUser);
        AddRow(_remote, "Sign in with", _auth);
        var save = new FrontierButton { Text = "Save SSH settings", AutoSize = true };
        var use = new FrontierButton { Text = "Use for game", AutoSize = true };
        AddWide(_remote, new ServerButtons(save, use));
        AddNote(_remote, "OpenSSH opens a console for each action. Verify the host fingerprint before signing in. Enter passwords only there. The launcher saves just the address, SSH port, username and login method on this PC.");
        var actions = new ServerButtons();
        foreach (RemoteRelay.Action action in Enum.GetValues(typeof(RemoteRelay.Action)))
        {
            var button = new FrontierButton { Text = action == RemoteRelay.Action.Status ? "Check status" : action.ToString(), AutoSize = true };
            button.Click += async (_, __) => await RunRemote(action);
            actions.Controls.Add(button);
        }
        AddWide(_remote, actions);
        _voiceService.Items.AddRange(new object[] { "Standalone Mumble", "Relay-managed Mumble" });
        _voiceService.SelectedIndex = 0;
        AddRow(_remote, "Voice service", _voiceService);
        AddRow(_remote, "", _voiceOn);
        var checkVoice = new FrontierButton { Text = "Check voice" };
        var apply = new FrontierButton { Text = "Apply voice", Enabled = false };
        _voiceOn.Click += (_, __) => _voiceOn.CheckState = _voiceOn.CheckState == CheckState.Checked
            ? CheckState.Unchecked : CheckState.Checked;
        _voiceOn.CheckStateChanged += (_, __) => apply.Enabled = _voiceOn.CheckState != CheckState.Indeterminate;
        checkVoice.Click += async (_, __) => await RunRemote(RemoteRelay.Action.Status, VoiceTarget);
        apply.Click += async (_, __) => await RunRemote(_voiceOn.Checked ? RemoteRelay.Action.Start : RemoteRelay.Action.Stop, VoiceTarget);
        AddWide(_remote, new ServerButtons(checkVoice, apply));
        AddNote(_remote, "Standalone controls mumble-server.service now. Managed changes voice at relay startup and restarts a running relay. Use only one voice server per port.");
        AddWide(_remote, _service);
        var group = Group("VPS · rdr2coop-relay.service", _remote);
        group.Visible = false;
        AddWide(guest, group);
        _manage.CheckedChanged += (_, __) => group.Visible = _manage.Checked;
        foreach (Control box in new Control[] { _sshHost, _sshUser, _sshPort, _auth, _voiceService })
            box.TextChanged += (_, __) =>
            {
                _voiceOn.CheckState = CheckState.Indeterminate;
                ServiceMessage("Status unknown");
            };
        save.Click += (_, __) =>
        {
            try
            {
                RemoteArguments(RemoteRelay.Action.Status);
                using (var key = Registry.CurrentUser.CreateSubKey(RemoteKey))
                {
                    key.SetValue("Host", _sshHost.Text.Trim());
                    key.SetValue("User", _sshUser.Text.Trim());
                    key.SetValue("Port", _sshPort.Text.Trim());
                    key.SetValue("Auth", _auth.SelectedIndex);
                }
                ServiceMessage("SSH settings saved on this PC.");
            }
            catch (Exception ex) { ServiceMessage(ex.Message); }
        };
        use.Click += (_, __) =>
        {
            try
            {
                _guestServer.Text = RemoteRelay.ValidateHost(_sshHost.Text.Trim());
                ServiceMessage("Game address copied. Check the game UDP port and room password, then save settings.");
            }
            catch (ArgumentException ex) { ServiceMessage(ex.Message); }
        };
        ServiceMessage("Status unknown");
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RemoteKey))
            {
                if (key == null) return;
                _sshHost.Text = key.GetValue("Host") as string ?? "";
                _sshUser.Text = key.GetValue("User") as string ?? "";
                _sshPort.Text = key.GetValue("Port") as string ?? "22";
                _auth.SelectedIndex = Equals(key.GetValue("Auth"), 1) ? 1 : 0;
            }
        }
        catch (Exception ex) { ServiceMessage("Cannot read saved SSH settings. " + ex.Message); }
    }

    RemoteRelay.Target VoiceTarget => _voiceService.SelectedIndex == 1
        ? RemoteRelay.Target.ManagedVoice : RemoteRelay.Target.StandaloneVoice;

    string RemoteArguments(RemoteRelay.Action action, RemoteRelay.Target target = RemoteRelay.Target.Relay) =>
        RemoteRelay.Arguments(_sshHost.Text.Trim(), _sshUser.Text.Trim(), _sshPort.Text.Trim(), _auth.SelectedIndex == 1, action, target);

    void ServiceMessage(string text, int code = 0)
    {
        _service.Text = "● " + text;
        _service.ForeColor = code == 20 ? Color.DarkGreen : code == 21 || code == 22 ? Color.Firebrick : Color.DimGray;
    }

    async Task RunRemote(RemoteRelay.Action action, RemoteRelay.Target target = RemoteRelay.Target.Relay)
    {
        try
        {
            string arguments = RemoteArguments(action, target);
            bool voice = target != RemoteRelay.Target.Relay;
            bool managed = target == RemoteRelay.Target.ManagedVoice;
            string name = voice ? _voiceService.Text : "rdr2coop-relay";
            if (action != RemoteRelay.Action.Status)
            {
                string verb = managed ? (action == RemoteRelay.Action.Start ? "Enable" : "Disable") : action.ToString();
                string warning = managed ? " A running relay will restart and disconnect players." :
                    action == RemoteRelay.Action.Start ? "" : voice ? " Voice clients will disconnect." : " Connected players will be disconnected.";
                if (MessageBox.Show(this, $"{verb} {name} on {_sshHost.Text.Trim()}?{warning}",
                    "Remote server", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            }
            _remote.Enabled = _manage.Enabled = _mode.Enabled = false;
            ServiceMessage("Waiting for OpenSSH…");
            int code = await Task.Run(() => RemoteRelay.Run(arguments));
            if (IsDisposed) return;
            if (voice)
                _voiceOn.CheckState = code == 20 || code == 30 ? CheckState.Checked :
                    code == 21 || code == 22 || code == 31 ? CheckState.Unchecked : CheckState.Indeterminate;
            string result = voice && code == 22 ? "Down — check journalctl -u mumble-server." :
                voice && code == 24 ? "Standalone service missing. Install mumble-server." : RemoteRelay.Describe(code);
            ServiceMessage(name + " · " + result + "   " + DateTime.Now.ToLongTimeString(), code);
        }
        catch (Exception ex) { if (!IsDisposed) ServiceMessage(ex.Message); }
        finally
        {
            if (!IsDisposed) _remote.Enabled = _manage.Enabled = _mode.Enabled = true;
        }
    }
}
