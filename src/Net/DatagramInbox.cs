using System;
using System.Collections.Generic;

namespace RDR2Coop.Net
{
    // One socket reader and one game tick. Separate limits keep bursts of replaceable
    // motion data from displacing game events. Retained packets keep their wire order.
    internal sealed class DatagramInbox
    {
        internal const int SnapshotCapacity = 512, EventCapacity = 128, BatchSize = 256;
        readonly Queue<Entry> _snapshots = new Queue<Entry>(SnapshotCapacity);
        const int StoryReserve = 16;
        readonly Queue<Entry> _events = new Queue<Entry>(EventCapacity + StoryReserve);
        readonly object _gate = new object();
        long _order;

        internal struct Entry
        {
            public byte[] Data;
            public long ReceivedMs, Order;

            public long GameTime(long nowMs, long receiverNowMs)
            {
                return Math.Max(0, nowMs - Math.Max(0, receiverNowMs - ReceivedMs));
            }
        }

        // Scheduling hint only. The game thread checks authority again in wire order.
        static bool HostStory(byte[] data, byte host)
        {
            if (host == 0 || data[5] != host) return false;
            if ((PacketType)data[4] == PacketType.Objectives) return true;
            if ((PacketType)data[4] != PacketType.Notice || data.Length < 10) return false;
            var kind = (NoticeKind)data[7];
            return kind == NoticeKind.MissionStep || kind == NoticeKind.MissionTask || kind == NoticeKind.Cutscene;
        }

        public void Add(byte[] data, long receivedMs, byte host = 0)
        {
            if (!Protocol.HasHeader(data, data.Length)) return;
            var type = (PacketType)data[4];
            if (data[4] < (byte)PacketType.Challenge || data[4] > (byte)PacketType.EntityLook || type == PacketType.Auth || type == PacketType.Bye) return;
            bool snapshot = type == PacketType.State || type == PacketType.World;
            lock (_gate)
            {
                var queue = snapshot ? _snapshots : _events;
                if (snapshot && queue.Count == SnapshotCapacity) queue.Dequeue();
                if (!snapshot && queue.Count >= EventCapacity)
                {
                    bool control = type == PacketType.Welcome || type == PacketType.Roster || type == PacketType.Reject || type == PacketType.Challenge;
                    if (!control && !HostStory(data, host)) return;
                    if (queue.Count == EventCapacity + StoryReserve)
                    {
                        if (!control) return;
                        queue.Dequeue();
                    }
                }
                queue.Enqueue(new Entry { Data = data, ReceivedMs = receivedMs, Order = ++_order });
            }
        }

        public int Drain(Entry[] batch)
        {
            lock (_gate)
            {
                int count = 0;
                // After a hitch, fit all events and the freshest motion into one
                // frame. Never dispatch a notice ahead of its roster change.
                if (batch.Length >= BatchSize)
                    while (_snapshots.Count + _events.Count > batch.Length) _snapshots.Dequeue();
                while (count < batch.Length && (_snapshots.Count != 0 || _events.Count != 0))
                {
                    bool nextSnapshot = _events.Count == 0 || (_snapshots.Count != 0 && _snapshots.Peek().Order < _events.Peek().Order);
                    batch[count++] = (nextSnapshot ? _snapshots : _events).Dequeue();
                }
                return count;
            }
        }
    }
}
