using System.IO;
using System.Net;
using RDR2Coop.Mod;
using RDR2Coop.Net;

static partial class NetTests
{
    static void LauncherServer()
    {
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
