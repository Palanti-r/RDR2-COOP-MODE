using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using RDR2Coop.Net;

sealed partial class ConnectionPage
{
    readonly CheckBox _joinVoice = new FrontierToggle { Text = "Join voice when connected", AutoSize = true, Checked = true };
    readonly CheckBox _follow = new FrontierToggle { Text = "Use game server for voice", AutoSize = true, Checked = true };
    readonly CheckBox _serveVoice = new FrontierToggle { Text = "Start Mumble when hosting on this PC", AutoSize = true, Checked = true };
    readonly TextBox _voiceAddress = new TextBox(), _voicePort = new TextBox { Text = "64738" };
    readonly TextBox _voicePassword = new TextBox { UseSystemPasswordChar = true };
    readonly Button _voiceTest = new FrontierButton { Text = "Test voice", AutoSize = true };
    int _revision;

    void AddVoice(TableLayoutPanel fields)
    {
        var voice = GroupLayout("Use the game server for voice unless you have a separate Mumble server.");
        AddRow(voice, "", _joinVoice);
        AddRow(voice, "", _follow);
        AddRow(voice, "", _serveVoice);
        AddRow(voice, "Custom IP or hostname", _voiceAddress);
        AddRow(voice, "Custom voice password", _voicePassword);
        AddRow(voice, "Voice port (TCP)", _voicePort);
        AddNote(voice, "For custom voice, use a hostname covered by the server's TLS certificate.");
        AddNote(voice, "The test briefly joins without a microphone. Start the server first. Hold T in game to speak.");
        AddWide(fields, Group("Voice chat", voice));
        void RefreshVoice()
        {
            _voiceAddress.Enabled = _voicePassword.Enabled = !_follow.Checked;
            _serveVoice.Enabled = Hosting && _follow.Checked && !LocalRunning;
            ResetChecks();
        }
        foreach (var box in new[] { _guestServer, _guestPort, _guestPassword, _hostPort, _hostPassword, _voicePort, _voiceAddress, _voicePassword })
            box.TextChanged += (_, __) => RefreshVoice();
        _follow.CheckedChanged += (_, __) => RefreshVoice();
        RoleChanged += (_, __) => RefreshVoice();
        _voiceTest.Click += async (_, __) => await TestVoice();
        RefreshVoice();
    }

    void LoadVoice(Ini ini)
    {
        _joinVoice.Checked = ini.Get("Voice", "Enabled", "Yes").Equals("Yes", StringComparison.OrdinalIgnoreCase);
        _follow.Checked = !ini.Get("Voice", "ServerMode", "Local").Equals("Remote", StringComparison.OrdinalIgnoreCase);
        _serveVoice.Checked = ini.Get("Voice", "HostVoice", "Yes").Equals("Yes", StringComparison.OrdinalIgnoreCase);
        _voiceAddress.Text = ini.Get("Voice", "ServerAddress", "");
        _voicePassword.Text = ini.Get("Voice", "Password", "");
        _voicePort.Text = ini.Get("Voice", "Port", "64738");
    }

    string VoicePort() => Port(string.IsNullOrWhiteSpace(_voicePort.Text) ? "64738" : _voicePort.Text, "Voice port");

    static string Address(string text)
    {
        string host = text.Trim();
        if (Uri.CheckHostName(host) == UriHostNameType.Unknown || host.Contains("\r") || host.Contains("\n"))
            throw new ArgumentException("Enter an IP address or DNS hostname without a port or room name.");
        return host;
    }

    public void ExportVoice(IDictionary<string, IDictionary<string, string>> sections)
    {
        sections["Voice"] = new Dictionary<string, string> {
            ["Enabled"] = _joinVoice.Checked ? "Yes" : "No",
            ["HostVoice"] = _serveVoice.Checked ? "Yes" : "No",
            ["ServerMode"] = _follow.Checked ? "Local" : "Remote",
            ["ServerAddress"] = _follow.Checked ? _voiceAddress.Text.Trim() : Address(_voiceAddress.Text),
            ["Password"] = _voicePassword.Text.Trim(),
            ["Port"] = VoicePort()
        };
    }

    async Task TestVoice()
    {
        if (!CanProbe()) return;
        int revision = _revision;
        Report("Checking…", "Mumble …", true);
        string message = "";
        _voiceTest.Enabled = false;
        _voiceTest.Text = "Testing voice…";
        try
        {
            bool follow = PeerPassword != null || _follow.Checked;
            string host = PeerPassword != null ? "127.0.0.1" : Address(follow ? (Hosting ? "127.0.0.1" : _guestServer.Text) : _voiceAddress.Text);
            string port = PeerPassword != null ? PeerSession.VoicePort.ToString() : VoicePort();
            string secret = _voicePassword.Text.Trim();
            if (follow)
            {
                string password = PeerPassword ?? (Hosting ? _hostPassword : _guestPassword).Text.Trim();
                if (password.Length == 0) throw new ArgumentException("Enter the game room password first.");
                secret = VoiceRoomKey.Derive(password, PeerPassword != null ? PeerSession.Port : int.Parse(Port((Hosting ? _hostPort : _guestPort).Text, "Game port")));
            }
            string target = host + ":" + port;
            int code = await Task.Run(() => Probe(follow, host, port, secret));
            if (IsDisposed || revision != _revision) return;
            Report(code == 0 ? "Reachable" : code == -1 ? "No response" : "Failed",
                "Mumble · TCP " + port + " · " + (code == 0 ? "OK" : "ERR " + code), true);
            string result = code == 0 ? "Mumble login successful." :
                code == 2 ? (follow ? "Verify the room password and game port." : "Check the TLS certificate and server name.") :
                code == 3 ? "Login rejected. Check the password and available slots." :
                code == 4 ? "Cannot connect. Check the host, firewall and TCP port." :
                code == -1 ? "Voice connection timed out." : "Mumble handshake failed. Check the server and voice helper version.";
            if (code != 0)
            {
                ActionError.Show(this, "Test voice", target + " — Mumble probe code " + code, hint: result);
                return;
            }
            message = target + " — " + result;
        }
        catch (Exception ex)
        {
            if (!IsDisposed && revision == _revision)
            {
                Report("Failed", "Mumble · " + ex.GetType().Name, true);
                ActionError.Show(this, "Test voice", "Voice test failed.", ex);
                return;
            }
        }
        finally
        {
            if (!IsDisposed) { _voiceTest.Text = "Test voice"; _voiceTest.Enabled = true; }
        }
        if (!IsDisposed && revision == _revision) MessageBox.Show(FindForm(), message, "Voice connection");
    }

    static int Probe(bool follow, string host, string port, string secret)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "RDR2Coop", "Voice", "RDR2CoopVoice.exe");
        if (!File.Exists(path)) throw new FileNotFoundException("Open the launcher from the full co-op package.");
        using (var child = Process.Start(new ProcessStartInfo(path, follow ? "probe-local" : "probe-remote") {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
            WorkingDirectory = Path.GetDirectoryName(path)
        }))
        {
            using (var input = child.StandardInput)
            {
                input.WriteLine(host);
                input.WriteLine(port);
                input.WriteLine("Probe");
                input.WriteLine(Convert.ToBase64String(Encoding.UTF8.GetBytes(secret)));
            }
            if (child.WaitForExit(8000)) return child.ExitCode;
            child.Kill();
            return -1;
        }
    }
}
