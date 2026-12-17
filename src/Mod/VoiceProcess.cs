using System;
using System.Diagnostics;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Threading;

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
        readonly Action<string> log;
        void Note(string code) => log?.Invoke("voice " + mode + " " + code);
        void Fail(string code)
        {
            problem = code.Split(' ')[0];
            Note("fault " + code);
        }
        readonly ConcurrentDictionary<byte, int?> players = new ConcurrentDictionary<byte, int?>();

        public bool? Speaking(byte id)
        {
            if (!players.TryGetValue(id, out int? last)) return null;
            return last.HasValue && unchecked(Environment.TickCount - last.Value) < 280;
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

        public VoiceProcess(string mode, string address, int port, string name, string secret, string gameDirectory, Action<string> log)
        {
            this.mode = mode;
            this.log = log;
            string path = Path.Combine(gameDirectory, "RDR2Coop", "Voice", "RDR2CoopVoice.exe");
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
}
