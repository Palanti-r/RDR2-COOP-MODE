using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace RDR2Coop.Net
{
    internal static class WireProtocol
    {
        public const int Version = 14; // fork compatibility boundary
    }

    // Read-only UDP discovery: no login, password or player slot.
    internal static class RoomProbe
    {
        internal sealed class Reply
        {
            public int Version, Players, Max, RetrySeconds;
            public string Name;
            public bool HasPassword;
            public long ElapsedMs;
        }

        public static byte[] CreateQuery()
        {
            var query = new byte[160];
            query[0] = (byte)'R'; query[1] = (byte)'D'; query[2] = (byte)'C'; query[3] = (byte)'Q';
            return query;
        }

        public static Reply ReadReply(byte[] data)
        {
            if (data == null || data.Length < 11 || data[0] != 'R' || data[1] != 'D'
                || data[2] != 'C' || data[3] != 'A' || 11 + data[10] > data.Length) return null;
            int end = 11 + data[10];
            return new Reply
            {
                Version = BitConverter.ToInt32(data, 4), Players = data[8], Max = data[9],
                Name = Encoding.UTF8.GetString(data, 11, data[10]),
                RetrySeconds = data.Length == end + 5 ? BitConverter.ToInt32(data, end + 1) : 0,
                HasPassword = data.Length == end || data[end] != 0
            };
        }

        public static async Task<Reply> CheckAsync(string address, int port, int timeoutMs = 3000)
        {
            if (string.IsNullOrWhiteSpace(address)) throw new ArgumentException("Enter a server IP address or DNS hostname.");
            if (port < 1 || port > 65535) throw new ArgumentOutOfRangeException(nameof(port));
            if (timeoutMs <= 0) throw new ArgumentOutOfRangeException(nameof(timeoutMs));
            var lookup = Dns.GetHostAddressesAsync(address.Trim());
            if (await Task.WhenAny(lookup, Task.Delay(timeoutMs)).ConfigureAwait(false) != lookup)
                throw new TimeoutException("DNS lookup timed out.");
            var addresses = await lookup.ConfigureAwait(false);
            if (addresses.Length == 0) throw new SocketException((int)SocketError.HostNotFound);
            // Match ServerLink's IPv4 preference.
            var ip = Array.Find(addresses, a => a.AddressFamily == AddressFamily.InterNetwork) ?? addresses[0];
            return await Task.Run(() => Check(new IPEndPoint(ip, port), timeoutMs)).ConfigureAwait(false);
        }

        internal static Reply Check(IPEndPoint endpoint, int timeoutMs)
        {
            using (var udp = new UdpClient(0, endpoint.AddressFamily))
            {
                udp.Connect(endpoint);
                byte[] query = CreateQuery();
                var watch = Stopwatch.StartNew();
                udp.Send(query, query.Length);
                var from = new IPEndPoint(endpoint.AddressFamily == AddressFamily.InterNetworkV6 ? IPAddress.IPv6Any : IPAddress.Any, 0);
                while (watch.ElapsedMilliseconds < timeoutMs)
                {
                    udp.Client.ReceiveTimeout = Math.Max(1, timeoutMs - (int)watch.ElapsedMilliseconds);
                    byte[] data;
                    try { data = udp.Receive(ref from); }
                    catch (SocketException e) when (e.SocketErrorCode == SocketError.TimedOut || e.SocketErrorCode == SocketError.WouldBlock)
                    { break; }
                    var reply = ReadReply(data);
                    if (reply == null) continue;
                    reply.ElapsedMs = watch.ElapsedMilliseconds;
                    return reply;
                }
            }
            throw new TimeoutException("No co-op UDP discovery response. Check address, port, firewall and server.");
        }
    }
}
