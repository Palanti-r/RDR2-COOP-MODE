using System;
using System.Drawing;
using System.Windows.Forms;
using RDR2Coop.Net;

sealed partial class ConnectionPage : FrontierPage
{
    readonly ComboBox _mode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 270, AccessibleName = "Connection mode" };
    readonly TextBox _name = new TextBox();
    readonly TextBox _guestServer = new TextBox(), _guestPort = new TextBox(), _guestPassword = new TextBox { UseSystemPasswordChar = true };
    readonly TextBox _hostRoom = new TextBox(), _hostPort = new TextBox(), _hostPassword = new TextBox { UseSystemPasswordChar = true };
    readonly CheckBox _guestPreferHost = new FrontierToggle { Text = "Prefer my story in this room", AutoSize = true };
    readonly CheckBox _hostPreferHost = new FrontierToggle { Text = "Prefer my story in this room", AutoSize = true };
    readonly CheckBox _publicRoom = new FrontierToggle { Text = "List my room online", AutoSize = true };
    readonly CheckBox _upnp = new FrontierToggle { Text = "Ask the router to forward the port (UPnP)", AutoSize = true };
    readonly GroupBox _guestGroup, _hostGroup;
    readonly Button _showGuestPassword = new FrontierButton { AutoSize = true, Text = "Show", AccessibleName = "Show guest room password" };
    readonly Button _showHostPassword = new FrontierButton { AutoSize = true, Text = "Show", AccessibleName = "Show host room password" };

    readonly Button _test = new FrontierButton { Text = "Test connection", AutoSize = true };

    public string PeerPassword { get; set; }
    public Func<string> SettingsPath { get; set; }
    readonly Action<bool> select;
    public OnlinePage Online { get; }
    public event EventHandler OnlineChanged;
    public bool Hosting => _mode.SelectedIndex >= 1;
    public event EventHandler RoleChanged;

    public ConnectionPage() : base("Connection")
    {
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(6) };
        var fields = CreateLayout();
        fields.MaximumSize = new Size(980, 0);
        var profile = GroupLayout("Choose your role and player name. Save and restart RDR2 to apply changes.");
        _mode.Items.AddRange(new object[] { "Guest — join a room", "Host — in game", "Local server — launcher" });
        AddPair(profile, "Mode", _mode, "Your player name", _name, 50);
        AddWide(fields, Group("Player", profile));

        var guest = GroupLayout("Enter the host address and UDP port, or leave the address blank to browse in game.");
        AddPair(guest, "Server address or room name", _guestServer, "Server port", _guestPort, 74);
        AddPasswordRow(guest, _guestPassword, _showGuestPassword, "guest");
        AddRow(guest, "", _guestPreferHost);
        AddRemoteServer();
        _guestGroup = Group("Guest connection", guest);

        var host = GroupLayout("Public rooms share your address. Give guests the password privately.");
        AddPair(host, "Room name", _hostRoom, "Host port", _hostPort, 74);
        AddPasswordRow(host, _hostPassword, _showHostPassword, "host");
        AddRow(host, "", _hostPreferHost);
        AddRow(host, "", _publicRoom);
        AddRow(host, "", _upnp);
        _hostGroup = Group("Host connection", host);

        AddWide(fields, _guestGroup);
        AddWide(fields, _hostGroup);
        AddLocalServer(fields);
        AddNote(fields, "Test connection checks the UDP port without joining. Start the relay first. Both hosting modes test this PC.");
        _test.Click += async (_, __) => await TestConnection();
        AddVoice(fields);
        scroll.Controls.Add(fields);
        var direct = new FrontierButton { Name = "DirectIpTab", Text = "Direct IP", Active = true, Dock = DockStyle.Fill };
        var online = new FrontierButton { Name = "OnlineTab", Text = "Online Co-op", Dock = DockStyle.Fill };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var body = new Panel { Dock = DockStyle.Fill };
        Online = new OnlinePage(this) { Visible = false };
        body.Controls.Add(scroll);
        body.Controls.Add(Online);
        layout.Controls.Add(direct, 0, 0);
        layout.Controls.Add(online, 1, 0);
        var strip = StatusStrip();
        layout.Controls.Add(strip, 0, 1);
        layout.SetColumnSpan(strip, 2);
        // Keep each test under its status indicator, outside both scrolling views.
        _test.Name = "TestConnection";
        _voiceTest.Name = "TestVoice";
        _test.AutoSize = _voiceTest.AutoSize = false;
        _test.Dock = _voiceTest.Dock = DockStyle.Fill;
        layout.Controls.Add(_test, 0, 2);
        layout.Controls.Add(_voiceTest, 1, 2);
        layout.Controls.Add(body, 0, 3);
        layout.SetColumnSpan(body, 2);
        Controls.Add(layout);
        select = useOnline =>
        {
            HidePasswords();
            if (onlineView == useOnline) return;
            onlineView = useOnline;
            ResetChecks();
            direct.Active = scroll.Visible = !useOnline;
            online.Active = Online.Visible = useOnline;
            direct.Invalidate();
            online.Invalidate();
        };
        direct.Click += (_, __) => select(false);
        online.Click += (_, __) => select(true);
        Online.Changed += (_, __) =>
        {
            ResetChecks();
            direct.Enabled = !Online.Running;
            OnlineChanged?.Invoke(this, EventArgs.Empty);
        };

        _mode.SelectedIndexChanged += (_, __) =>
        {
            HidePasswords();
            _guestGroup.Visible = !Hosting;
            _hostGroup.Visible = Hosting;
            _localGroup.Visible = _mode.SelectedIndex == 2;
            RoleChanged?.Invoke(this, EventArgs.Empty);
        };
        _mode.SelectedIndex = 0;
        VisibleChanged += (_, __) => { if (!Visible) HidePasswords(); };
    }

    async System.Threading.Tasks.Task TestConnection()
    {
        if (!CanProbe()) return;
        int revision = _revision;
        Report("Checking…", "UDP …");
        string result = "";
        _test.Enabled = false;
        _test.Text = "Testing UDP…";
        try
        {
            string address = PeerPassword != null || Hosting ? "127.0.0.1" : _guestServer.Text.Trim();
            int port = PeerPassword != null ? PeerSession.Port : int.Parse(Port(Hosting ? _hostPort.Text : _guestPort.Text, "UDP port"));
            if (string.IsNullOrWhiteSpace(address))
                throw new ArgumentException("Enter a server IP address or DNS hostname, not a room-list name.");

            var reply = await RoomProbe.CheckAsync(address, port);
            if (IsDisposed || Disposing || revision != _revision) return;
            ReportReply(reply, port);
            result = (reply.Version == WireProtocol.Version ? "Reachable" : "Protocol mismatch (expected " + WireProtocol.Version + ")")
                + ": " + address + ":" + port + ", " + reply.ElapsedMs + " ms, protocol " + reply.Version
                + ", " + reply.Players + "/" + reply.Max + " players."
                + (reply.Players == reply.Max ? " Room is full." : "")
                + (reply.RetrySeconds > 0 ? " Login paused. Retry in " + reply.RetrySeconds + "s." : "")
                + (reply.HasPassword ? " Password required (not checked)." : " No password advertised.");
            if (reply.Version != WireProtocol.Version)
            {
                ActionError.Show(this, "Test connection", result, hint: "Update the launcher and server to matching protocol versions.");
                return;
            }
        }
        catch (Exception ex)
        {
            if (!IsDisposed && !Disposing && revision == _revision)
            {
                Report(ex is TimeoutException ? "No response" : "Failed", "UDP · " + ex.GetType().Name);
                ActionError.Show(this, "Test connection", "UDP discovery failed.", ex);
                return;
            }
        }
        finally
        {
            if (!IsDisposed && !Disposing) { _test.Text = "Test connection"; _test.Enabled = true; }
        }
        if (!IsDisposed && !Disposing && revision == _revision)
            MessageBox.Show(FindForm(), result, "Game connection");
    }

    internal void UseDirectRoom(string address, int port, string password)
    {
        _mode.SelectedIndex = 0;
        _guestServer.Text = address;
        _guestPort.Text = port.ToString();
        _guestPassword.Text = password;
        _guestPreferHost.Checked = false;
        select(false);
    }

    public void LoadSettings(Ini ini)
    {
        HidePasswords();
        LoadVoice(ini);
        var profile = ConnectionProfiles.Load(ini);
        _mode.SelectedIndex = profile.LauncherHost ? 2 : profile.Hosting ? 1 : 0;
        _name.Text = profile.Name;
        _guestServer.Text = profile.GuestServer;
        _guestPort.Text = profile.GuestPort;
        _guestPassword.Text = profile.GuestPassword;
        _guestPreferHost.Checked = profile.GuestPreferHost;
        _hostRoom.Text = profile.RoomName;
        _hostPort.Text = profile.HostPort;
        _hostPassword.Text = profile.HostPassword;
        _hostPreferHost.Checked = profile.HostPreferHost;
        _publicRoom.Checked = profile.Public;
        _upnp.Checked = profile.UPnP;
    }

    public ConnectionProfiles Read() =>
        new ConnectionProfiles
        {
            Hosting = Hosting, LauncherHost = _mode.SelectedIndex == 2,
            Name = _name.Text.Trim(),
            GuestServer = _guestServer.Text.Trim(),
            GuestPort = Port(_guestPort.Text, "Guest server port"),
            GuestPassword = _guestPassword.Text.Trim(),
            GuestPreferHost = _guestPreferHost.Checked,
            RoomName = _hostRoom.Text.Trim(),
            HostPort = Port(_hostPort.Text, "Host port"),
            HostPassword = Hosting && string.IsNullOrWhiteSpace(_hostPassword.Text)
                ? throw new ArgumentException("Enter a room password to host.")
                : _hostPassword.Text.Trim(),
            HostPreferHost = _hostPreferHost.Checked,
            Public = _publicRoom.Checked,
            UPnP = _upnp.Checked,
        };

    void HidePasswords()
    {
        SetPasswordVisible(_guestPassword, _showGuestPassword, "guest", false);
        SetPasswordVisible(_hostPassword, _showHostPassword, "host", false);
    }

    static void SetPasswordVisible(TextBox password, Button toggle, string role, bool visible)
    {
        password.UseSystemPasswordChar = !visible;
        toggle.Text = visible ? "Hide" : "Show";
        toggle.AccessibleName = toggle.Text + " " + role + " room password";
    }

    static void AddPasswordRow(TableLayoutPanel layout, TextBox password, Button toggle, string role)
    {
        var row = new TableLayoutPanel
        {
            ColumnCount = 2, RowCount = 1, AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        password.AccessibleName = role + " room password";
        password.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        password.Margin = new Padding(0, 3, 6, 3);
        toggle.Anchor = AnchorStyles.Right;
        toggle.Margin = new Padding(0);
        toggle.MinimumSize = new Size(80, 0);
        toggle.Click += (_, __) => SetPasswordVisible(password, toggle, role, password.UseSystemPasswordChar);
        row.Controls.Add(password, 0, 0);
        row.Controls.Add(toggle, 1, 0);
        AddRow(layout, "Room password", row);
        row.Anchor = AnchorStyles.Left | AnchorStyles.Right;
    }

    static string Port(string text, string name)
    {
        if (string.IsNullOrWhiteSpace(text)) return ConnectionProfiles.DefaultPort;
        if (!int.TryParse(text, out int port) || port < 1 || port > 65535)
            throw new ArgumentException(name + " must be between 1 and 65535.");
        return port.ToString();
    }

    internal static GroupBox Group(string title, Control contents)
    {
        var group = new FrontierCard { Text = title, AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(16, 18, 16, 12), Margin = new Padding(3, 10, 3, 4) };
        group.Controls.Add(contents);
        var label = contents.Controls["GroupHint"];
        if (label != null)
        {
            var help = new FrontierHintButton("BlockHelp") { Anchor = AnchorStyles.Top | AnchorStyles.Right };
            help.Location = new Point(group.ClientSize.Width - help.Width - 12, 4);
            help.Explain(group.Text, label.Text);
            label.TextChanged += (_, __) => help.Explain(group.Text, label.Text);
            group.TextChanged += (_, __) => help.Explain(group.Text, label.Text);
            group.Controls.Add(help);
        }
        return group;
    }

    internal static TableLayoutPanel GroupLayout(string hint)
    {
        var panel = CreateLayout();
        var label = new Label { Name = "GroupHint", AutoSize = true, Text = hint,
            MaximumSize = new Size(540, 0), Margin = new Padding(3, 4, 3, 9) };
        panel.SizeChanged += (_, __) =>
        {
            int width = Math.Max(120, panel.ClientSize.Width - label.Margin.Horizontal);
            if (width != label.MaximumSize.Width) label.MaximumSize = new Size(width, 0);
        };
        AddWide(panel, label);
        return panel;
    }

    internal static TableLayoutPanel CreateLayout()
    {
        var layout = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        return layout;
    }

    static void AddPair(TableLayoutPanel layout, string left, Control first, string right, Control second, int percent)
    {
        var pair = new TableLayoutPanel { ColumnCount = 2, RowCount = 2, AutoSize = true, Dock = DockStyle.Top, Margin = Padding.Empty };
        pair.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, percent));
        pair.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100 - percent));
        void Field(int column, string caption, Control field)
        {
            field.AccessibleName = caption;
            field.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            field.Margin = new Padding(3, 3, column == 0 ? 14 : 3, 9);
            pair.Controls.Add(new Label { Text = caption, AutoSize = true }, column, 0);
            pair.Controls.Add(field, column, 1);
        }
        Field(0, left, first);
        Field(1, right, second);
        AddWide(layout, pair);
    }

    internal static void AddRow(TableLayoutPanel layout, string title, Control field)
    {
        int row = layout.RowCount++;
        if (title.Length > 0)
        {
            layout.Controls.Add(new Label { Text = title, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 9, 18, 9) }, 0, row);
            field.AccessibleName = title;
        }
        field.Margin = new Padding(3, 7, 3, 7);
        field.Anchor = field is TextBox ? AnchorStyles.Left | AnchorStyles.Right : AnchorStyles.Left;
        if (title.Length == 0)
        {
            layout.Controls.Add(field, 0, row);
            layout.SetColumnSpan(field, 2);
        }
        else layout.Controls.Add(field, 1, row);
    }

    internal static void AddWide(TableLayoutPanel layout, Control control)
    {
        int row = layout.RowCount++;
        layout.Controls.Add(control, 0, row);
        layout.SetColumnSpan(control, 2);
    }

    internal static void AddNote(TableLayoutPanel layout, string text) =>
        AddWide(layout, new Label { Text = text, AutoSize = true, MaximumSize = new Size(580, 0), Margin = new Padding(3, 9, 3, 3) });
}
