using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;

namespace RDR2Coop.Server;

public sealed class ServerConfig
{
    public const string DefaultRegistry = "https://rdr2coop-rooms.beese.workers.dev";
    public RDR2Coop.Net.LoginLimits LoginLimits { get; private set; }
    public int Port { get; private set; } = 27460;
    public IPAddress Bind { get; private set; } = IPAddress.Any;
    public string Name { get; private set; } = "RDR2 Co-op server";
    public string Password { get; private set; }
    public bool Mumble { get; private set; }
    public int MumblePort { get; private set; } = 64738;
    public bool Public { get; private set; }
    public string ListServer { get; private set; } = DefaultRegistry;
    public string StatusFile { get; private set; }

    public static ServerConfig Parse(string[] args)
    {
        var c = new ServerConfig();
        int attempts = 10, window = 300, ban = 900;
        string passwordFile = null;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < args.Length; i++)
        {
            string key = args[i];
            if (!seen.Add(key)) throw new ArgumentException("Repeated option: " + key);
            if (key == "--mumble") { c.Mumble = true; continue; }
            if (key == "--public") { c.Public = true; continue; }
            if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException("Missing value for " + key);
            string value = args[++i];
            switch (key)
            {
                case "--max-login-attempts":
                case "--login-window":
                case "--login-ban-duration":
                    if (!int.TryParse(value, out int number)) throw new ArgumentException("Expected integer for " + key);
                    if (key == "--max-login-attempts") attempts = number;
                    else if (key == "--login-window") window = number;
                    else ban = number;
                    break;
                case "--mumble-port":
                    if (!int.TryParse(value, out int voicePort) || voicePort < 1 || voicePort > 65535)
                        throw new ArgumentException("Voice port must be 1..65535.");
                    c.MumblePort = voicePort; break;
                case "--port":
                    if (!int.TryParse(value, out int port) || port < 1 || port > 65535)
                        throw new ArgumentException("Port must be 1..65535.");
                    c.Port = port; break;
                case "--bind":
                    if (!IPAddress.TryParse(value, out var address) || address.AddressFamily != AddressFamily.InterNetwork)
                        throw new ArgumentException("--bind requires an IPv4 address.");
                    c.Bind = address; break;
                case "--name": c.Name = value; break;
                case "--password": c.Password = value; break;
                case "--password-file": passwordFile = value; break;
                case "--list-server": c.ListServer = value; break;
                case "--status-file": c.StatusFile = value; break;
                default: throw new ArgumentException("Unknown option: " + key);
            }
        }
        if (seen.Contains("--password") == seen.Contains("--password-file"))
            throw new ArgumentException("Provide exactly one of --password or --password-file.");
        if (!c.Mumble && seen.Contains("--mumble-port"))
            throw new ArgumentException("--mumble-port requires --mumble.");
        if (c.Mumble && c.Port == c.MumblePort)
            throw new ArgumentException("Use separate voice and game ports.");
        if (passwordFile != null) c.Password = File.ReadAllText(passwordFile).Trim();
        if (string.IsNullOrEmpty(c.Password)) throw new ArgumentException("Empty password.");
        if (string.IsNullOrWhiteSpace(c.Name)) c.Name = "RDR2 Co-op server";
        if (c.Public && (!Uri.TryCreate(c.ListServer, UriKind.Absolute, out var uri)
            || (uri.Scheme != "https" && uri.Scheme != "http")
            || string.IsNullOrEmpty(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment)))
            throw new ArgumentException("--public requires an HTTP(S) --list-server base URL.");
        if (c.StatusFile != null && string.IsNullOrWhiteSpace(c.StatusFile))
            throw new ArgumentException("Empty status-file path.");
        c.LoginLimits = new RDR2Coop.Net.LoginLimits(attempts, window, ban);
        return c;
    }
}
