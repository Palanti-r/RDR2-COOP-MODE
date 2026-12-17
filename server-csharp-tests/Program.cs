using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using RDR2Coop.Net;
using RDR2Coop.Server;

static class Program
{
    static void Check(bool ok, string why) { if (!ok) throw new Exception(why); }

    static void Invalid(params string[] args)
    {
        try { ServerConfig.Parse(args); }
        catch (ArgumentException) { return; }
        throw new Exception("Invalid arguments accepted.");
    }

    static void Configuration(string directory)
    {
        Check(!ServerConfig.Parse(new[] { "--password", "test" }).Mumble, "voice opt-in");
        var managed = ServerConfig.Parse(new[] { "--password", "test", "--mumble" });
        Check(managed.Mumble && managed.MumblePort == 64738, "managed voice");
        Invalid("--password", "test", "--mumble-port", "1");
        Invalid("--password", "test", "--mumble", "--mumble-port", "27460");
        Invalid("--password", "test", "--mumble", "--mumble-port", "65536");
        var limits = ServerConfig.Parse(new[] { "--password", "test", "--max-login-attempts", "3",
            "--login-window", "60", "--login-ban-duration", "120" }).LoginLimits;
        Check(limits.Attempts == 3 && limits.Window == 60 && limits.Ban == 120, "custom limits");
        Invalid("--password", "test", "--max-login-attempts", "0");
        Invalid("--password", "test", "--login-window", "86401");
        Invalid("--password", "test", "--login-ban-duration", "bad");
        string passwordFile = Path.Combine(directory, "password.txt");
        File.WriteAllText(passwordFile, "  test-password\n");
        var c = ServerConfig.Parse(new[] { "--password-file", passwordFile, "--bind", "127.0.0.1",
            "--port", "28000", "--public", "--list-server", "https://example.invalid", "--name", "Test room" });
        Check(c.Password == "test-password" && c.Bind.Equals(IPAddress.Loopback) && c.Port == 28000
            && c.Public && c.Name == "Test room", "CLI settings mismatch.");
        Check(ServerConfig.Parse(new[] { "--password", "test" }).Port == 27460, "Default port mismatch.");
        Invalid(); Invalid("--password", ""); Invalid("--password", "x", "--password-file", passwordFile);
        Invalid("--password", "x", "--port", "65536"); Invalid("--password", "x", "--bind", "::1");
        Invalid("--password", "x", "--public", "--list-server", "file:///tmp/test");
        Invalid("--password", "x", "--port"); Invalid("--password", "x", "--unknown", "y");
    }

    static void Status(string directory)
    {
        string path = Path.Combine(directory, "room.json");
        var now = DateTimeOffset.FromUnixTimeSeconds(1000);
        StatusWriter.Write(path, Array.Empty<string>(), now, now);
        using (var doc = JsonDocument.Parse(File.ReadAllText(path)))
        {
            var j = doc.RootElement;
            Check(j.GetProperty("players").GetInt32() == 0 && j.GetProperty("names").GetArrayLength() == 0
                && j.GetProperty("empty_since").GetDouble() == 1000 && j.GetProperty("updated").GetDouble() == 1000,
                "Empty status mismatch.");
        }
        StatusWriter.Write(path, new[] { "Alice", "Bob" }, null, now.AddSeconds(5));
        using var joined = JsonDocument.Parse(File.ReadAllText(path));
        Check(joined.RootElement.GetProperty("players").GetInt32() == 2
            && joined.RootElement.GetProperty("names")[0].GetString() == "Alice"
            && joined.RootElement.GetProperty("empty_since").ValueKind == JsonValueKind.Null
            && joined.RootElement.GetProperty("updated").GetDouble() == 1005, "Occupied status mismatch.");
        Check(!Directory.EnumerateFiles(directory, "*.tmp").Any(), "Leaked temporary status file.");
    }

    sealed class Capture : HttpMessageHandler
    {
        public string Path, Body, Agent;
        public HttpStatusCode Code = HttpStatusCode.OK;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken token)
        {
            Check(req.Method == HttpMethod.Post, "Expected POST.");
            Path = req.RequestUri.AbsolutePath;
            Body = await req.Content.ReadAsStringAsync(token);
            Agent = req.Headers.UserAgent.ToString();
            return new HttpResponseMessage(Code) { Content = new StringContent("{}") };
        }
    }

    static async Task Registry()
    {
        var capture = new Capture();
        using var registry = new RoomRegistry("https://example.invalid/", capture);
        await registry.Announce("Test", 27460, 2, CancellationToken.None);
        Check(capture.Path == "/v1/announce" && capture.Agent == "rdr2coop-relay/" + Protocol.Version, "Registry endpoint/agent.");
        using (var doc = JsonDocument.Parse(capture.Body))
        {
            var j = doc.RootElement;
            Check(j.GetProperty("name").GetString() == "Test" && j.GetProperty("port").GetInt32() == 27460
                && j.GetProperty("players").GetInt32() == 2 && j.GetProperty("max").GetInt32() == 4
                && j.GetProperty("version").GetInt32() == Protocol.Version && j.GetProperty("hasPassword").GetBoolean()
                && !j.TryGetProperty("password", out _), "Registry payload.");
        }
        await registry.Remove(27460, CancellationToken.None);
        Check(capture.Path == "/v1/remove", "Remove endpoint.");
        using (var doc = JsonDocument.Parse(capture.Body))
            Check(doc.RootElement.GetProperty("port").GetInt32() == 27460, "Remove payload.");
        capture.Code = HttpStatusCode.BadRequest;
        try { await registry.Announce("Test", 27460, 0, CancellationToken.None); }
        catch (HttpRequestException) { return; }
        throw new Exception("Registry rejection ignored.");
    }

    static void Snapshot()
    {
        using var host = new RelayHost(0, "test", _ => { }, "Test", bindAddress: IPAddress.Loopback);
        var initial = host.Snapshot();
        Check(initial.names.Length == 0 && initial.emptySince.HasValue, "Initial room not empty.");
        using var udp = new UdpClient(AddressFamily.InterNetwork);
        udp.Connect(IPAddress.Loopback, host.Port);
        udp.Client.ReceiveTimeout = 3000;
        var endpoint = new IPEndPoint(IPAddress.Any, 0);
        var query = new byte[Relay.QuerySize];
        Encoding.ASCII.GetBytes("RDCQ").CopyTo(query, 0);
        udp.Send(query, query.Length);
        byte[] answer = udp.Receive(ref endpoint);
        Check(Encoding.ASCII.GetString(answer, 0, 4) == "RDCA" && BitConverter.ToInt32(answer, 4) == Protocol.Version
            && answer[8] == 0 && answer[9] == 4 && answer[^1] == 1, "LAN discovery response.");
        byte[] hello = Protocol.Hello("Alice", true);
        udp.Send(hello, hello.Length);
        byte[] challenge = udp.Receive(ref endpoint);
        Check(challenge.Length == 23 && challenge[4] == (byte)PacketType.Challenge, "Challenge.");
        byte[] auth = Protocol.Auth(challenge.Skip(7).ToArray(), "test");
        udp.Send(auth, auth.Length);
        byte[] welcome = udp.Receive(ref endpoint);
        Check(welcome.Length == 13 && welcome[4] == (byte)PacketType.Welcome && welcome[11] == 1 && welcome[12] == 1, "Welcome.");
        var joined = host.Snapshot();
        Check(joined.names.SequenceEqual(new[] { "Alice" }) && !joined.emptySince.HasValue && host.PlayerCount == 1, "Occupied snapshot.");
        byte[] bye = { (byte)'R', (byte)'D', (byte)'C', (byte)'O', (byte)PacketType.Bye, 1, 0 };
        udp.Send(bye, bye.Length);
        Check(SpinWait.SpinUntil(() => host.PlayerCount == 0, 3000), "Bye not processed.");
        var empty = host.Snapshot();
        Check(empty.names.Length == 0 && empty.emptySince.HasValue && empty.emptySince >= initial.emptySince, "Empty snapshot after departure.");
    }

    static async Task<int> Main()
    {
        string directory = Path.Combine(Path.GetTempPath(), "coop-server-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            Configuration(directory); Console.WriteLine("PASS CLI validation");
            Status(directory); Console.WriteLine("PASS status file");
            await Registry(); Console.WriteLine("PASS registry HTTP contract");
            Snapshot(); Console.WriteLine("PASS UDP handshake, LAN discovery and snapshot");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        finally { Directory.Delete(directory, recursive: true); }
    }
}
