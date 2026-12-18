using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

// Only the destination is configurable. No user text enters the remote shell command.
static class RemoteRelay
{
    internal enum Action { Status, Start, Stop, Restart }
    internal enum Target { Relay, StandaloneVoice, ManagedVoice }
    const string Unit = "rdr2coop-relay.service";
    const string Status =
        "case $(systemctl show -p LoadState --value " + Unit + ") in not-found) exit 24;; '') exit 25;; esac; " +
        "case $(systemctl is-active " + Unit + ") in active) exit 20;; inactive) exit 21;; failed) exit 22;; " +
        "activating|deactivating|reloading|refreshing) exit 23;; *) exit 25;; esac";

    public static string ValidateHost(string host)
    {
        if (string.IsNullOrEmpty(host) || host.Length > 253 ||
            !Regex.IsMatch(host, @"\A[A-Za-z0-9][A-Za-z0-9.-]*\z") ||
            Uri.CheckHostName(host) == UriHostNameType.Unknown)
            throw new ArgumentException("Enter a VPS IPv4 address or DNS hostname.");
        return host;
    }

    public static string Arguments(string host, string user, string port, bool password, Action action, Target target = Target.Relay)
    {
        ValidateHost(host);
        if (string.IsNullOrEmpty(user) || !Regex.IsMatch(user, @"\A[a-zA-Z_][a-zA-Z0-9_.-]{0,63}\z"))
            throw new ArgumentException("Enter a Linux login name.");
        if (!int.TryParse(port, out int number) || number < 1 || number > 65535)
            throw new ArgumentException("SSH port must be between 1 and 65535.");

        string command;
        switch (action)
        {
            case Action.Status: command = ""; break;
            case Action.Start: command = "start"; break;
            case Action.Stop: command = "stop"; break;
            case Action.Restart: command = "restart"; break;
            default: throw new ArgumentOutOfRangeException(nameof(action));
        }
        string status = Status;
        if (target == Target.ManagedVoice)
        {
            const string helper = "/opt/rdr2coop/voice-control";
            string option = action == Action.Status ? "status" : action == Action.Start ? "on" :
                action == Action.Stop ? "off" : throw new ArgumentOutOfRangeException(nameof(action));
            string call = helper + " " + option;
            command = "test -x " + helper + " || exit 35; " + (action == Action.Status ? call : Privileged(call));
            status = "";
        }
        else
        {
            string unit = target == Target.StandaloneVoice ? "mumble-server.service" : Unit;
            status = status.Replace(Unit, unit);
            if (command.Length > 0)
                command = Privileged("systemctl " + command + " " + unit) + " || exit 26; ";
        }

        string auth = password ? "keyboard-interactive,password" : "publickey";
        return "-tt -F none -o StrictHostKeyChecking=ask -o ForwardAgent=no -o ClearAllForwardings=yes " +
            "-o ConnectTimeout=10 -o ServerAliveInterval=10 -o ServerAliveCountMax=2 -o PreferredAuthentications=" +
            auth + " -p " + number + " -l " + user + " " + host + " \"" + command + status + "\"";
    }

    static string Privileged(string command) =>
        "if [ $(id -u) = 0 ]; then " + command + "; else sudo " + command + "; fi";

    public static int Run(string arguments)
    {
        string system = Environment.Is64BitOperatingSystem && !Environment.Is64BitProcess ? "Sysnative" : "System32";
        string exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), system, "OpenSSH", "ssh.exe");
        if (!File.Exists(exe)) throw new FileNotFoundException("Install OpenSSH Client in Windows Optional Features.");
        // Windows opens a console for host-key, password, key passphrase and sudo prompts.
        using (var ssh = Process.Start(new ProcessStartInfo(exe, arguments) { UseShellExecute = true }))
        {
            ssh.WaitForExit();
            return ssh.ExitCode;
        }
    }

    public static string Describe(int code)
    {
        switch (code)
        {
            case 20: return "Up";
            case 21: return "Down — inactive";
            case 22: return "Down — failed. Check journalctl -u rdr2coop-relay.";
            case 23: return "Changing state. Check again shortly.";
            case 24: return "Service missing. Run server/setup-server.sh on the VPS.";
            case 25: return "Unknown — could not read systemd status.";
            case 26: return "Action failed. Check sudo access and the service log.";
            case 30: return "Managed voice enabled for relay startup. Use Test voice connection to verify.";
            case 31: return "Managed voice disabled.";
            case 32: return "Install mumble-server and openssl on the VPS first.";
            case 33: return "Standalone Mumble is running. Stop it before enabling managed voice.";
            case 34: return "Relay recovery failed. Check journalctl -u rdr2coop-relay.";
            case 35: return "Update the VPS with sudo ./setup-server.sh --update first.";
            case 255: return "SSH failed. Check address, port, host key and login.";
            default: return "Unknown — SSH closed or interrupted.";
        }
    }
}
