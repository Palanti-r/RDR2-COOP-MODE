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
        var settings = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        var save = new FrontierButton { Text = "Save SSH settings", AutoSize = true };
        var use = new FrontierButton { Text = "Use for game", AutoSize = true };
        settings.Controls.AddRange(new Control[] { save, use });
        AddWide(_remote, settings);
        AddNote(_remote, "OpenSSH opens a console for each action. Verify the host fingerprint before signing in. Enter passwords only there. The launcher saves just the address, SSH port, username and login method on this PC.");
        var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        foreach (RemoteRelay.Action action in Enum.GetValues(typeof(RemoteRelay.Action)))
        {
            var button = new FrontierButton { Text = action == RemoteRelay.Action.Status ? "Check status" : action.ToString(), AutoSize = true };
            button.Click += async (_, __) => await RunRemote(action);
            actions.Controls.Add(button);
        }
        AddWide(_remote, actions);
        AddWide(_remote, _service);
        var group = Group("VPS · rdr2coop-relay.service", _remote);
        group.Visible = false;
        AddWide(guest, group);
        _manage.CheckedChanged += (_, __) => group.Visible = _manage.Checked;
        foreach (Control box in new Control[] { _sshHost, _sshUser, _sshPort, _auth })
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

    string RemoteArguments(RemoteRelay.Action action) =>
        RemoteRelay.Arguments(_sshHost.Text.Trim(), _sshUser.Text.Trim(), _sshPort.Text.Trim(), _auth.SelectedIndex == 1, action);

    void ServiceMessage(string text, int code = 0)
    {
        _service.Text = "● " + text;
        _service.ForeColor = code == 20 ? Color.DarkGreen : code == 21 || code == 22 ? Color.Firebrick : Color.DimGray;
    }

    async Task RunRemote(RemoteRelay.Action action)
    {
        try
        {
            string arguments = RemoteArguments(action);
            if (action != RemoteRelay.Action.Status)
            {
                string warning = action == RemoteRelay.Action.Start ? "" : " Connected players will be disconnected.";
                if (MessageBox.Show(this, $"{action} rdr2coop-relay on {_sshHost.Text.Trim()}?{warning}",
                    "Remote server", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            }
            _remote.Enabled = _manage.Enabled = _mode.Enabled = false;
            ServiceMessage("Waiting for OpenSSH…");
            int code = await Task.Run(() => RemoteRelay.Run(arguments));
            if (!IsDisposed) ServiceMessage(RemoteRelay.Describe(code) + "   " + DateTime.Now.ToLongTimeString(), code);
        }
        catch (Exception ex) { if (!IsDisposed) ServiceMessage(ex.Message); }
        finally
        {
            if (!IsDisposed) _remote.Enabled = _manage.Enabled = _mode.Enabled = true;
        }
    }
}
