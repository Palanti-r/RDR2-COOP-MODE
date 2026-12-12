using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CoopVoice
{
    static class Program
    {
        static readonly ManualResetEvent Stop = new ManualResetEvent(false);
        static volatile int lastTalk;
        static volatile bool pressed;
        static bool MayTalk() => pressed && unchecked(Environment.TickCount - lastTalk) < 300;

        static void Controls()
        {
            try
            {
                string command;
                while ((command = Console.ReadLine()) != null)
                {
                    if (command == "talk") lastTalk = Environment.TickCount;
                    pressed = command == "talk";
                }
            }
            finally
            {
                pressed = false;
                Stop.Set();
            }
        }

        static void Join(Room room, string name)
        {
            using var connection = new Mumble();
            connection.PlayerActivity += (id, activity) => Console.WriteLine(activity + " " + id);
            connection.Connect(room, name);
            using var sound = new Sound(connection);
            using var ready = new ManualResetEvent(false);
            var receive = Task.Run(() => connection.Receive(() => ready.Set(), sound.Play));
            try
            {
                while (!receive.IsCompleted && !ready.WaitOne(50)) { }
                if (receive.IsCompleted) return;
                sound.Listen();
                Console.WriteLine("muted");
                int lastPing = Environment.TickCount;
                while (!receive.IsCompleted && !Stop.WaitOne(15))
                {
                    sound.Talk(MayTalk(), MayTalk);
                    if (unchecked(Environment.TickCount - lastPing) < 4000) continue;
                    connection.Ping();
                    lastPing = Environment.TickCount;
                }
            }
            finally
            {
                connection.Dispose();
                receive.GetAwaiter().GetResult();
            }
        }

        static int Main(string[] args)
        {
            if (args.Length != 1) return 1;
            try
            {
                string address = Console.ReadLine();
                int port = int.Parse(Console.ReadLine());
                string name = Console.ReadLine();
                string secret = Encoding.UTF8.GetString(Convert.FromBase64String(Console.ReadLine()));
                var room = new Room(address, port, secret, args[0] == "remote" || args[0] == "probe-remote");
                if (args[0] == "probe-local" || args[0] == "probe-remote")
                {
                    using var probe = new Mumble();
                    try
                    {
                        probe.Connect(room, "Check-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                        probe.Receive(() => { }, _ => { }, stopAfterLogin: true);
                        return 0;
                    }
                    catch (System.Security.Authentication.AuthenticationException) { return 2; }
                    catch (InvalidDataException) { return 3; }
                    catch (System.Net.Sockets.SocketException) { return 4; }
                }
                new Thread(Controls) { IsBackground = true }.Start();
                if (args[0] == "host")
                {
                    room.Host(Path.Combine(AppContext.BaseDirectory, "mumble-server.exe"), Stop);
                    return 0;
                }
                ThreadPool.RegisterWaitForSingleObject(Stop, (_, __) => Environment.Exit(0), null, -1, true);
                do
                {
                    try { Join(room, name); }
                    catch (Exception ex) { Console.Error.WriteLine(ex.GetType().Name); }
                    Console.WriteLine("offline");
                } while (!Stop.WaitOne(4000));
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.GetType().Name);
                return 1;
            }
        }
    }
}
