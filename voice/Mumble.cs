using System;
using System.IO;
using System.Collections.Generic;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using ProtoBuf;

namespace CoopVoice
{
    [ProtoContract]
    sealed class VersionInfo
    {
        [ProtoMember(1)] public uint Version { get; set; } = 0x010500;
        [ProtoMember(2)] public string Release { get; set; } = "RDR2Coop";
        [ProtoMember(5)] public ulong Full { get; set; } = (1UL << 48) | (5UL << 32);
    }

    [ProtoContract]
    sealed class Login
    {
        [ProtoMember(1)] public string Name { get; set; }
        [ProtoMember(2)] public string Password { get; set; }
        [ProtoMember(5)] public bool Opus { get; set; } = true;
    }

    [ProtoContract]
    sealed class Audio
    {
        [ProtoMember(3)] public uint Sender { get; set; }
        [ProtoMember(4)] public ulong Frame { get; set; }
        [ProtoMember(5)] public byte[] Data { get; set; }
        [ProtoMember(16)] public bool End { get; set; }
    }

    [ProtoContract]
    sealed class VoiceUser
    {
        [ProtoMember(1)] public uint Session { get; set; }
        [ProtoMember(3)] public string Name { get; set; }
    }

    sealed class Mumble : IDisposable
    {
        readonly TcpClient socket = new TcpClient { NoDelay = true, ReceiveTimeout = 15000, SendTimeout = 2000 };
        readonly Dictionary<uint, byte> players = new Dictionary<uint, byte>();
        readonly Dictionary<byte, int> lastReport = new Dictionary<byte, int>();
        public event Action<byte, string> PlayerActivity;

        void UpdateUser(VoiceUser user, bool removed)
        {
            if (user.Session == 0 || (!removed && user.Name == null)) return;
            if (players.TryGetValue(user.Session, out byte previous))
            {
                if (!removed && user.Name == "Player-" + previous) return;
                players.Remove(user.Session);
                lastReport.Remove(previous);
                PlayerActivity?.Invoke(previous, "left");
            }
            const string prefix = "Player-";
            if (removed || !user.Name.StartsWith(prefix, StringComparison.Ordinal)
                || !byte.TryParse(user.Name.Substring(prefix.Length), out byte id)
                || id == 0 || user.Name != prefix + id) return;
            players[user.Session] = id;
            PlayerActivity?.Invoke(id, "joined");
        }

        void ReportSpeaker(uint session)
        {
            if (!players.TryGetValue(session, out byte id)) return;
            int now = Environment.TickCount;
            if (lastReport.TryGetValue(id, out int last) && unchecked(now - last) < 100) return;
            lastReport[id] = now;
            PlayerActivity?.Invoke(id, "speaking");
        }

        readonly object writeLock = new object();
        SslStream stream;

        public string Stage { get; private set; } = "tcp";
        void Begin(string stage)
        {
            Stage = stage;
            VoiceTrace.Step(stage);
        }

        public void Connect(Room room, string name)
        {
            Begin("tcp");
            var connect = socket.ConnectAsync(room.Address, room.Port);
            if (System.Threading.Tasks.Task.WhenAny(connect, System.Threading.Tasks.Task.Delay(7000))
                .GetAwaiter().GetResult() != connect) throw new TimeoutException();
            connect.GetAwaiter().GetResult();
            Begin("tls");
            stream = new SslStream(socket.GetStream(), false, room.Verify);
            stream.AuthenticateAsClient(room.Address);
            Begin("login");
            Send(0, new VersionInfo());
            Send(2, new Login { Name = name, Password = room.Password });
        }

        public void Ping() => Send<object>(3, null);
        public void Speak(Audio packet) => Send(1, packet);

        void Send<T>(short type, T message) where T : class
        {
            using var buffer = new MemoryStream();
            buffer.Position = 6;
            if (type == 1) buffer.WriteByte(0);
            if (message != null) Serializer.Serialize(buffer, message);
            int length = (int)buffer.Position;
            buffer.Position = 0;
            using var writer = new BinaryWriter(buffer);
            writer.Write(IPAddress.HostToNetworkOrder(type));
            writer.Write(IPAddress.HostToNetworkOrder(length - 6));
            lock (writeLock) stream.Write(buffer.GetBuffer(), 0, length);
        }

        public void Receive(Action ready, Action<Audio> play, bool stopAfterLogin = false)
        {
            using var reader = new BinaryReader(stream);
            bool joined = false, pong = false;
            while (true)
            {
                short type = IPAddress.NetworkToHostOrder(reader.ReadInt16());
                int size = IPAddress.NetworkToHostOrder(reader.ReadInt32());
                if (size < 0 || size > 8388607) throw new InvalidDataException();
                byte[] packet = reader.ReadBytes(size);
                if (packet.Length != size) throw new EndOfStreamException();
                if (joined && type == 3 && !pong) { pong = true; VoiceTrace.Step("pong"); }
                if (type == 4)
                {
                    Stage = "rejected";
                    throw new InvalidDataException("Voice login rejected");
                }
                if (type == 8 || type == 9)
                {
                    using var userData = new MemoryStream(packet);
                    UpdateUser(Serializer.Deserialize<VoiceUser>(userData), type == 8);
                }
                if (type == 5 && !joined)
                {
                    joined = true;
                    Begin("session");
                    ready();
                    if (stopAfterLogin) return;
                }
                if (joined && type == 1 && size > 1 && size <= 2048 && packet[0] == 0)
                {
                    using var payload = new MemoryStream(packet, 1, size - 1);
                    var audio = Serializer.Deserialize<Audio>(payload);
                    if (audio.Sender != 0 && audio.Data?.Length > 0 && audio.Data.Length <= 1275)
                    {
                        play(audio);
                        ReportSpeaker(audio.Sender);
                    }
                }
            }
        }

        public void Dispose()
        {
            socket.Close();
            stream?.Dispose();
        }
    }
}
