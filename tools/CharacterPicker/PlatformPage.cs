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

sealed class PlatformPage : FrontierPage
{
    readonly ConnectionPage connection;
    readonly ComboBox provider = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly ComboBox friends = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, DisplayMember = "Name" };
    readonly ComboBox invites = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, DisplayMember = "Name" };
    readonly Button login = new FrontierButton { Text = "Sign in", Accent = true };
    readonly Button leave = new FrontierButton { Text = "Disconnect" };
    readonly Button create = new FrontierButton { Text = "Create lobby" };
    readonly Button refresh = new FrontierButton { Text = "Refresh lists" };
    readonly Button invite = new FrontierButton { Text = "Invite friend" };
    readonly Button join = new FrontierButton { Text = "Accept invite" };
    readonly Label state = new Label { AutoSize = true, MaximumSize = new Size(540, 0) };
    readonly Label audio = new Label { AutoSize = true };
    Process platform, peer;
    BuiltInServer server;
    IDisposable session;
    bool hosting;
    int count;
    public bool Running => platform != null;
    public event EventHandler Changed;
    string Folder => Path.Combine(AppContext.BaseDirectory, "RDR2Coop", "Peer");
    string Binary => Path.Combine(Folder, provider.SelectedIndex == 0 ? "SteamLobby.exe" : "EpicLobby.exe");

    public PlatformPage(ConnectionPage connection) : base("Steam / Epic Games")
    {
        this.connection = connection;
        var panel = ConnectionPage.CreateLayout();
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(20) };
        scroll.Controls.Add(panel);
        Controls.Add(scroll);
        provider.Items.AddRange(new[] { "Steam", "Epic Games" });
        provider.SelectedIndex = 0;
        ConnectionPage.AddNote(panel, "Choose the same platform as your friends. Keep this launcher open while playing. Direct connections may reveal your IP to other players.");
        ConnectionPage.AddWide(panel, provider);
        ConnectionPage.AddWide(panel, new ServerButtons(login, leave));
        ConnectionPage.AddWide(panel, state);
        ConnectionPage.AddWide(panel, audio);
        ConnectionPage.AddWide(panel, new ServerButtons(create, refresh));
        ConnectionPage.AddNote(panel, "Friends");
        ConnectionPage.AddWide(panel, friends);
        ConnectionPage.AddWide(panel, new ServerButtons(invite, join));
        ConnectionPage.AddNote(panel, "Incoming lobby invitations");
        ConnectionPage.AddWide(panel, invites);
        provider.SelectedIndexChanged += (_, __) => ResetControls();
        login.Click += (_, __) =>
        {
            if (connection.LocalRunning) { ShowState("Stop the local server first."); return; }
            if (connection.SettingsPath?.Invoke() == null) { ShowState("Choose a game folder first."); return; }
            try
            {
                platform = Launch(Binary, "", true);
                login.Enabled = provider.Enabled = false;
                leave.Enabled = true;
                Changed?.Invoke(this, EventArgs.Empty);
                ShowState("Waiting for platform sign-in…");
            }
            catch (Exception) { Fail("Cannot start platform. Check its SDK installation."); }
        };
        leave.Click += (_, __) => Stop();
        refresh.Click += (_, __) => { friends.Items.Clear(); invites.Items.Clear(); Command("refresh"); };
        invite.Click += (_, __) => Selected(friends, "invite ");
        join.Click += (_, __) => Selected(invites, "join ");
        create.Click += (_, __) =>
        {
            byte[] key = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(key);
            create.Enabled = join.Enabled = false;
            Command("create " + Convert.ToBase64String(key).TrimEnd('=').Replace('+','-').Replace('/','_'));
        };
        Disposed += (_, __) => Stop();
        ResetControls();
    }

    void ResetControls()
    {
        friends.Items.Clear();
        invites.Items.Clear();
        provider.Enabled = true;
        login.Enabled = File.Exists(Binary) && File.Exists(Path.Combine(Folder, "RDR2CoopPeer.exe"));
        leave.Enabled = create.Enabled = refresh.Enabled = invite.Enabled = join.Enabled = false;
        audio.Text = "";
        ShowState(login.Enabled ? "Sign in to load friends and invitations." :
            provider.Text + " is unavailable in this build. A configured platform SDK build is required.");
    }

    sealed class Entry
    {
        public string Name { get; set; }
        public string Id { get; set; }
    }

    void Selected(ComboBox list, string action)
    {
        if (!(list.SelectedItem is Entry e)) { ShowState("Select an entry first."); return; }
        if (list == invites) join.Enabled = create.Enabled = false;
        Command(action + e.Id);
    }

    void Command(string command)
    {
        try { platform.StandardInput.WriteLine(command); }
        catch (Exception) { Fail("Platform disconnected."); }
    }

    Process Launch(string bin, string args, bool isPlatform)
    {
        var child = new Process { StartInfo = new ProcessStartInfo(bin, args)
            { UseShellExecute=false, CreateNoWindow=true, RedirectStandardInput=true, RedirectStandardOutput=true,
              WorkingDirectory=Folder, StandardOutputEncoding=Encoding.UTF8 } };
        child.OutputDataReceived += (_, line) =>
        {
            try { BeginInvoke((Action)(() =>
            {
                if (isPlatform ? platform != child : peer != child) return;
                if (line.Data == null) { Fail("Connection ended. Check platform configuration and sign-in."); return; }
                if (isPlatform) PlatformLine(line.Data);
                else HandleLine(line.Data);
            })); }
            catch (InvalidOperationException) { }
        };
        try { child.Start(); child.BeginOutputReadLine(); return child; }
        catch { CloseChild(child); throw; }
    }

    void PlatformLine(string line)
    {
        var fields = line.Split(new[] { ' ' }, 3);
        if (fields[0] == "friend" || fields[0] == "incoming")
        {
            if (fields.Length != 3) return;
            var list = fields[0] == "friend" ? friends : invites;
            foreach (Entry item in list.Items) if (item.Id == fields[1]) return;
            list.Items.Add(new Entry { Id = fields[1], Name = fields[2] });
            if (list.SelectedIndex < 0) list.SelectedIndex = 0;
        }
        else if (line == "signed")
        {
            refresh.Enabled = create.Enabled = join.Enabled = true;
            ShowState("Signed in. Create a lobby or accept an invitation.");
            Command("refresh");
        }
        else if (line.StartsWith("error ", StringComparison.Ordinal)) Fail(line.Substring(6));
        else if (line.StartsWith("notice ", StringComparison.Ordinal)) ShowState(line.Substring(7));
        else if (fields.Length == 2 && (fields[0] == "host" || fields[0] == "guest"))
            Start(fields[0] == "host", fields[1]);
    }

    void ShowState(string text) { state.Text = text; }
    void Fail(string message) { Stop(); ShowState(message); }

    async void Start(bool host, string code)
    {
        if (session != null) return;
        try
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(code, @"\A[a-zA-Z0-9_-]{21}[AQgw]\z"))
            { Fail("Incompatible lobby."); return; }
            var path = connection.SettingsPath();
            string password;
            using (var hash = SHA256.Create())
                password = BitConverter.ToString(hash.ComputeHash(Encoding.ASCII.GetBytes("coop-game:" + code))).Replace("-", "").Substring(0,32);
            hosting = host;
            bool voice = true;
            session = PeerSession.Start(path, host, password);
            var current = session;
            connection.PeerPassword = password;

            ShowState("Connecting…");
            if (host)
            {
                server = BuiltInServer.Start(PeerSession.Port, password, false, "Friends", null,
                    out string why, voicePort: PeerSession.VoicePort, gameDirectory: AppContext.BaseDirectory, loopback: true);
                if (server == null) throw new IOException(why);
                for (int i=0; i<100 && server.VoiceState=="starting"; i++)
                {
                    await Task.Delay(100);
                    if (current != session) return;
                }
                voice = server.VoiceState == "serving";
                if (!voice) audio.Text = "Voice unavailable. Game connection still works.";
            }
            peer = Launch(Path.Combine(Folder, "RDR2CoopPeer.exe"), (host ? "host " : "guest ") + (voice ? "voice" : "silent"), false);
            peer.StandardInput.WriteLine(code);
            if (!host)
            {
                await Task.Delay(30000);
                if (current == session && count == 0) Fail("Connection timed out. Check signaling and TURN.");
            }
        }
        catch (Exception) { Fail("Could not start. Check the installation and local ports."); }
    }

    void HandleLine(string line)
    {
        switch (line)
        {
            case "ready":
                if (hosting) { invite.Enabled = true; ShowState("Lobby ready. Choose a friend to invite."); }
                break;
            case "direct": case "relayed": case "connected":
                count++;
                ShowState((line == "relayed" ? "Connected via relay" : "Connected") +
                    " · Start Story Mode" + (hosting ? " · " + count + "/3" : ""));
                break;
            case "disconnected":
                count = Math.Max(0, count - 1);
                if (!hosting) Fail("Disconnected.");
                else ShowState("Guest left. Connected guests: " + count);
                break;
            case "voice-error": audio.Text = "Voice unavailable. Game connection still works."; break;
            case "manual": Fail("Signaling unavailable. Check the room listener."); break;
            case "full": case "game-error": case "timeout": case "failed":
                if (hosting) ShowState("Guest connection failed.");
                else Fail("Could not connect. Check signaling and TURN.");
                break;
        }
    }

    static void CloseChild(Process child)
    {
        if (child == null) return;
        try { child.StandardInput.Close(); if (!child.WaitForExit(900)) child.Kill(); }
        catch (Exception) { }
        child.Dispose();
    }

    void Stop()
    {
        var old = platform;
        platform = null;
        CloseChild(old);
        old = peer;
        peer = null;
        CloseChild(old);
        server?.Dispose(); server = null;
        session?.Dispose(); session = null;
        count = 0;
        connection.PeerPassword = null;
        if (IsDisposed || Disposing) return;
        ResetControls();
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
