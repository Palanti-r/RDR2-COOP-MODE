using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using RDR2Coop.Mod;
using RDR2Coop.Net;

sealed class OnlinePage : FrontierPage
{
    readonly ConnectionPage connection;
    readonly TextBox room = new TextBox { Text = "Friends", MaxLength = 32 };
    readonly TextBox hostPassword = new TextBox { UseSystemPasswordChar = true, MaxLength = 128 };
    readonly TextBox hostInvite = new TextBox { ReadOnly = true };
    readonly TextBox passwordBox = new TextBox { UseSystemPasswordChar = true, MaxLength = 128 };
    readonly TextBox invite = new TextBox { MaxLength = 64 };
    readonly CheckBox publish = new FrontierToggle { Text = "List my room publicly", AutoSize = true };
    readonly DataGridView rooms = new DataGridView
    {
        AccessibleName = "Public rooms", ReadOnly = true, MultiSelect = false,
        AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
        RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, Height = 190, Dock = DockStyle.Top
    };
    readonly CheckBox relayOnly = new FrontierToggle { Text = "Relay only (requires TURN)", AutoSize = true };
    readonly ComboBox seats = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly Button allow = new FrontierButton { Text = "Approve", Accent = true };
    readonly Button drop = new FrontierButton { Text = "Decline / kick" };
    readonly Button block = new FrontierButton { Text = "Ban for session" };
    sealed class Seat
    {
        public string Id, Tag, Name;
        public int Port;
        public bool Approved;
        public override string ToString() => "#" + Id + " · " + (Name == null ? Tag : Name + " · " + Tag) + (Approved ? " · Approved" : " · Waiting");
    }

    bool addingRoom;
    Entry SelectedRoom => rooms.SelectedRows.Count == 1 ? rooms.SelectedRows[0].Tag as Entry : null;
    readonly Button create = new FrontierButton { Text = "Create room", Accent = true };
    readonly Button refresh = new FrontierButton { Text = "Browse rooms" };
    readonly Button join = new FrontierButton { Text = "Join room" };
    readonly Button copy = new FrontierButton { Text = "Copy invite" };
    readonly Button leave = new FrontierButton { Text = "Disconnect", AutoSize = true };
    readonly Label state = new Label { AutoSize = true, MaximumSize = new Size(540, 0) };
    readonly Label audio = new Label { AutoSize = true };
    readonly Label route = new Label { AutoSize = true };
    readonly Timer gameWatch = new Timer { Interval = 1000 };
    Process browser, peer, game;
    string gamePath;
    BuiltInServer server;
    IDisposable session;
    bool hosting;
    int count;
    int generation;
    public bool Running { get; private set; }
    public event EventHandler Changed;
    string Binary => Path.Combine(AppContext.BaseDirectory, "RDR2Coop", "Peer", "RDR2CoopPeer.exe");

    public OnlinePage(ConnectionPage connection) : base("Online Co-op")
    {
        this.connection = connection;
        gameWatch.Tick += (_, __) => { CheckHostGame(); RefreshNames(); };
        var panel = ConnectionPage.CreateLayout();
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(6) };
        scroll.Controls.Add(panel);
        Controls.Add(scroll);
        ConnectionPage.AddRow(panel, "WebRTC privacy", relayOnly);
        var hostPanel = ConnectionPage.GroupLayout("Private by default. List the room to let others find it. Set a password to restrict access.");
        ConnectionPage.AddRow(hostPanel, "Host room name", room);
        ConnectionPage.AddRow(hostPanel, "", publish);
        ConnectionPage.AddRow(hostPanel, "Password (optional)", hostPassword);
        ConnectionPage.AddRow(hostPanel, "Invite code", hostInvite);
        ConnectionPage.AddWide(hostPanel, new ServerButtons(create, copy));
        ConnectionPage.AddRow(hostPanel, "Guests", seats);
        ConnectionPage.AddWide(hostPanel, new ServerButtons(allow, drop, block));
        ConnectionPage.AddNote(hostPanel, "Approve public requests within 60 seconds. Compare the guest tag with your friend. It does not verify identity.");
        seats.SelectedIndexChanged += (_, __) => SeatButtons();
        allow.Click += (_, __) => Decide("allow");
        drop.Click += (_, __) => Decide("drop");
        block.Click += (_, __) => Decide("block");
        SeatButtons();


        var guestPanel = ConnectionPage.GroupLayout("Browse or paste an invite, then enter the password. UDP rooms open Direct IP.");
        foreach (var title in new[] { "Room name", "Connection", "Players", "Access" })
            rooms.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = title,
                FillWeight = title == "Room name" ? 36 : title == "Connection" ? 26 : 19,
                SortMode = DataGridViewColumnSortMode.NotSortable });
        ConnectionPage.AddWide(guestPanel, rooms);
        ConnectionPage.AddRow(guestPanel, "Invite code", invite);
        ConnectionPage.AddRow(guestPanel, "Room password", passwordBox);
        ConnectionPage.AddWide(guestPanel, new ServerButtons(refresh, join));
        ConnectionPage.AddWide(panel, ConnectionPage.Group("Guest connection", guestPanel));

        ConnectionPage.AddWide(panel, ConnectionPage.Group("Host connection", hostPanel));
        var sessionPanel = ConnectionPage.GroupLayout("Wait for Connected before Story Mode. Keep the launcher open. Exiting RDR2 closes your hosted room.");
        ConnectionPage.AddWide(sessionPanel, state);
        ConnectionPage.AddWide(sessionPanel, route);
        ConnectionPage.AddWide(sessionPanel, audio);
        ConnectionPage.AddWide(sessionPanel, leave);
        ConnectionPage.AddNote(sessionPanel, "Direct connections may reveal your IP to other players.");
        ConnectionPage.AddWide(panel, ConnectionPage.Group("Session", sessionPanel));
        create.Click += async (_, __) => await Start(true);
        join.Click += async (_, __) => await Start(false);
        leave.Click += (_, __) => Stop();
        refresh.Click += (_, __) => Browse();
        invite.TextChanged += (_, __) =>
        {
            if (SelectedRoom is Entry selected && invite.Text != selected.Invite)
                rooms.ClearSelection();
        };
        rooms.SelectionChanged += (_, __) =>
        {
            if (addingRoom || !(SelectedRoom is Entry item)) return;
            invite.Text = item.Invite;
            passwordBox.Clear();
            if (item.Address != null)
            {
                ShowState("Direct UDP " + item.Address + ":" + item.Port + ". Enter the server password if required. Join opens Direct IP. Save settings and restart RDR2.");
                return;
            }
            ShowState(item.Locked ? "Enter the room password, then join." : "Ready to join.");
        };
        copy.Click += (_, __) =>
        {
            try { Clipboard.SetText(hostInvite.Text); ShowState("Invite copied. Share it privately."); }
            catch (Exception ex) { Problem("Copy invite", "Clipboard unavailable. Copy the invite code manually.", ex); }
        };
        Disposed += (_, __) => { Stop(); gameWatch.Dispose(); };
        SetRunning(false);
        ShowState(File.Exists(Binary) ? "Select a public room or paste an invite code to join." : "Install the complete player ZIP.");
    }

    void SetRunning(bool value)
    {
        Running = value;
        create.Enabled = refresh.Enabled = join.Enabled = rooms.Enabled =
            relayOnly.Enabled = room.Enabled = publish.Enabled = hostPassword.Enabled = passwordBox.Enabled = !value;
        invite.ReadOnly = leave.Enabled = value;
        copy.Enabled = false;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    sealed class Entry
    {
        public string Name, Code, Address;
        public int Port, Version;
        public string Invite => Address == null ? "R2-" + Code : "";
        public bool Locked;
        public override string ToString() => Name;
    }

    void AddRoom(Entry item, string players)
    {
        bool keepEmpty = SelectedRoom == null;
        addingRoom = true;
        try
        {
            int index = rooms.Rows.Add(item.Name, item.Address == null ? "WebRTC" : "Direct IP",
                players, item.Locked ? "Locked" : "Open");
            rooms.Rows[index].Tag = item;
            // Keep incoming results from replacing a typed invite or password.
            if (keepEmpty)
            {
                rooms.CurrentCell = null;
                rooms.ClearSelection();
            }
        }
        finally { addingRoom = false; }
    }

    string unavailable;

    void Browse()
    {
        unavailable = "";
        if (SelectedRoom != null)
        {
            invite.Clear();
            passwordBox.Clear();
        }
        rooms.Rows.Clear();
        ShowState("Loading public rooms…");
        refresh.Enabled = false;
        try { browser = Launch("list", true); }
        catch (Exception ex) { refresh.Enabled = true; Problem("Browse rooms", "Could not start the room browser.", ex); }
    }

    void BrowseLine(string line)
    {
        if (line == null || line == "offline")
        {
            var old = browser;
            browser = null;
            CloseChild(old);
            refresh.Enabled = true;
            if (line != null) Problem("Browse rooms", "Directory unavailable.", hint: "Check your internet connection or use an invite.");
            else ShowState(unavailable + (rooms.Rows.Count == 0 ? "No public rooms. Create one or use an invite." : "Choose a public room from the list."));
            return;
        }
        if (line == "reserve udp") { unavailable += "Using backup UDP list. "; return; }
        if (line == "unavailable p2p") { unavailable += "P2P directory unavailable. "; return; }
        if (line == "unavailable udp") { unavailable = "UDP directory unavailable. "; return; }
        var fields = line.Split(' ');
        bool udp = fields.Length == 8 && fields[0] == "udp";
        if (!udp && (fields.Length != 5 || fields[0] != "room")) return;
        try
        {
            string encoded = fields[fields.Length - 1].Replace('-', '+').Replace('_', '/');
            string name = Encoding.UTF8.GetString(Convert.FromBase64String(encoded.PadRight((encoded.Length + 3) / 4 * 4, '=')));
            bool locked = fields[fields.Length - 2] == "true";
            if (udp)
            {
                if (!int.TryParse(fields[2], out int port) || port < 1024 || port > 65535 ||
                    !int.TryParse(fields[3], out int version)) return;
                AddRoom(new Entry { Address = fields[1], Port = port, Version = version, Locked = locked,
                    Name = name + (version == WireProtocol.Version ? "" : "  [v" + version + "]") }, fields[4] + "/" + fields[5]);
                return;
            }
            AddRoom(new Entry { Code = fields[1], Locked = locked, Name = name }, fields[2] + "/4");
        }
        catch (FormatException) { }
    }

    Process Launch(string args, bool list)
    {
        var child = new Process { StartInfo = new ProcessStartInfo(Binary, args)
            { UseShellExecute=false, CreateNoWindow=true, RedirectStandardInput=true, RedirectStandardOutput=true,
              WorkingDirectory=Path.GetDirectoryName(Binary), StandardOutputEncoding=Encoding.UTF8 } };
        if (!list && relayOnly.Checked) child.StartInfo.EnvironmentVariables["RDR2COOP_RELAY_ONLY"] = "1";
        child.OutputDataReceived += (_, line) =>
        {
            try { BeginInvoke((Action)(() =>
            {
                if (list ? browser != child : peer != child) return;
                if (list) BrowseLine(line.Data);
                else if (line.Data == null) Fail("Connection ended.");
                else HandleLine(line.Data);
            })); }
            catch (InvalidOperationException) { }
        };
        try { child.Start(); child.BeginOutputReadLine(); return child; }
        catch { CloseChild(child); throw; }
    }

    void ShowState(string text) { state.Text = text; }
    void Problem(string action, string message, Exception error = null, string hint = null)
    {
        ShowState(message);
        ActionError.Show(this, action, message, error, hint);
    }

    string signalFailure;
    bool voiceWarning;

    void Fail(string message, Exception error = null, string hint = null)
    {
        string action = hosting ? (copy.Enabled ? "Host room" : "Create room") : (count > 0 ? "Room connection" : "Join room");
        if (signalFailure != null) message += Environment.NewLine + signalFailure;
        Stop();
        connection.PeerStatus("Failed", "WebRTC · ERR");
        Problem(action, message, error, hint);
    }

    static string Encode(byte[] data) => Convert.ToBase64String(data).TrimEnd('=').Replace('+','-').Replace('/','_');

    public static string RoomKey(string code, string password)
    {
        if (password.Length == 0) return code;
        using (var kdf = new Rfc2898DeriveBytes(password, Encoding.ASCII.GetBytes("coop-v1:" + code), 600000, HashAlgorithmName.SHA256))
            return Encode(kdf.GetBytes(16));
    }

    async Task Start(bool host)
    {
        if (Running) return;
        string action = host ? "Create room" : "Join room";
        if (connection.LocalRunning) { Problem(action, "Stop the local server first."); return; }
        if (!host && SelectedRoom is Entry selected && selected.Address != null)
        {
            if (selected.Version != WireProtocol.Version) { Problem(action, "Different game protocol. Update the server or client."); return; }
            if (selected.Locked && string.IsNullOrWhiteSpace(passwordBox.Text)) { Problem(action, "Enter the server password."); return; }
            connection.UseDirectRoom(selected.Address, selected.Port, passwordBox.Text);
            passwordBox.Clear();
            return;
        }
        if (!File.Exists(Binary)) { Problem(action, "Room helper missing.", new FileNotFoundException("Cannot find the WebRTC helper.", Binary)); return; }
        var path = connection.SettingsPath?.Invoke();
        if (path == null) { Problem(action, "Choose your game folder first."); return; }
        string token = invite.Text.Trim();
        if (host)
        {
            if (publish.Checked && string.IsNullOrWhiteSpace(room.Text)) { Problem(action, "Enter a public room name."); return; }
            if (publish.Checked && hostPassword.Text.Length == 0 &&
                MessageBox.Show(this, "Anyone can request access. Approve only guests you trust. Direct connections may reveal your IP. List this room?",
                    "Public WebRTC room", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            var random = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(random);
            token = Encode(random);
        }
        else
        {
            if (token.Length == 25 && token.StartsWith("R2-", StringComparison.Ordinal)) token = token.Substring(3);
            if (!System.Text.RegularExpressions.Regex.IsMatch(token, @"\A[a-zA-Z0-9_-]{21}[AQgw]\z"))
            { Problem(action, "Select a room or paste a valid invite code."); return; }
        }
        var pending = browser;
        browser = null;
        CloseChild(pending);
        var attempt = ++generation;
        SetRunning(true);
        connection.PeerStatus("Connecting…", host ? "WebRTC · HOST" : "WebRTC · JOIN");
        hosting = host;
        signalFailure = null;
        voiceWarning = false;
        if (host) hostInvite.Text = "R2-" + token;
        else invite.Text = "R2-" + token;
        var secret = host ? hostPassword.Text : passwordBox.Text;
        string metadata = Listing(host, token, secret);
        ShowState("Connecting…");
        try
        {
            string code = await Task.Run(() => RoomKey(token, secret));
            if (attempt != generation) return;
            string password;
            using (var hash = SHA256.Create())
                password = BitConverter.ToString(hash.ComputeHash(Encoding.ASCII.GetBytes("coop-game:" + code))).Replace("-", "").Substring(0,32);
            bool voice = true;
            session = PeerSession.Start(path, host, password);
            var current = session;
            connection.PeerPassword = password;

            ShowState("Connecting…");
            if (host)
            {
                WatchHostGame(InstallationDiagnostics.GameDirectoryForIni(path));
                server = BuiltInServer.Start(PeerSession.Port, password, false, "Friends", null,
                    out string why, voicePort: PeerSession.VoicePort, gameDirectory: AppContext.BaseDirectory, loopback: true);
                if (server == null) throw new IOException(why.Split(';')[0]);
                for (int i=0; i<100 && server.VoiceState=="starting"; i++)
                {
                    await Task.Delay(100);
                    if (current != session) return;
                }
                voice = server.VoiceState == "serving";
                if (!voice) audio.Text = "Voice unavailable. Game connection still works.";
            }
            peer = Launch( (host ? "host " : "guest ") + (voice ? "voice" : "silent") + (host ? (publish.Checked ? " approve" : " manage") : ""), false);
            peer.StandardInput.WriteLine(code);
            peer.StandardInput.WriteLine(metadata);
            if (!host)
            {
                await Task.Delay(110000);
                if (current == session && count == 0) Fail("Connection timed out. Check signaling and TURN.");
            }
        }
        catch (Exception ex) { if (attempt == generation) Fail("Could not start the room connection.", ex); }
    }

    string Listing(bool host, string token, string password)
    {
        if (!host || !publish.Checked) return "-";
        return token + (password.Length == 0 ? " 0 " : " 1 ") + Encode(Encoding.UTF8.GetBytes(room.Text.Trim()));
    }

    void WatchHostGame(string directory)
    {
        gamePath = Path.GetFullPath(Path.Combine(directory, "RDR2.exe"));
        gameWatch.Start();
        CheckHostGame();
    }

    // Hosting starts in the launcher before Story Mode. Only close after observing
    // this installation's game process, even if the player changes launcher tabs.
    void CheckHostGame()
    {
        if (!Running || !hosting) return;
        if (game == null)
        {
            foreach (var candidate in Process.GetProcessesByName("RDR2"))
            {
                try
                {
                    if (game == null && string.Equals(candidate.MainModule?.FileName, gamePath, StringComparison.OrdinalIgnoreCase))
                        game = candidate;
                }
                catch (InvalidOperationException) { } // Exited during enumeration.
                catch (System.ComponentModel.Win32Exception) { } // Retry next tick.
                finally { if (candidate != game) candidate.Dispose(); }
            }
            return;
        }
        try { if (!game.HasExited) return; }
        catch (System.ComponentModel.Win32Exception) { return; }
        Stop();
        ShowState("RDR2 exited. Host room closed.");
    }

    void RefreshNames()
    {
        if (!hosting || server == null) return;
        for (int i = 0; i < seats.Items.Count; i++)
        {
            var seat = (Seat)seats.Items[i];
            if (seat.Port == 0) continue;
            var name = server.BridgeName(seat.Port);
            if (name == seat.Name) continue;
            seat.Name = name;
            seats.Items[i] = seat;
        }
    }

    void SeatButtons()
    {
        var seat = seats.SelectedItem as Seat;
        drop.Text = seat != null && !seat.Approved ? "Decline" : "Kick";
        allow.Enabled = seat != null && !seat.Approved;
        drop.Enabled = block.Enabled = seat != null;
    }

    void Decide(string action)
    {
        var seat = seats.SelectedItem as Seat;
        if (seat == null || peer == null || !hosting) return;
        if (action == "drop" && seat.Approved && MessageBox.Show(this,
            "Kick " + seat + "? They can rejoin.", "Kick guest", MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        if (action == "block" && MessageBox.Show(this,
            "Ban " + seat + " until the room closes? New joins from the same IP will also be blocked.",
            "Ban for session", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
            MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        if (!seats.Items.Contains(seat) || peer == null) return;
        try { peer.StandardInput.WriteLine(action + " " + seat.Id); }
        catch (IOException ex) { Fail("Could not contact the host helper.", ex); }
        catch (InvalidOperationException ex) { Fail("Host helper closed.", ex); }
    }

    void HandleLine(string line)
    {
        var parts = line.Split(' ');
        if (!hosting && parts.Length == 2 && parts[0] == "request")
        {
            ShowState("Contacting host · Your request tag is " + parts[1]);
            return;
        }
        if (hosting && parts.Length == 3 && parts[0] == "bridge" && int.TryParse(parts[2], out int port))
        {
            foreach (Seat item in seats.Items)
                if (item.Id == parts[1]) item.Port = port;
            return;
        }
        if (hosting && parts.Length == 3 && (parts[0] == "pending" || parts[0] == "admitted"))
        {
            var seat = new Seat { Id = parts[1], Tag = parts[2], Approved = parts[0] == "admitted" };
            seats.Items.Add(seat);
            if (!seat.Approved) ShowState("Join request " + seat.Tag + " · Select a guest in Host connection.");
            return;
        }
        if (hosting && parts.Length == 2 && (parts[0] == "approved" || parts[0] == "removed"))
        {
            for (int i = 0; i < seats.Items.Count; i++)
            {
                var seat = (Seat)seats.Items[i];
                if (seat.Id != parts[1]) continue;
                if (parts[0] == "removed") seats.Items.RemoveAt(i);
                else { seat.Approved = true; seats.Items[i] = seat; }

                SeatButtons();
                ShowState("Guest " + seat.Tag + " · " + parts[0]);
                break;
            }
            return;
        }
        if (line.StartsWith("signal-error ", StringComparison.Ordinal))
        {
            signalFailure = line.Substring(13);
            return;
        }
        switch (line)
        {
            case "ready":
                if (hosting) connection.PeerStatus("Room ready", "WebRTC · HOST");
                if (hosting) { copy.Enabled = true; ShowState(publish.Checked ? "Room listed. Waiting for guests." : "Private room ready. Copy your invite."); }
                else ShowState("Contacting host…");
                if (hosting && audio.Text.Length > 0) HandleLine("voice-error");
                break;
            case "direct": case "relayed": case "connected":
                count++;
                connection.PeerStatus("Connected", "WebRTC · " + line.ToUpperInvariant() + (hosting ? " · " + count + "/3" : ""));
                ShowState((line == "relayed" ? "Connected via relay" : "Connected") +
                    " · Start Story Mode" + (hosting ? " · " + count + "/3" : ""));
                break;
            case "disconnected":
                count = Math.Max(0, count - 1);
                if (hosting) connection.PeerStatus(count == 0 ? "Room ready" : "Connected", "WebRTC · HOST · " + count + "/3");
                if (!hosting) Fail("Disconnected.");
                else ShowState("Guest left. Connected guests: " + count);
                break;
            case "voice-error":
                connection.PeerStatus("Failed", "Mumble · ERR", true);
                audio.Text = "Voice unavailable. Game connection still works.";
                if (!voiceWarning)
                {
                    voiceWarning = true;
                    ActionError.Show(this, "Voice connection", audio.Text + " " + (server?.VoiceState ?? "voice-error"),
                        hint: "Run Test voice and check whether another Mumble server is using port 64738.");
                }
                break;
            case "invalid": Fail("The room helper rejected the room data.", hint: "Check the invite or shorten the public room name."); break;
            case "limited": Fail("Too many connections.", hint: "Wait a minute before trying again."); break;
            case "denied": Fail("This room declined the connection."); break;
            case "no-relay": Fail("Relay only requires TURN. No relay credentials available.", hint: "Ask the server administrator to enable TURN. Direct connections may reveal your IP address."); break;
            case "relay-only": route.Text = "Relay only · Direct connections disabled."; break;
            case "turn": route.Text = "Relay fallback available."; break;
            case "missing": Fail("Room offline or incorrect password.", hint: "Ask the host to confirm the room is open. Check the invite and password."); break;
            case "upgrade": Fail("Update the listener to support host moderation."); break;
            case "offline":
                if (!hosting && count > 0) Fail("Room connection ended.", hint: "Check that the host is still online and rejoin.");
                else Fail("Signaling unavailable.",
                    hint: signalFailure == "TLS certificate verification failed" ?
                        "Check your system clock. Ask the server administrator to verify the listener certificate." :
                        "Check your internet connection and the room listener address. Ask the host to verify the listener is online.");
                break;
            case "full":
                if (!hosting || !copy.Enabled) Fail("Room full or already in use.");
                else ShowState("Room full.");
                break;
            case "game-error": case "timeout": case "failed":
                if (hosting && copy.Enabled) ShowState("Guest connection failed. " + line);
                else Fail("Could not connect. WebRTC helper reported " + line + ".",
                    hint: line == "game-error" ? "Check that UDP port 27460 is available and restart the launcher." :
                        "Check that the host is online and the room listener has a working TURN relay.");
                break;
        }
    }

    static void CloseChild(Process child)
    {
        if (child == null) return;
        try { child.StandardInput.Close(); }
        catch (Exception) { }
        try
        {
            if (!child.WaitForExit(1500)) { child.Kill(); child.WaitForExit(500); }
        }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
        finally { child.Dispose(); }
    }

    void Stop()
    {
        generation++;
        gameWatch.Stop();
        game?.Dispose();
        game = null;
        var old = browser;
        browser = null;
        CloseChild(old);
        old = peer;
        peer = null;
        CloseChild(old);
        try { server?.Dispose(); }
        finally
        {
            server = null;
            session?.Dispose();
            session = null;
        }
        count = 0;
        connection.PeerPassword = null;
        if (IsDisposed || Disposing) return;
        seats.Items.Clear();
        SeatButtons();
        hostInvite.Clear();
        hostPassword.Clear();
        hosting = false;
        publish.Checked = false;
        passwordBox.Clear();
        audio.Text = route.Text = "";
        SetRunning(false);
        connection.PeerStatus("Disconnected", "WebRTC · STOP");
        ShowState("Disconnected.");
    }
}
