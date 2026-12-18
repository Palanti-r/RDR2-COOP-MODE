using System;
using System.Diagnostics;
using System.Collections.Concurrent;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using RDR2.Native;
using RDR2Coop.Net;

namespace RDR2Coop.Mod
{
    sealed class VoiceProcess : IDisposable
    {
        volatile bool stopping;
        volatile int lastHeld;
        volatile bool held;
        volatile string state = "starting";
        public string State => state;
        readonly string mode;
        volatile string problem;
        public string Problem => problem;
        void Note(string code) => CoopScript.Log("voice " + mode + " " + code);
        void Fail(string code)
        {
            problem = code.Split(' ')[0];
            Note("fault " + code);
        }
        readonly ConcurrentDictionary<byte, int?> players = new ConcurrentDictionary<byte, int?>();

        public bool? Speaking(byte id)
        {
            if (!players.TryGetValue(id, out int? last)) return null;
            return last.HasValue && unchecked((uint)(Environment.TickCount - last.Value)) < 400u;
        }

        void ReadStatus(string line)
        {
            if (line == null || stopping || line.Length > 96) return;
            if (line.StartsWith("fault ", StringComparison.Ordinal)) { Fail(line.Substring(6)); return; }
            if (line.StartsWith("checkpoint ", StringComparison.Ordinal)) { Note(line); return; }
            if (line == "starting") { state = line; return; }
            if (line == "serving") Note("serving");
            if (line == "muted" || line == "talking" || line == "serving") problem = null;
            if (line == "offline") players.Clear();
            if (line == "listen_only" || line == "serving" || line == "talking" || line == "muted" || line == "offline")
            {
                state = line;
                return;
            }
            int space = line.IndexOf(' ');
            if (space < 0 || !byte.TryParse(line.Substring(space + 1), out byte id)) return;
            switch (line.Substring(0, space))
            {
                case "joined": players[id] = null; break;
                case "speaking": players[id] = Environment.TickCount; break;
                case "left": players.TryRemove(id, out _); break;
            }
        }

        public VoiceProcess(string mode, string address, int port, string name, string secret)
        {
            this.mode = mode;
            string path = Path.Combine(ScriptMemory.GameDir(), "RDR2Coop", "Voice", "RDR2CoopVoice.exe");
            var worker = new Thread(() =>
            {
                try
                {
                    Note("launch port=" + port);
                    if (port < 1 || port > 65535) { Fail("port"); return; }
                    if (string.IsNullOrWhiteSpace(address)) { Fail("address"); return; }
                    if (!File.Exists(path)) { Fail("missing_helper"); return; }
                    if (mode != "remote" && string.IsNullOrEmpty(secret)) { Fail("room_password"); return; }
                    using (var process = new Process())
                    {
                        process.StartInfo = new ProcessStartInfo(path, mode)
                        {
                            UseShellExecute = false, CreateNoWindow = true,
                            WorkingDirectory = Path.GetDirectoryName(path),
                            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
                        };
                        process.OutputDataReceived += (_, line) => ReadStatus(line.Data);
                        process.ErrorDataReceived += (_, line) => { };
                        if (stopping) return;
                        if (!process.Start()) { Fail("launch"); return; }
                        Note("helper_started");
                        process.BeginOutputReadLine();
                        process.BeginErrorReadLine();
                        using (var input = process.StandardInput)
                        {
                            input.WriteLine(address);
                            input.WriteLine(port);
                            input.WriteLine(name);
                            input.WriteLine(Convert.ToBase64String(Encoding.UTF8.GetBytes(secret)));
                            input.Flush();
                            bool previous = false;
                            while (!stopping && !process.HasExited)
                            {
                                bool talk = held && unchecked(Environment.TickCount - lastHeld) < 200;
                                if (talk || previous) input.WriteLine(talk ? "talk" : "mute");
                                previous = talk;
                                Thread.Sleep(35);
                            }
                        }
                        if (!stopping)
                        {
                            process.WaitForExit(); // drain final diagnostic and status lines
                            Note("helper_exit code=" + process.ExitCode);
                            if (problem == null) Fail("helper_exit");
                        }
                    }
                }
                catch (Exception ex) { if (!stopping) Fail("helper " + ex.GetType().Name); }
                finally { players.Clear(); state = "offline"; }
            }) { IsBackground = true, Name = "RDR2Coop.Voice" };
            worker.Start();
        }

        public void Hold(bool down)
        {
            if (down) lastHeld = Environment.TickCount;
            held = down;
        }

        public void Dispose() { stopping = true; }
    }

    sealed class VoiceChat
    {
        readonly string iniPath, remoteAddress, remotePassword;
        readonly bool remote, hostVoice;
        readonly int port;
        readonly uint gameId;
        VoiceProcess client;
        bool enabled, waitForRelease = true;
        byte myId;
        string address, secret, name;
        public readonly Keys Key;
        public string Label
        {
            get
            {
                if (!enabled) return "Voice chat: OFF";
                if (client == null) return "Voice chat: Waiting for game";
                if (client.State == "listen_only") return "Voice chat: Listen only";
                if (client.State == "starting") return "Voice chat: Connecting";
                if (client.State == "offline") return "Voice chat: Offline" + (client.Problem == null ? "" : " (" + client.Problem + ")");
                return "Voice chat: ON";
            }
        }
        public string Help => "Enter to join or leave voice. Hold " + Key + " to speak to everyone in the room. Text chat stays separate.";

        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint id);

        public VoiceChat(Ini ini, string path, Keys key)
        {
            iniPath = path;
            Key = key;
            using (var process = Process.GetCurrentProcess()) gameId = (uint)process.Id;
            enabled = ini.Get("Voice", "Enabled", "Yes").Equals("Yes", StringComparison.OrdinalIgnoreCase);
            hostVoice = ini.Get("Voice", "HostVoice", "Yes").Equals("Yes", StringComparison.OrdinalIgnoreCase);
            remote = ini.Get("Voice", "ServerMode", "Local").Equals("Remote", StringComparison.OrdinalIgnoreCase);
            remoteAddress = ini.Get("Voice", "ServerAddress", "").Trim();
            remotePassword = ini.Get("Voice", "Password", "");
            port = ini.Get("Voice", "Port", 64738);
        }

        public int HostPort => !remote && hostVoice && port > 0 && port <= 65535 ? port : 0;

        public VoiceProcess Host(string password, int gamePort) =>
            HostPort == 0 ? null : new VoiceProcess("host", "0.0.0.0", port, "Host", VoiceRoomKey.Derive(password, gamePort));

        public void Join(string server, int gamePort, string password, byte id)
        {
            Leave();
            address = remote ? remoteAddress : server;
            secret = remote ? remotePassword : VoiceRoomKey.Derive(password, gamePort);
            myId = id;
            name = "Player-" + id;
            if (enabled) Start();
            else CoopScript.Log("voice disabled");
        }

        void Start()
        {
            if (address != null) client = new VoiceProcess(remote ? "remote" : "local", address, port, name, secret);
        }

        public void Leave()
        {
            client?.Dispose();
            client = null;
            waitForRelease = true;
            secret = address = null;
        }

        public void Toggle()
        {
            enabled = !enabled;
            CoopScript.Log(enabled ? "voice enabled" : "voice disabled");
            if (enabled) Start();
            else { client?.Dispose(); client = null; }
            try
            {
                Ini.Set(iniPath, "Voice", new System.Collections.Generic.Dictionary<string, string> {
                    { "Enabled", enabled ? "Yes" : "No" }
                });
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                CoopScript.Log("voice setting save failed: " + ex.Message);
            }
        }

        public void Tick(bool menu, System.Collections.Generic.List<RosterEntry> roster)
        {
            string state = client?.State;
            bool connected = state == "muted" || state == "talking" || state == "listen_only";
            bool down = Key != Keys.None && GetAsyncKeyState((int)Key) < 0;
            if (!down) waitForRelease = false;
            if (!connected || menu || Chat.Typing || HUD.IS_PAUSE_MENU_ACTIVE()) waitForRelease = true;
            if (down && !waitForRelease)
            {
                GetWindowThreadProcessId(GetForegroundWindow(), out uint foreground);
                if (foreground != gameId || MISC.UPDATE_ONSCREEN_KEYBOARD() == 0) waitForRelease = true;
            }
            bool held = down && !waitForRelease;
            client?.Hold(held);
            if (!menu && !HUD.IS_PAUSE_MENU_ACTIVE() && !HUD.IS_HUD_HIDDEN()
                && CAM.IS_SCREEN_FADED_IN() && !MissionProbe.InMissionScene && !Cutscenes.Playing)
            {
                DrawLocalBadge(state, held, enabled);
                if (connected && roster != null) DrawSpeakers(roster);
            }
        }

        // Use the room roster even when a distant player's model isn't streamed.
        void DrawSpeakers(System.Collections.Generic.List<RosterEntry> roster)
        {
            float x = 1280f - 248f * (16f / 9f) / Ui.Aspect();
            float y = 632f;
            foreach (var player in roster)
            {
                if (player.Id == myId || client.Speaking(player.Id) != true) continue;
                string label = (player.Name ?? "").Replace("~", "").Trim();
                if (label.Length == 0) label = "Player " + player.Id;
                if (label.Length > 16) label = label.Substring(0, 15) + "…";
                DrawMic(x, y, 22f, true, true);
                Ui.TextAt(label, x + 32, y + 2, 0.27f, Color.FromArgb(255, 247, 232, 199), Ui.TitleFont);
                y -= 30f;
            }
        }

        // Bottom-right HUD, with no background panel. Keep a safe margin and
        // preserve the microphone proportions on non-16:9 displays.
        static void DrawLocalBadge(string state, bool held, bool enabled)
        {
            bool live = held && state == "talking";
            bool connected = state == "muted" || state == "talking" || state == "listen_only";
            string label = live ? "LIVE" : state == "listen_only" ? "NO MIC" : connected ? "MUTED" : state == "starting" ? "CONNECTING" : enabled ? "OFFLINE" : "OFF";
            const float height = 32f, width = 126f, bottomMargin = 24f;
            const float top = 720f - bottomMargin - height;
            float scaleX = (16f / 9f) / Ui.Aspect();
            float left = 1280f - (24f + width) * scaleX;
            var ivory = Color.FromArgb(255, 247, 232, 199);
            var red = Color.FromArgb(255, 193, 42, 32);
            var pen = live ? red : ivory;
            void Box(float x, float y, float w, float h, Color c) =>
                Ui.Box(left + x * scaleX, top + y, w * scaleX, h, c);

            // Capsule, cradle and stand, drawn without an external texture.
            Box(18, 8, 6, 12, pen);
            Box(17, 10, 8, 7, pen);
            Box(14, 15, 2, 6, pen); Box(26, 15, 2, 6, pen);
            Box(16, 20, 10, 2, pen); Box(20, 22, 2, 3, pen);
            Box(17, 25, 8, 1, pen);
            if (!live)
                for (int step = 0; step < 8; step++) Box(11 + step * 2, 23 - step * 2, 3, 3, red);
            Ui.TextAt(label, left + 46 * scaleX, top + 8, 0.27f, live ? red : ivory, Ui.TitleFont);
        }

        public void DrawPlayer(byte id, float x, float y, float size)
        {
            string state = client?.State;
            if (state != "muted" && state != "talking" && state != "listen_only") return;
            bool? live = id == myId ? state == "talking" : client.Speaking(id);
            if (live.HasValue) DrawMic(x, y, size, live.Value, true);
        }

        static void DrawMic(float x, float y, float size, bool live, bool connected)
        {
            float scale = size / 30f;
            void Box(float left, float top, float width, float height, Color color) =>
                Ui.Box(x + left * scale, y + top * scale, width * scale, height * scale, color);
            var ink = Color.FromArgb(215, 22, 18, 14);
            var ivory = Color.FromArgb(255, 247, 232, 199);
            var red = Color.FromArgb(255, 193, 42, 32);
            var pen = live ? ivory : Color.FromArgb(255, 188, 177, 154);
            var paper = live ? red : ink;
            if (!Ui.Sprite("pausemenu_textures", "menu_ink_large1", x - 7 * scale, y - 6 * scale, 44 * scale, 42 * scale, paper))
                Box(0, 0, 30, 30, paper);
            Box(12, 5, 6, 12, pen);
            Box(11, 7, 8, 8, pen);
            Box(8, 12, 2, 6, pen);
            Box(20, 12, 2, 6, pen);
            Box(10, 18, 10, 2, pen);
            Box(14, 20, 2, 4, pen);
            Box(11, 24, 8, 2, pen);
            if (!live)
                for (int step = 0; step < 10; step++) Box(4 + 2 * step, 22 - 2 * step, 4, 3, red);
            if (!connected) Box(5, 30, 20, 2, red);
        }
    }
}
