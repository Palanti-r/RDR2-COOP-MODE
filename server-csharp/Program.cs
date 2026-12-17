using System;
using System.IO;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using RDR2Coop.Net;

namespace RDR2Coop.Server;

static class Program
{
    static void Log(string message) => Console.Error.WriteLine(DateTimeOffset.Now.ToString("HH:mm:ss") + " " + message);
    static void RunVoice(ServerConfig config, CancellationToken stop)
    {
        try
        {
            var room = new CoopVoice.Room(config.Bind.ToString(), config.MumblePort,
                VoiceRoomKey.Derive(config.Password, config.Port), false);
            Log($"Starting Mumble on tcp/{room.Port}");
            room.Host("mumble-server" + (OperatingSystem.IsWindows() ? ".exe" : ""), stop.WaitHandle);
        }
        catch (Exception ex) { Log($"Mumble unavailable ({ex.Message}). Game relay still running."); }
    }

    static async Task<int> Main(string[] args)
    {
        if (args.Length == 1 && (args[0] == "--help" || args[0] == "-h"))
        {
            Console.WriteLine("RDR2Coop.Server --password-file FILE [--port 27460] [--max-login-attempts 10] [--login-window 300] [--login-ban-duration 900] [--bind 0.0.0.0] [--name NAME] [--public --list-server URL] [--status-file FILE] [--mumble [--mumble-port 64738]]");
            Console.WriteLine("Alternatively use --password PASSWORD (local testing only).");
            return 0;
        }
        ServerConfig config;
        try { config = ServerConfig.Parse(args); }
        catch (Exception ex) when (ex is ArgumentException || ex is IOException || ex is UnauthorizedAccessException)
        { Log(ex.Message); return 2; }

        using var stop = new CancellationTokenSource();
        ConsoleCancelEventHandler handler = (_, e) => { e.Cancel = true; stop.Cancel(); };
        Console.CancelKeyPress += handler;
        using var term = OperatingSystem.IsWindows() ? null : PosixSignalRegistration.Create(PosixSignal.SIGTERM, ctx =>
        { ctx.Cancel = true; stop.Cancel(); });
        try
        {
            using var host = new RelayHost(config.Port, config.Password, Log, config.Name, bindAddress: config.Bind, loginLimits: config.LoginLimits);
            Console.WriteLine($"relay on udp/{host.Port}, protocol {Protocol.Version}");
            using var registry = config.Public ? new RoomRegistry(config.ListServer) : null;
            Task voice = config.Mumble ? Task.Run(() => RunVoice(config, stop.Token)) : Task.CompletedTask;
            Task listing = registry?.KeepListed(config, host, stop.Token, Log) ?? Task.CompletedTask;
            Task status = config.StatusFile == null ? Task.CompletedTask : StatusWriter.Run(config.StatusFile, host, stop.Token, Log);
            try { await Task.Delay(Timeout.Infinite, stop.Token); }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
            finally
            {
                stop.Cancel();
                try { await Task.WhenAll(listing, status, voice); }
                finally
                {
                    if (registry != null)
                    {
                        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                        try { await registry.Remove(host.Port, timeout.Token); }
                        catch (Exception ex) { Log("remove online room: " + ex.Message); }
                    }
                }
            }
            return 0;
        }
        catch (Exception ex) when (ex is SocketException || ex is IOException || ex is ArgumentException)
        { Log(ex.Message); return 1; }
        finally { Console.CancelKeyPress -= handler; }
    }
}
