using System;
using System.Net;
using RDR2Coop.Net;

static partial class NetTests
{
    static void MotionBreaks()
    {
        var stream = new Interpolator(90, 100, adaptive: true);
        var a = At(1, 0, flags: StateFlags.Mounted);
        var b = At(2, 100, flags: StateFlags.Mounted);
        a.TimeMs = 100; b.TimeMs = 150;
        b.MountPosition = b.Position;
        stream.Push(a, 1000); stream.Push(b, 1050);
        var rider = stream.Sample(1125);
        Near(rider.Position.X, 100, "no invented path halfway through a teleport");
        Near(rider.MountPosition.X, rider.Position.X, "mount travels with rider");
        stream.Clear();
        b.Position = new Vec3(1, 0, 0);
        stream.Push(a, 1000); stream.Push(b, 1050);
        Near(stream.Sample(1125).MountPosition.X, 100, "mount alone changed position abruptly");
        stream.Clear();
        b.Position = b.MountPosition = new Vec3(1, 0, 0);
        stream.Push(a, 1000); stream.Push(b, 1050);
        Near(stream.Sample(1125).Position.X, 0.5f, "normal fast rider still blends");
    }

    static void WorldMotionBreaks()
    {
        var world = new WorldBuffer(50, 100);
        WorldSnapshot Frame(uint seq, float x)
        {
            var frame = Snap(seq, Ent(1, x));
            frame.Vehicles = new System.Collections.Generic.List<VehicleState> { Veh(2, x) };
            return frame;
        }
        world.Push(Frame(1, 0), 1000);
        world.Push(Frame(2, 100), 1050);
        Near(world.SampleVehicles(1075)[0].Position.X, 100, "no ghost wagon halfway across town");
        Near(world.Sample(1075)[0].Position.X, 100, "no ghost NPC halfway across town");
        var seated = Frame(3, 104);
        seated.Entities[0] = new EntityState { Id = 1, Model = Ent(1, 0).Model, VehicleId = 2,
            Position = new Vec3(104, 0, 0), Seat = -1 };
        world.Push(seated, 1100);
        Near(world.Sample(1125)[0].Position.X, 104, "driver is not blended from outside the wagon");
        Near(world.SampleVehicles(1125)[0].Position.X, 102, "ordinary wagon motion stays smooth");
        Check(!world.Push(Frame(2, 0), 2500), "obsolete world cannot reset playback");
        world.Push(Frame(4, 115), 2600);
        Near(world.SampleVehicles(2600)[0].Position.X, 115, "outage recovery uses fresh position");
    }

    static void WorldPredictionLimits()
    {
        var world = new WorldBuffer(0, 100);
        world.Push(Snap(1, Ent(1, 0)), 1000);
        Check(world.Sample(1099)[0].Velocity.Length > 0, "fresh NPC velocity retained");
        var expired = world.Sample(1100)[0];
        Near(expired.Position.X, 0.125f, "NPC prediction capped");
        Near(expired.Velocity.Length, 0, "expired NPC stops steering");
        var wreck = Snap(2, Ent(1, 1, EntityFlags.Dead));
        wreck.Vehicles = new System.Collections.Generic.List<VehicleState> { Veh(2, 5, f: VehicleFlags.Destroyed) };
        world.Push(wreck, 1150);
        Near(world.Sample(1150)[0].Velocity.Length, 0, "dead NPC stops steering");
        Near(world.SampleVehicles(1150)[0].Velocity.Length, 0, "wreck stops steering");

        var delayed = new WorldBuffer(500);
        for (uint n = 0; n <= 40; ++n) delayed.Push(Snap(n, Ent(1, n)), 25 * n);
        Near(delayed.Sample(1000)[0].Position.X, 20, "40 Hz world keeps 500 ms of history");
    }

    static void FollowProgressRules()
    {
        var progress = new FollowProgress();
        var target = At(1, 15);
        for (int t = 0; t < 2000; t += 100)
            Check(!progress.Stuck(default, target, t, 10), "no premature correction");
        Check(progress.Stuck(default, target, 2000, 10), "blocked walker can catch up");
        for (int t = 2100; t <= 5000; t += 100)
            Check(!progress.Stuck(default, target, t, 400), "no correction during packet loss");
        for (int t = 5100; t <= 8000; t += 100)
            Check(!progress.Stuck(new Vec3((t - 5100) / 1000f, 0, 0), target, t, 20), "walking normally");
        target.Flags = StateFlags.Mounted;
        for (int t = 8100; t <= 11000; t += 100)
            Check(!progress.Stuck(default, target, t, 20), "mounted player protected");
    }

    static void DatagramInboxRules()
    {
        var inbox = new DatagramInbox();
        var batch = new DatagramInbox.Entry[DatagramInbox.BatchSize];
        var first = Protocol.State(At(1, 0));
        var last = Protocol.State(At(2, 10));
        var notice = Protocol.NoticePacket(new NoticeMsg { Text = "hello" }, Protocol.Broadcast);
        inbox.Add(first, 1000);
        inbox.Add(notice, 1004);
        inbox.Add(last, 1010);
        Check(inbox.Drain(batch) == 3 && batch[1].Data == notice, "cross-class FIFO order");
        var interp = new Interpolator(10);
        interp.Push(Protocol.Read(batch[0].Data, first.Length).State, batch[0].GameTime(215, 1015));
        interp.Push(Protocol.Read(batch[2].Data, last.Length).State, batch[2].GameTime(215, 1015));
        Near(interp.Sample(215).Position.X, 5, "distinct socket times survive a shared game frame");

        for (int i = 0; i <= DatagramInbox.SnapshotCapacity; i++) inbox.Add(first, i);
        inbox.Add(notice, 999);
        Check(inbox.Drain(batch) == batch.Length && batch[0].ReceivedMs == DatagramInbox.SnapshotCapacity - batch.Length + 2
            && batch[batch.Length - 1].Data == notice && inbox.Drain(batch) == 0, "fresh motion and event delivered in one frame");
        for (int i = 0; i <= DatagramInbox.EventCapacity; i++) inbox.Add(notice, i);
        var welcome = Header(PacketType.Welcome);
        inbox.Add(welcome, 1000);
        var task = Protocol.NoticePacket(new NoticeMsg { Kind = NoticeKind.MissionTask, Text = "task" }, Protocol.Broadcast);
        task[5] = 2;
        inbox.Add(task, 1001, 1);
        inbox.Add(task, 1002, 2);
        int count = inbox.Drain(batch);
        Check(count == DatagramInbox.EventCapacity + 2 && batch[count - 2].Data == welcome
            && batch[count - 1].ReceivedMs == 1002, "relay control and current host story survive ordinary event pressure in order");
        var oversize = new byte[Protocol.MaxDatagramBytes + 1];
        Array.Copy(first, oversize, first.Length);
        inbox.Add(oversize, 0);
        Check(inbox.Drain(batch) == 0 && Protocol.Read(oversize, oversize.Length) == null, "packet size limit before decoding");
        Check(Protocol.Read(first, first.Length + 1) == null && Protocol.Read(new byte[2], 7) == null, "invalid declared lengths");
    }

    static void SenderTimingRules()
    {
        // A 10 m/s rider sends at 50 Hz. The clocks have unrelated origins.
        PlayerState Rider(int n)
        {
            var s = At(unchecked(uint.MaxValue - 3 + (uint)n), n * 0.2f, flags: StateFlags.Mounted);
            s.TimeMs = unchecked(int.MaxValue - 70 + n * 20);
            s.Velocity = new Vec3(10, 0, 0);
            s.MountPosition = s.Position;
            return s;
        }

        var stream = new Interpolator(90, 100, adaptive: true);
        int[] jitter = { 0, 8, -9, 12, -8, 6, -6, -3 };
        int next = 0, samples = 0;
        double error = 0;
        for (int now = 1000; now < 11000; now += 10)
        {
            while (1000 + next * 20 + jitter[next % jitter.Length] <= now)
            {
                int n = next++;
                if (n % 17 == 5 || n % 17 == 6) continue;
                long arrival = 1000 + n * 20 + jitter[n % jitter.Length];
                Check(stream.Push(Rider(n), arrival), "sender timer and sequence wrap");
                Check(!stream.Push(Rider(n - 1), arrival + 1000), "obsolete packets cannot reset timing");
            }
            if (now < 1200) continue;
            var state = stream.Sample(now);
            Near(state.MountPosition.X, state.Position.X, "mount and rider stay together");
            error += Math.Abs(state.Position.X - (now - 1090) * 0.01);
            samples++;
        }
        Check(error / samples < 0.01, "mean position error under one centimeter on this trace");

        stream.Clear();
        stream.Push(Rider(0), 1000);
        stream.Push(Rider(1), 1040);
        stream.Push(Rider(2), 1040);
        Check(Math.Abs(stream.Sample(1120).Position.X - 0.3f) < 0.03f, "coalesced packets keep distinct movement times");
        stream.Push(Rider(50), 2000);
        Near(stream.Sample(2000).Position.X, 10, "recovery skips stale movement after a long outage");
        Check(stream.EffectiveDelayMs == 90, "outage resets jitter estimate");
        var reset = Rider(51);
        reset.TimeMs = 123;
        stream.Push(reset, 2020);
        Near(stream.Sample(2100).Position.X, 10.1f, "clock reset falls back to local spacing");
    }

    static void SnapshotHistoryRules()
    {
        var interp = new Interpolator(0);
        for (uint seq = 0; seq < 200; seq++) interp.Push(At(seq, seq), seq * 10);
        Near(interp.Sample(0).Position.X, 72, "oldest retained snapshot after ring wraps");
        Near(interp.Sample(1985).Position.X, 198.5f, "interpolate across wrapped history");
        interp.Clear();
        var a = At(uint.MaxValue, 0, flags: StateFlags.Driving);
        a.Pose = PoseFlags.Aiming;
        a.AimAt = new Vec3(0, 0, 10);
        var b = a;
        b.Seq = 0;
        b.Velocity = new Vec3(10, 0, 0);
        b.MountPosition = new Vec3(20, 0, 0);
        b.AimAt = new Vec3(10, 0, 10);
        Check(interp.Push(a, 100) && interp.Push(b, 200) && !interp.Push(a, 201), "player sequence wrap");
        Near(interp.Sample(150).AimAt.X, 5, "aim follows the interpolated pose");
        Near(interp.Sample(300).MountPosition.X, 21, "driven vehicle follows its velocity during a missing update");

        // Mission/bubble metadata must not interrupt otherwise continuous movement.
        interp.Clear();
        interp.Push(At(1, 0), 0);
        interp.Push(At(2, 10, flags: StateFlags.InMission | StateFlags.Bubbles), 100);
        Near(interp.Sample(50).Position.X, 5, "mission metadata does not snap motion");
        interp.Clear();
        var driver = At(1, 0, flags: StateFlags.Driving);
        driver.VehicleId = 1;
        var otherCar = driver;
        otherCar.Seq = 2; otherCar.VehicleId = 2; otherCar.Position = new Vec3(10, 0, 0);
        interp.Push(driver, 0); interp.Push(otherCar, 100);
        Check(interp.Sample(40).VehicleId == 1 && interp.Sample(60).VehicleId == 2, "vehicle transitions stay discrete");

        var adaptive = new Interpolator(35, 100, adaptive: true);
        var moving = At(1, 0); moving.Velocity = new Vec3(10, 0, 0); moving.Pose = PoseFlags.Falling;
        adaptive.Push(moving, 1000);
        moving.Seq = 2; moving.Position = new Vec3(0.5f, 0, 0);
        adaptive.Push(moving, 1050);
        Check(adaptive.EffectiveDelayMs == 100, "adaptive buffer tracks observed cadence");
        var before = adaptive.Sample(1150);
        moving.Seq = 3; moving.Position = new Vec3(2, 0, 0);
        adaptive.Push(moving, 1200);
        Check(adaptive.EffectiveDelayMs > 100 && adaptive.EffectiveDelayMs <= 200, "jitter increases bounded delay");
        Check(adaptive.Sample(1200).Position.X > before.Position.X, "late packet grows delay without freezing playback");
        var expired = adaptive.Sample(2000);
        Near(expired.Position.X, 3, "bounded extrapolation");
        Near(expired.Velocity.Length, 0, "expired movement stops AI look-ahead");
        Check((expired.Pose & PoseFlags.Falling) == 0, "expired fall cannot start a phantom ragdoll");
        adaptive.Clear();
        Check(adaptive.EffectiveDelayMs == 35, "reconnect resets adaptive delay");

        var recovery = new Interpolator(50, 100, adaptive: true);
        var first = At(1, 0); first.Velocity = new Vec3(10, 0, 0); first.Pose = PoseFlags.Aiming;
        var second = first; second.Seq = 2; second.Position = new Vec3(0.5f, 0, 0);
        recovery.Push(first, 1000); recovery.Push(second, 1050);
        var prediction = recovery.Sample(1250);
        Near(prediction.Position.X, 1.5f, "prediction capped after loss");
        Check((prediction.Pose & PoseFlags.Aiming) == 0, "expired aim cannot keep an AI task");
        var resumed = At(3, 0.7f); resumed.Pose = PoseFlags.Aiming;
        recovery.Push(resumed, 1260);
        var corrected = recovery.Sample(1260);
        Near(corrected.Position.X, prediction.Position.X, "small prediction error does not snap on recovery");
        Check((corrected.Pose & PoseFlags.Aiming) != 0, "fresh aim is restored on receipt");
        float halfway = recovery.Sample(1350).Position.X;
        Check(halfway < corrected.Position.X && halfway > 0.7f, "correction decays gradually");
        var settled = recovery.Sample(1500);
        Near(settled.Position.X, 0.7f, "reconciliation converges to authoritative position");
        recovery.Clear();
        recovery.Push(first, 1000); recovery.Push(second, 1050); recovery.Sample(1250);
        recovery.Push(At(3, 100), 1260);
        Check(recovery.Sample(1260).Position.X > 10f, "large correction is not smoothed");
        recovery.Clear();
        recovery.Push(first, 1000); recovery.Push(second, 1050); recovery.Sample(1250);
        var mount = At(3, 10, flags: StateFlags.Mounted);
        recovery.Push(mount, 1100);
        var switched = recovery.Sample(1300);
        Check(switched.Mounted && switched.Position.X == 10, "mount transition bypasses reconciliation");

        var poses = new Interpolator(0);
        var startPose = At(1, 0);
        var endPose = At(2, 1); endPose.Pose = PoseFlags.Jumping; endPose.Weapon = 42; endPose.Shots = 1;
        poses.Push(startPose, 0); poses.Push(endPose, 100);
        Check(poses.Sample(25).Pose == PoseFlags.None && poses.Sample(25).Shots == 0, "future pose and shot not played early");
        Check(poses.Sample(75).Pose == PoseFlags.Jumping && poses.Sample(75).Weapon == 42 && poses.Sample(75).Shots == 1, "discrete action fields sampled together");

        var asm = new WorldAssembler();
        WorldSnapshot Part(uint seq, byte piece) => new WorldSnapshot { Seq = seq, Part = piece, PartCount = 2 };
        Check(!asm.Add(1, Part(uint.MaxValue, 0), out _) && !asm.Add(1, Part(0, 0), out _), "overlap across world sequence wrap");
        Check(asm.Add(1, Part(0, 1), out var world) && world.Seq == 0, "newer world completes immediately");
        Check(!asm.Add(1, Part(uint.MaxValue, 1), out _), "late older world cannot roll back display");
        asm.Clear();
        Check(!asm.Add(1, Part(0, 0), out _) && asm.Add(1, Part(0, 1), out _), "reconnected peer can restart the sequence");
        asm.Clear();
        for (uint seq = 1; seq <= 3; seq++) asm.Add(1, Part(seq, 0), out _);
        Check(!asm.Add(1, Part(1, 1), out _) && asm.Add(1, Part(2, 1), out _) && asm.Add(1, Part(3, 1), out _),
            "retain exactly two overlapping worlds");
        var buffer = new WorldBuffer();
        Check(buffer.Push(Snap(uint.MaxValue), 100) && buffer.Push(Snap(0), 110) && !buffer.Push(Snap(uint.MaxValue), 120),
            "world playback uses the same sequence order");
    }

    static void RelayBufferOwnership()
    {
        var relay = new Relay("", () => 1.0, null);
        var host = new IPEndPoint(IPAddress.Loopback, 1241);
        var guest = new IPEndPoint(IPAddress.Loopback, 1242);
        foreach (var endpoint in new[] { host, guest })
        {
            var hello = relay.Handle(Protocol.Hello("player", endpoint == host), endpoint)[0].data;
            var challenge = Protocol.Read(hello, hello.Length);
            relay.Handle(Protocol.Auth(challenge.Nonce, ""), endpoint);
        }
        byte[] state = Protocol.State(At(1, 0));
        var borrowed = relay.Handle(state, host);
        Check(borrowed.Count == 1 && borrowed[0].to.Equals(guest) && borrowed[0].data[5] != 0
            && state[5] == 0 && !ReferenceEquals(borrowed[0].data, state), "public relay call preserves caller's buffer");
        var owned = relay.Handle(state, host, ownsBuffer: true);
        Check(owned.Count == 1 && owned[0].to.Equals(guest) && state[5] == borrowed[0].data[5]
            && ReferenceEquals(owned[0].data, state), "socket relay forwards the stamped receive buffer");

#if NET9_0_OR_GREATER
        // Isolate payload-copy costs. Both paths use the same room, datagram and fan-out.
        const int iterations = 20000;
        long Measure(bool owns)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < iterations; i++) relay.Handle(state, host, owns);
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
        long copied = Measure(false), reused = Measure(true);
        Console.WriteLine($"UDP relay allocation per {state.Length}-byte state, one recipient: " +
            $"{copied / iterations} B copied, {reused / iterations} B reused ({iterations} forwards/path)");
#endif
    }

    static void RelayLoginWindows()
    {
        double now = 0;
        var relay = new Relay("", () => now, null);
        var hello = Protocol.Hello("player", false);
        var addr = new IPEndPoint(IPAddress.Loopback, 1241);
        for (int i = 0; i < 20; i++) Check(relay.Handle(hello, addr).Count == 1, "login window allowance");
        now = 9;
        Check(relay.Handle(hello, addr).Count == 0, "limit reached");
        now = 10;
        Check(relay.Handle(hello, addr).Count == 1, "rejected retry does not extend an expired login window");
    }
}
