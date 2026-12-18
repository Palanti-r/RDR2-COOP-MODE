using System;
using System.Diagnostics;
using System.IO;

static partial class NetTests
{
    static void RemoteRelayControls()
    {
        string host = "game.example.org";
        string status = RemoteRelay.Arguments(host, "master", "2222", false, RemoteRelay.Action.Status);
        Check(status.Contains("StrictHostKeyChecking=ask") && status.Contains("PreferredAuthentications=publickey")
            && status.Contains("-p 2222 -l master game.example.org") && !status.Contains("sudo"), "read-only check");
        string restart = RemoteRelay.Arguments("192.0.2.1", "master", "22", true, RemoteRelay.Action.Restart);
        Check(restart.Contains("keyboard-interactive,password") && restart.Contains("sudo systemctl restart rdr2coop-relay.service"), "password prompt and fixed unit");
        foreach (string value in new[] { "-oProxyCommand=x", "a;echo", "x y", "x\n", "user@host", "a\"b", "" })
        {
            bool invalidHost = false, invalidUser = false;
            try { RemoteRelay.Arguments(value, "master", "22", true, RemoteRelay.Action.Status); }
            catch (ArgumentException) { invalidHost = true; }
            try { RemoteRelay.Arguments(host, value, "22", true, RemoteRelay.Action.Status); }
            catch (ArgumentException) { invalidUser = true; }
            Check(invalidHost && invalidUser, "reject malformed SSH destination");
        }
        foreach (string port in new[] { "0", "65536", "22 -v" })
        {
            bool invalid = false;
            try { RemoteRelay.Arguments(host, "master", port, true, RemoteRelay.Action.Status); }
            catch (ArgumentException) { invalid = true; }
            Check(invalid, "reject invalid SSH port");
        }
        Check(RemoteRelay.Describe(255).StartsWith("SSH failed") && RemoteRelay.Describe(21).StartsWith("Down"), "SSH failure distinct from down");
        string Voice(RemoteRelay.Target target, RemoteRelay.Action action) =>
            RemoteRelay.Arguments(host, "master", "22", false, action, target);
        var standalone = RemoteRelay.Target.StandaloneVoice;
        var managed = RemoteRelay.Target.ManagedVoice;
        string startVoice = Voice(standalone, RemoteRelay.Action.Start);
        Check(startVoice.Contains("sudo systemctl start mumble-server.service") && !startVoice.Contains("rdr2coop-relay"), "isolate standalone voice");
        Check(Voice(managed, RemoteRelay.Action.Start).Contains("sudo /opt/rdr2coop/voice-control on"), "managed voice on");
        Check(Voice(managed, RemoteRelay.Action.Stop).Contains("sudo /opt/rdr2coop/voice-control off"), "managed voice off");
        Check(!Voice(managed, RemoteRelay.Action.Status).Contains("sudo"), "read-only voice check");
        if (!File.Exists("/bin/sh")) return;
        Check(MockService(startVoice, "inactive") == 20, "start standalone voice");
        Check(MockService(Voice(standalone, RemoteRelay.Action.Stop), "active") == 21, "stop standalone voice");

        // Exercise the real remote shell fragment with no network or access to real executables.
        foreach (string state in new[] { "active", "inactive", "failed", "activating", "not-found", "error" })
        {
            int expected = state == "active" ? 20 : state == "inactive" ? 21 : state == "failed" ? 22 :
                state == "activating" ? 23 : state == "not-found" ? 24 : 25;
            Check(MockService(status, state) == expected, "status for " + state);
        }
        Check(MockService(restart, "inactive") == 20, "recheck after restart");
        Check(MockService(restart, "denied") == 26, "sudo refused");
        Check(MockService(RemoteRelay.Arguments(host, "a", "22", false, RemoteRelay.Action.Stop), "active") == 21, "stop");
        Check(MockService(RemoteRelay.Arguments(host, "a", "22", false, RemoteRelay.Action.Start), "inactive") == 20, "start");
    }

    static int MockService(string arguments, string state)
    {
        using (var sh = Process.Start(new ProcessStartInfo("/bin/sh") { UseShellExecute = false, RedirectStandardInput = true }))
        {
            using (var input = sh.StandardInput)
            {
                input.WriteLine("PATH=/nonexistent; state=" + state);
                input.WriteLine(@"id() { echo 1000; }
sudo() { [ ""$state"" != denied ] && ""$@""; }
systemctl() {
  case $1 in
    show) if [ ""$state"" = not-found ]; then echo not-found; else echo loaded; fi;;
    is-active) echo ""$state"";;
    start|restart) state=active;;
    stop) state=inactive;;
    *) return 1;;
  esac
}");
                input.WriteLine(arguments.Split('"')[1]);
            }
            sh.WaitForExit();
            return sh.ExitCode;
        }
    }
}
