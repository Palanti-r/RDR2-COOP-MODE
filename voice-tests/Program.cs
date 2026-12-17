using CoopVoice;
using Concentus.Enums;
using Concentus.Structs;
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Threading;
using System.Threading.Tasks;

VoiceMixTests.Run();

var portProbe = new TcpListener(IPAddress.Loopback, 0);
portProbe.Start();
var room = new Room("127.0.0.1", ((IPEndPoint)portProbe.LocalEndpoint).Port, Guid.NewGuid().ToString(), false);
portProbe.Stop();
using var stop = new ManualResetEvent(false);
var server = Task.Run(() => room.Host(Path.GetFullPath(args[0]), stop));
try
{
    for (int attempt = 0; attempt < 100; attempt++)
    {
        if (server.IsCompleted) await server;
        using var probe = new TcpClient();
        try { probe.Connect(room.Address, room.Port); break; }
        catch (SocketException) { await Task.Delay(100); }
    }

    using var first = new Mumble();
    using var second = new Mumble();
    var heardGuest = new TaskCompletionSource<byte>();
    var heardHost = new TaskCompletionSource<byte>();
    var guestLeft = new TaskCompletionSource<byte>();
    first.PlayerActivity += (id, activity) =>
    {
        if (activity == "speaking") heardGuest.TrySetResult(id);
        if (activity == "left") guestLeft.TrySetResult(id);
    };
    second.PlayerActivity += (id, activity) =>
    {
        if (activity == "speaking") heardHost.TrySetResult(id);
    };
    first.Connect(room, "Player-3");
    second.Connect(room, "Player-1");
    using var ready = new CountdownEvent(2);
    var fromGuest = new TaskCompletionSource<Audio>(TaskCreationOptions.RunContinuationsAsynchronously);
    var fromHost = new TaskCompletionSource<Audio>(TaskCreationOptions.RunContinuationsAsynchronously);
    Task Listen(Mumble client, TaskCompletionSource<Audio> received) => Task.Run(() =>
    {
        using var playback = new Sound(client);
        try
        {
            client.Receive(() => ready.Signal(), packet =>
            {
                received.TrySetResult(packet);
                return playback.Play(packet);
            });
        }
        catch (Exception ex) { received.TrySetException(ex); }
    });
    var readers = new[] { Listen(first, fromGuest), Listen(second, fromHost) };
    if (!ready.Wait(5000)) throw new Exception("Clients did not join");
    // A missing microphone should leave both sessions alive for the audio exchange below.
    int opens = 0;
    using (var audio = new Sound(first, () => { opens++; throw new IOException("device unavailable"); }))
    {
        audio.Talk(true, () => true);
        audio.Talk(true, () => true);
        if (opens != 1) throw new Exception("Retried mic while held");
        audio.Talk(false, () => false);
        audio.Talk(true, () => true);
        if (opens != 2) throw new Exception("Did not retry on a new press");
    }
    Console.WriteLine("PASS microphone failure retries only after release");
    var encoder = new OpusEncoder(48000, 1, OpusApplication.OPUS_APPLICATION_VOIP);
    var decoded = new short[960];
    var pcm = new short[960];
    for (int i = 0; i < pcm.Length; i++) pcm[i] = (short)(12000 * Math.Sin(i * .15));
    var bytes = new byte[1275];
    int length = encoder.Encode(pcm, 0, pcm.Length, bytes, 0, bytes.Length);
    Array.Resize(ref bytes, length);
    for (int i = 0; i < 4; i++)
    {
        await Task.Delay(4000);
        first.Ping();
        second.Ping();
    }
    first.Speak(new Audio { Data = bytes, Frame = 2 });
    second.Speak(new Audio { Data = bytes, Frame = 4 });
    var both = Task.WhenAll(fromHost.Task, fromGuest.Task);
    if (await Task.WhenAny(both, Task.Delay(5000)) != both) throw new Exception("Missing audio");
    var packets = await both;
    if (packets[0].Frame != 2 || packets[1].Frame != 4) throw new Exception("Invalid source");
    var packet = packets[0];
    var decoder = new OpusDecoder(48000, 1);
    if (decoder.Decode(packet.Data, 0, packet.Data.Length, decoded, 0, decoded.Length, false) != 960 ||
        !Array.Exists(decoded, sample => Math.Abs((int)sample) > 500)) throw new Exception("No audio");
    Console.WriteLine("PASS two clients, TLS, Mumble tunnel, Opus audio");
    var speakers = Task.WhenAll(heardGuest.Task, heardHost.Task);
    if (await Task.WhenAny(speakers, Task.Delay(2000)) != speakers ||
        heardGuest.Task.Result != 1 || heardHost.Task.Result != 3) throw new Exception("Wrong speaker icon");
    second.Dispose();
    if (await Task.WhenAny(guestLeft.Task, Task.Delay(3000)) != guestLeft.Task || guestLeft.Task.Result != 1)
        throw new Exception("Stale voice icon after disconnect");
    Console.WriteLine("PASS voice sessions match game player IDs and disconnect clears the speaker");
    using var wrong = new Mumble();
    try
    {
        wrong.Connect(new Room(room.Address, room.Port, "different", false), "Rejected");
        throw new Exception("Accepted a different room key");
    }
    catch (AuthenticationException) { Console.WriteLine("PASS rejects mismatched room"); }
}
finally
{
    stop.Set();
    await server;
}
