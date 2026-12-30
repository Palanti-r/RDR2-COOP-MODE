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
    readonly ComboBox _voiceService = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    readonly TableLayoutPanel _remote = CreateLayout();

    public readonly FrontierPage RemotePage = new FrontierPage("VPS server");

    void AddRemoteServer()
    {

        _auth.Items.AddRange(new object[] { "SSH key / agent", "Password (in OpenSSH)" });
        _auth.SelectedIndex = 0;
        var login = GroupLayout("Verify the host fingerprint. Enter SSH passwords only in the console.");
        AddRow(login, "VPS address", _sshHost);
        AddRow(login, "SSH port", _sshPort);
        AddRow(login, "Linux username", _sshUser);
        AddRow(login, "Sign in with", _auth);
        var save = new FrontierButton { Text = "Save SSH settings", AutoSize = true };
        var use = new FrontierButton { Text = "Use for game", AutoSize = true };
        AddWide(login, new ServerButtons(save, use));
        AddWide(_remote, Group("SSH", login));
        var relay = GroupLayout("Check the relay status first. Restarting it disconnects players.");
        var actions = new ServerButtons();
        foreach (RemoteRelay.Action action in Enum.GetValues(typeof(RemoteRelay.Action)))
        {
            var button = new FrontierButton { Text = action == RemoteRelay.Action.Status ? "Check status" : action.ToString(), AutoSize = true };
            button.Click += async (_, __) => await RunRemote(action);
            actions.Controls.Add(button);
        }
        AddWide(relay, actions);
        AddWide(_remote, Group("Game relay", relay));
        var voice = GroupLayout("Choose one voice service per port. Managed voice restarts the running relay.");
        _voiceService.Items.AddRange(new object[] { "Standalone Mumble", "Relay-managed Mumble" });
        _voiceService.SelectedIndex = 0;
        AddRow(voice, "Voice service", _voiceService);
        var checkVoice = new FrontierButton { Text = "Check voice" };
        var startVoice = new FrontierButton { Text = "Start voice" };
        var stopVoice = new FrontierButton { Text = "Stop voice" };
        _voiceService.SelectedIndexChanged += (_, __) =>
        {
            startVoice.Text = VoiceTarget == RemoteRelay.Target.ManagedVoice ? "Enable voice" : "Start voice";
            stopVoice.Text = VoiceTarget == RemoteRelay.Target.ManagedVoice ? "Disable voice" : "Stop voice";
        };
        checkVoice.Click += async (_, __) => await RunRemote(RemoteRelay.Action.Status, VoiceTarget);
        startVoice.Click += async (_, __) => await RunRemote(RemoteRelay.Action.Start, VoiceTarget);
        stopVoice.Click += async (_, __) => await RunRemote(RemoteRelay.Action.Stop, VoiceTarget);
        AddWide(voice, new ServerButtons(checkVoice, startVoice, stopVoice));
        AddWide(_remote, Group("Voice chat", voice));
        AddWide(_remote, _service);
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(18) };
        scroll.Controls.Add(_remote);
        RemotePage.Controls.Add(scroll);
        foreach (Control box in new Control[] { _sshHost, _sshUser, _sshPort, _auth, _voiceService })
            box.TextChanged += (_, __) => ServiceMessage("Status unknown");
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
            catch (Exception ex) { ServiceMessage(ex.Message); ActionError.Show(this, "SSH settings", "Cannot save SSH settings.", ex); }
        };
        use.Click += (_, __) =>
        {
            try
            {
                if (!Enabled || LocalRunning) throw new ArgumentException("Choose game settings and stop any local relay first.");
                string host = RemoteRelay.ValidateHost(_sshHost.Text.Trim());
                _mode.SelectedIndex = 0;
                _guestServer.Text = host;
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
        _service.ForeColor = code == 20 ? FrontierTheme.Success : code == 21 || code == 22 ? FrontierTheme.Error : FrontierTheme.Muted;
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
            _remote.Enabled = false;
            ServiceMessage("Waiting for OpenSSH…");
            int code = await Task.Run(() => RemoteRelay.Run(arguments));
            if (IsDisposed) return;
            string result = voice && code == 22 ? "Down — check journalctl -u mumble-server." :
                voice && code == 24 ? "Standalone service missing. Install mumble-server." : RemoteRelay.Describe(code);
            ServiceMessage(name + " · " + result + "   " + DateTime.Now.ToLongTimeString(), code);
            if (code != 20 && code != 23 && code != 30 && code != 31 &&
                !(code == 21 && (action == RemoteRelay.Action.Status || action == RemoteRelay.Action.Stop)))
                ActionError.Show(this, "Remote server", name + " · " + action + " · SSH exit code " + code, hint: result);
        }
        catch (Exception ex) { if (!IsDisposed) { ServiceMessage(ex.Message); ActionError.Show(this, "Remote server", action.ToString(), ex); } }
        finally
        {
            if (!IsDisposed) _remote.Enabled = true;
        }
    }
}
