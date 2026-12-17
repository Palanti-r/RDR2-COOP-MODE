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
            try { connection.Connect(room, name); }
            catch (Exception ex) { VoiceTrace.Failed(connection.Stage, ex); return; }

            using var sound = new Sound(connection);
            using var ready = new ManualResetEvent(false);
            var receive = Task.Run(() => connection.Receive(() => ready.Set(), sound.Play));
            string stage = "login";
            try
            {
                var deadline = System.Diagnostics.Stopwatch.StartNew();
                while (!ready.WaitOne(50))
                {
                    if (receive.IsCompleted) { receive.GetAwaiter().GetResult(); return; }
                    if (deadline.ElapsedMilliseconds >= 10000) throw new TimeoutException();
                }
                stage = "playback";
                VoiceTrace.Step(stage);
                sound.Listen();
                VoiceTrace.Online();
                Console.WriteLine("muted");
                int lastPing = Environment.TickCount;
                stage = "session";
                while (!receive.IsCompleted && !Stop.WaitOne(15))
                {
                    sound.Talk(MayTalk(), MayTalk);
                    if (unchecked(Environment.TickCount - lastPing) < 4000) continue;
                    connection.Ping();
                    lastPing = Environment.TickCount;
                }
                if (receive.IsCompleted) receive.GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                VoiceTrace.Failed(receive.IsFaulted ? connection.Stage : stage, ex);
            }
            finally
            {
                connection.Dispose();
                // Closing the socket interrupts the reader. Do not mask the original failure.
                try { receive.GetAwaiter().GetResult(); } catch (Exception) { }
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
                        probe.Receive(() => { }, _ => false, stopAfterLogin: true);
                        return 0;
                    }
                    catch (System.Security.Authentication.AuthenticationException) { return 2; }
                    catch (InvalidDataException) { return 3; }
                    catch (TimeoutException) { return -1; }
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
                    VoiceTrace.Begin();
                    try { Join(room, name); }
                    catch (Exception ex) { VoiceTrace.Failed("helper", ex); }
                    Console.WriteLine("offline");
                } while (!Stop.WaitOne(4000));
                return 0;
            }
            catch (Exception ex)
            {
                VoiceTrace.Failed(args[0] == "host" ? "host" : "config", ex);
                return 1;
            }
        }
    }
}
