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

// No editable endpoints or credentials. Public hosting and the normal
// connection profiles are separate from this short-lived invitation.
sealed class PeerPage : FrontierPage
{
    readonly Button create = new FrontierButton { Text = "Create room", Accent = true };
    readonly Button join = new FrontierButton { Text = "Paste invite and join" };
    readonly Button copy = new FrontierButton { Text = "Copy invite" };
    readonly Button leave = new FrontierButton { Text = "Disconnect" };
    readonly Button send = new FrontierButton { Text = "Copy reply" };
    readonly Button manual = new FrontierButton { Text = "Have a reply?", AutoSize = true, Visible = false };
    readonly Button paste = new FrontierButton { Text = "Paste reply" };
    readonly Label state = new Label { AutoSize = true, MaximumSize = new Size(560, 0), Margin = new Padding(6,15,6,12) };
    readonly Label help = new Label { AutoSize = true, MaximumSize = new Size(560, 0) };
    readonly Label audio = new Label { AutoSize = true, MaximumSize = new Size(560, 0) };
    readonly ServerButtons initial, active, fallback;
    readonly Func<string> settings;
    readonly ConnectionPage connection;
    Process peer;
    BuiltInServer server;
    IDisposable session;
    string code, signal;
    bool hosting;
    int count;
    public bool Running => session != null;

    public PeerPage(ConnectionPage connection, Func<string> settings) : base("Play together")
    {
        this.settings = settings;
        this.connection = connection;
        HelpText = "Invite friends before starting Story Mode. Keep the launcher open.";
        var panel = ConnectionPage.CreateLayout();
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(20) };
        scroll.Controls.Add(panel);
        Controls.Add(scroll);
        ConnectionPage.AddWide(panel, new Label { Text = "Play with friends", AutoSize = true, Font = FrontierTheme.Heading });
        ConnectionPage.AddNote(panel, "Create a room and send the invite privately. Friends copy it and choose Paste invite and join.");
        initial = new ServerButtons(create, join);
        active = new ServerButtons(copy, leave);
        fallback = new ServerButtons(send, paste);
        ConnectionPage.AddWide(panel, initial);
        ConnectionPage.AddWide(panel, state);
        ConnectionPage.AddWide(panel, active);
        ConnectionPage.AddWide(panel, audio);
        ConnectionPage.AddWide(panel, manual);
        manual.Click += (_, __) => HandleLine("manual");
        ConnectionPage.AddWide(panel, help);
        ConnectionPage.AddWide(panel, fallback);
        ConnectionPage.AddNote(panel, "Only invite people you trust. Direct connections share your IP address with other players.");
        manual.Visible = active.Visible = fallback.Visible = false;
        create.Click += async (_, __) => await Start(true);
        join.Click += async (_, __) => await Start(false);
        copy.Click += (_, __) => Copy("R2-" + code);
        leave.Click += (_, __) => Stop();
        send.Click += (_, __) => Copy("R2-link-" + signal);
        paste.Click += (_, __) =>
        {
            try
            {
                string text = Clipboard.GetText().Trim();
                if (!text.StartsWith("R2-link-", StringComparison.Ordinal) || text.Length > 32776 ||
                    text.IndexOfAny(new[] { '\r', '\n' }) >= 0) { ShowState("Copy your friend's reply first."); return; }
                if (hosting) send.Enabled = false;
                peer.StandardInput.WriteLine(text.Substring(8));
                ShowState("Connecting…");
            }
            catch (Exception) { ShowState("Could not read the reply. Try again."); }
        };
        Disposed += (_, __) => Stop();
    }

    void Copy(string value)
    {
        try { Clipboard.SetText(value); ShowState("Copied. Send it privately to your friend."); }
        catch (Exception) { ShowState("Clipboard busy. Try again."); }
    }

    string currentStatus;
    public void UpdateLanguage()
    {
        if (currentStatus != null) state.Text = Words.Get(currentStatus);
        if (count > 0) state.Text = "● " + Words.Get("Connected") + " · " + Words.Get("Start Story Mode") + (hosting ? " · " + count + "/3" : "");
        if (help.Text.Length != 0) help.Text = Words.Get(hosting ? "Extra step: paste your friend's reply here, then send yours back." :
            "Extra step: send your reply to the host, then paste theirs here.");
    }
    void ShowState(string text) { currentStatus=text; state.Text=Words.Get(text); }

    async Task Start(bool host)
    {
        if (Running) return;
        if (connection.LocalRunning) { ShowState("Stop the local server first."); return; }
        try
        {
            var path = settings();
            if (path == null) { ShowState("Choose your game folder in Diagnostics."); return; }
            var bin = Path.Combine(AppContext.BaseDirectory, "RDR2Coop", "Peer", "RDR2CoopPeer.exe");
            if (!File.Exists(bin)) { ShowState("Install the complete player ZIP first."); return; }
            if (host)
            {
                byte[] key = new byte[16];
                using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(key);
                code = Convert.ToBase64String(key).TrimEnd('=').Replace('+','-').Replace('/','_');
            }
            else
            {
                string text = Clipboard.GetText().Trim();
                if (!System.Text.RegularExpressions.Regex.IsMatch(text, @"\AR2-[a-zA-Z0-9_-]{21}[AQgw]\z"))
                { ShowState("Copy a room invite first."); return; }
                code = text.Substring(3);
            }
            string password;
            using (var hash = SHA256.Create())
                password = BitConverter.ToString(hash.ComputeHash(Encoding.ASCII.GetBytes("coop-game:" + code))).Replace("-", "").Substring(0,32);
            hosting = host;
            bool voice = true;
            session = PeerSession.Start(path, host, password);
            var current = session;
            connection.PeerPassword = password;
            connection.Enabled = false;
            initial.Visible = false;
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
                if (!voice) audio.Text = Words.Get("Voice unavailable. Game connection still works.");
            }
            var child = new Process { StartInfo = new ProcessStartInfo(bin, (host ? "host " : "guest ") + (voice ? "voice" : "silent"))
                { UseShellExecute=false, CreateNoWindow=true, RedirectStandardInput=true, RedirectStandardOutput=true,
                  WorkingDirectory=Path.GetDirectoryName(bin), StandardOutputEncoding=Encoding.UTF8 } };
            peer = child;
            child.OutputDataReceived += (_, line) =>
            {
                try { BeginInvoke((Action)(() => { if (child == peer) HandleLine(line.Data); })); }
                catch (InvalidOperationException) { }
            };
            child.Start();
            child.BeginOutputReadLine();
            child.StandardInput.WriteLine(code);
            copy.Visible = host;
            send.Enabled = false;
            active.Visible = true;
            if (host) ShowState("Room created. Copy your invite.");
            else
            {
                await Task.Delay(15000);
                if (session == current && count == 0 && help.Text.Length == 0) HandleLine("manual");
            }
        }
        catch (Exception) { Stop(); ShowState("Could not start. Close other rooms and check the installation."); }
    }

    void HandleLine(string line)
    {
        if (line == null) { Stop(); ShowState("Disconnected"); return; }
        if (line.StartsWith("signal ", StringComparison.Ordinal))
        {
            signal = line.Substring(7);
            send.Enabled = true;
            if (hosting && help.Text.Length > 0) help.Text = Words.Get("Copy the reply and send it back to your friend.");
            return;
        }
        switch (line)
        {
            case "manual":
                if (!hosting && count > 0) break;
                manual.Visible = false;
                fallback.Visible = hosting || count == 0;
                help.Text = Words.Get(hosting ? "Extra step: paste your friend's reply here, then send yours back." :
                    "Extra step: send your reply to the host, then paste theirs here.");
                break;
            case "ready":
                if (hosting) { manual.Visible = true; ShowState("Room created. Copy your invite."); }
                break;
            case "direct": case "relayed": case "connected":
                count++;
                state.Text = "● " + Words.Get(line=="relayed" ? "Connected via relay" : "Connected") +
                    " · " + Words.Get("Start Story Mode") + (hosting ? " · " + count + "/3" : "");
                if (!hosting) { fallback.Visible = false; help.Text = ""; }
                else if (help.Text.Length > 0) { send.Enabled = false; UpdateLanguage(); }
                break;
            case "disconnected":
                count = Math.Max(0,count-1);
                if (!hosting) Stop();
                ShowState("Disconnected");
                break;
            case "voice-error": audio.Text = Words.Get("Voice unavailable. Game connection still works."); break;
            case "invalid": ShowState("Copy your friend's reply first."); break;
            case "full": ShowState("Room full"); break;
            case "game-error": case "timeout": case "failed":
                if (!hosting) Stop();
                ShowState("Could not connect. Try again or use a dedicated server.");
                break;
        }
    }

    void Stop()
    {
        var child = peer;
        peer = null;
        if (child != null)
        {
            try { child.StandardInput.Close(); if (!child.WaitForExit(700)) child.Kill(); }
            catch (Exception) { }
            child.Dispose();
        }
        server?.Dispose(); server = null;
        session?.Dispose(); session = null;
        code = signal = currentStatus = null;
        count = 0;
        if (IsDisposed || Disposing) return;
        connection.PeerPassword = null;
        connection.Enabled = settings() != null;
        initial.Visible = true;
        manual.Visible = active.Visible = fallback.Visible = false;
        state.Text = help.Text = audio.Text = "";
    }
}
