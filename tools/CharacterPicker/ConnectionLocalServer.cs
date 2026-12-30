using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows.Forms;
using RDR2Coop.Mod;
using RDR2Coop.Net;

sealed partial class ConnectionPage
{
    readonly Timer _poll = new Timer { Interval = 3000 };
    readonly Label _localStatus = new Label { AutoSize = true, Text = "● Stopped", MaximumSize = new Size(560, 0) };
    readonly Label _localNote = new Label { AutoSize = true, MaximumSize = new Size(560, 0) };
    readonly Button _localToggle = new FrontierButton { AutoSize = true, Text = "Save and start" };
    readonly Button _lookup = new FrontierButton { AutoSize = true, Text = "Get public IP" };
    readonly Button _copy = new FrontierButton { AutoSize = true, Text = "Copy address", Enabled = false };
    readonly TextBox _endpoint = new TextBox { ReadOnly = true };
    sealed class LocalGuest
    {
        public long Connection;
        public string Name;
        public override string ToString() => "#" + Connection + " · " + Name;
    }
    readonly ComboBox _guests = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly Button _kickGuest = new FrontierButton { Text = "Kick", Enabled = false };
    readonly Button _banGuest = new FrontierButton { Text = "Ban for session", Enabled = false };

    void RefreshGuests()
    {
        var current = _guests.SelectedItem as LocalGuest;
        var list = _server?.Guests();
        if (list != null && list.Select(p => p.connection).SequenceEqual(_guests.Items.Cast<LocalGuest>().Select(p => p.Connection))) return;
        _guests.Items.Clear();
        _kickGuest.Enabled = _banGuest.Enabled = false;
        if (list == null) return;
        foreach (var p in list)
        {
            var item = new LocalGuest { Connection = p.connection, Name = p.name };
            _guests.Items.Add(item);
            if (item.Connection == current?.Connection) _guests.SelectedItem = item;
        }
    }

    void ModerateGuest(bool ban)
    {
        var target = _guests.SelectedItem as LocalGuest;
        var server = _server;
        if (target == null || server == null || _stopping) return;
        var question = ban ? "Ban " + target + " until this server stops? New joins from the same IP will also be blocked."
                           : "Kick " + target + "? They can rejoin.";
        if (MessageBox.Show(this, question, "Manage guest", MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes || server != _server || _stopping) return;
        _localNote.Text = server.Moderate(target.Connection, ban)
            ? target + (ban ? " banned for this session." : " kicked.") : "That guest already left.";
        RefreshGuests();
    }

    GroupBox _localGroup;
    BuiltInServer _server;
    bool _stopping;
    public Func<Ini> SaveForServer;
    public bool LocalRunning => _server != null;

    void AddLocalServer(TableLayoutPanel fields)
    {
        var panel = GroupLayout("Start the server before Story Mode and keep this window open.");
        AddWide(panel, _localStatus);
        AddWide(panel, new ServerButtons(_localToggle, _lookup, _copy));
        AddRow(panel, "Friends join", _endpoint);
        AddRow(panel, "Guests", _guests);
        AddWide(panel, new ServerButtons(_kickGuest, _banGuest));
        _guests.SelectedIndexChanged += (_, __) => _kickGuest.Enabled = _banGuest.Enabled = _guests.SelectedItem != null;
        _kickGuest.Click += (_, __) => ModerateGuest(false);
        _banGuest.Click += (_, __) => ModerateGuest(true);
        AddWide(panel, _localNote);
        AddNote(panel, "Get public IP contacts api.ipify.org. Online checks this PC only. Forward the game UDP port for internet play.");
        _localGroup = Group("Local server", panel);
        AddWide(fields, _localGroup);
        _localToggle.Click += async (_, __) => await ToggleLocal();
        _poll.Tick += async (_, __) => await RefreshLocal();
        _lookup.Click += async (_, __) => await LookupAddress();
        _hostPort.TextChanged += (_, __) => _endpoint.Clear();
        _endpoint.TextChanged += (_, __) => _copy.Enabled = _endpoint.TextLength > 0;
        _copy.Click += (_, __) =>
        {
            try { Clipboard.SetText(_endpoint.Text); }
            catch (Exception ex) { ActionError.Show(this, "Copy address", "Copy the selected address manually.", ex); _endpoint.SelectAll(); _endpoint.Focus(); }
        };
        Disposed += (_, __) =>
        {
            _poll.Dispose();
            if (!_stopping) _server?.Dispose();
        };
    }

    async Task ToggleLocal()
    {
        _localToggle.Enabled = false;
        _localNote.Text = "";
        try
        {
            if (LocalRunning)
            {
                _poll.Stop();
                ResetChecks();
                _localStatus.Text = "● Stopping…";
                _stopping = true;
                await Task.Run(() => _server.Stop(true));
                _server = null;
                if (IsDisposed) return;
                RefreshGuests();
                _localStatus.Text = "● Stopped";
                _localStatus.ForeColor = FrontierTheme.Muted;
                return;
            }

            var profile = Read();
            int port = int.Parse(profile.HostPort);
            int voice = _follow.Checked && _serveVoice.Checked ? int.Parse(VoicePort()) : 0;
            if (voice == port) throw new ArgumentException("Choose a separate port for voice.");
            var ini = SaveForServer();
            if (ini == null) return; // SaveAndReadSettings already explains the failure.
            var limits = new LoginLimits(ini.Get("Net", "MaxLoginAttempts", 10),
                ini.Get("Net", "LoginWindow", 300), ini.Get("Net", "LoginBanDuration", 900));
            string registry = profile.Public ? RoomRegistrySettings.Read(ini.Get("Coop", "ListServer", ""), out _).FirstOrDefault() : null;
            _server = BuiltInServer.Start(port, profile.HostPassword, profile.UPnP, profile.RoomName,
                registry, out string why, voicePort: voice, loginLimits: limits, gameDirectory: AppContext.BaseDirectory);
            if (_server == null) throw new InvalidOperationException(why.Split(';')[0]);
            _localStatus.Text = "● Starting…";
            _poll.Start();
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            ActionError.Show(this, _stopping ? "Stop server" : "Save and start", "Local server operation failed.", ex);
            _localStatus.Text = "● " + ex.Message;
            _localStatus.ForeColor = FrontierTheme.Error;
        }
        finally
        {
            _stopping = false;
            if (!IsDisposed)
            {
                _mode.Enabled = _hostGroup.Enabled = _follow.Enabled = _voicePort.Enabled = !LocalRunning;
                _serveVoice.Enabled = !LocalRunning && _follow.Checked;
                _localToggle.Text = LocalRunning ? "Stop server" : "Save and start";
                _localToggle.Enabled = true;
            }
        }
        if (LocalRunning) await RefreshLocal();
    }

    async Task RefreshLocal()
    {
        var server = _server;
        if (server == null) return;
        try
        {
            RefreshGuests();
            var reply = await RoomProbe.CheckAsync("127.0.0.1", server.Port, 1000);
            if (IsDisposed || server != _server || !_poll.Enabled) return;
            if (!onlineView && _mode.SelectedIndex == 2) ReportReply(reply, server.Port);
            _localStatus.Text = $"● Online   UDP {server.Port}   {reply.Players}/{reply.Max} players   Voice {server.VoiceState}";
            _localStatus.ForeColor = FrontierTheme.Success;
            _localNote.Text = server.TakeNote() ?? _localNote.Text;
        }
        catch (Exception ex)
        {
            if (IsDisposed || server != _server || !_poll.Enabled) return;
            if (!onlineView && _mode.SelectedIndex == 2) Report("No response", "UDP · localhost");
            _localStatus.Text = "● No local response. " + ex.Message;
            _localStatus.ForeColor = FrontierTheme.Error;
        }
    }

    async Task LookupAddress()
    {
        _lookup.Enabled = false;
        _endpoint.Clear();
        try
        {
            var ip = await Task.Run(() =>
            {
                var request = WebRequest.CreateHttp("https://api.ipify.org");
                request.Timeout = request.ReadWriteTimeout = 5000;
                request.AllowAutoRedirect = false;
                using (var response = request.GetResponse())
                using (var reader = new StreamReader(response.GetResponseStream()))
                {
                    if (!IPAddress.TryParse(reader.ReadLine(), out var parsed) || parsed.AddressFamily != AddressFamily.InterNetwork)
                        throw new IOException("No IPv4 address returned.");
                    return parsed;
                }
            });
            if (!IsDisposed) _endpoint.Text = ip + ":" + Port(_hostPort.Text, "Host port");
        }
        catch (Exception ex) { if (!IsDisposed) { _localNote.Text = "Address lookup failed. " + ex.Message; ActionError.Show(this, "Public IP", "Address lookup failed.", ex); } }
        finally { if (!IsDisposed) _lookup.Enabled = true; }
    }
}
