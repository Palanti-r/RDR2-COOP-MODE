using System.IO;
using System.Net;
using RDR2Coop.Mod;
using RDR2Coop.Net;

static partial class NetTests
{
    static void LauncherServer()
    {
        var relay = new Relay("pw", () => 0, null);
        var owner = new IPEndPoint(IPAddress.Loopback, 10100);
        var remote = new IPEndPoint(IPAddress.Parse("192.0.2.1"), 10101);
        var other = new IPEndPoint(IPAddress.Parse("192.0.2.2"), 10102);
        Join(relay, owner, "Owner", true);
        Join(relay, remote, "Guest");
        Join(relay, other, "Guest");
        var guests = relay.Guests();
        Check(guests.Length == 2 && relay.Moderate(1, true) == null, "protect local owner");
        var kick = relay.Moderate(guests[0].connection, false);
        Check(First(kick, PacketType.Reject, remote) != null && First(kick, PacketType.Roster, other) != null, "kick only target");
        Join(relay, remote, "Again");
        Check(relay.Moderate(guests[0].connection, true) == null, "stale selection cannot ban replacement");
        relay.Moderate(relay.Guests()[1].connection, true);
        var retry = new IPEndPoint(remote.Address, 10103);
        Check(First(relay.Handle(Protocol.Hello("Renamed", false), retry), PacketType.Reject, retry) != null, "ban survives port change");
        Check(relay.PlayerCount == 2 && Join(new Relay("pw", () => 0, null), retry, "New") != null, "ban expires with session");
        string path = Path.GetTempFileName();
        try
        {
            var profile = ConnectionProfiles.Load(Ini.Parse("[Coop]\nServer=example.org\nPassword=guest\nPort=27777\n"));
            profile.Hosting = profile.LauncherHost = true;
            profile.HostPassword = "test-host";
            Ini.SetSections(path, profile.ToSections());
            var ini = Ini.Load(path);
            Check(ini.Get("Coop", "RunServer", "") == "No", "no second game listener");
            Check(ini.Get("Coop", "Server", "") == "127.0.0.1", "game joins loopback");
            profile = ConnectionProfiles.Load(ini);
            Check(profile.Hosting && profile.LauncherHost && profile.HostPassword == "test-host", "launcher restored");
            profile.LauncherHost = false;
            Check(profile.ToSections()["Coop"]["RunServer"] == "Yes", "in-game host unchanged");
            profile.Hosting = false;
            var guest = profile.ToSections()["Coop"];
            Check(guest["Server"] == "example.org" && guest["Port"] == "27777" && guest["Password"] == "guest", "guest restored");
        }
        finally { File.Delete(path); }

        Check(BuiltInServer.Start(0, "", false, "local", null, out _) == null, "password required");
        int port;
        using (var server = BuiltInServer.Start(0, "test-host", false, "local", null, out string why))
        {
            Check(server != null, why);
            port = server.Port;
            var reply = RoomProbe.Check(new IPEndPoint(IPAddress.Loopback, port), 3000);
            Check(reply.Name == "local" && reply.HasPassword && reply.Players == 0, "live relay status");
        }
        using (var restarted = BuiltInServer.Start(port, "test-host", false, "local", null, out _))
            Check(restarted != null, "port released after stop");
    }
}
