# RDR2 Co-op architecture

One room supports a story host and up to three guests. Each Windows PC runs
its own game. The story host leads missions, the area owner simulates nearby
entities, and the relay routes packets. A VPS can run the relay without RDR2.

## Room layout

```text
   Host PC                 Room services                  Guest PC (x1-3)
+--------------+        +---------------------+        +--------------+
| RDR2 + mod   |<------>| Game relay          |<------>| RDR2 + mod   |
| ServerLink   |  UDP   | 27460 / protocol 14 |  UDP   | ServerLink   |
+------+-------+        +----------+----------+        +------+-------+
       | pipes                     | optional listing         | pipes
       |                 +---------v---------+                |
       |                 | HTTP(S) registry  |                |
       |                 +-------------------+                |
       |                                                      |
+------v-------+        +---------------------+        +------v-------+
| Voice helper |<------>| Mumble 1.5          |<------>| Voice helper |
| Opus audio   |  TLS   | TCP 64738           |  TLS   | Opus audio   |
+--------------+        +---------------------+        +--------------+
```

Ports are defaults. Each client can query the registry to find a room or
connect directly to the relay. The registry carries no live gameplay.
The voice helper sends audio through Mumble's TLS tunnel. A voice outage
can leave the game session fully connected.

| Deployment | Game relay | Voice |
| --- | --- | --- |
| Player hosts | [BuiltInServer](src/Mod/BuiltInServer.cs) starts [RelayHost](src/Net/Relay.cs) on the host PC | Optional bundled Mumble process |
| Dedicated Python | [relay.py](server/relay.py) | Optional managed Mumble with `--mumble` |
| Dedicated C# | [Program.cs](server-csharp/Program.cs) reuses the built-in RelayHost | Optional managed Mumble with `--mumble` |

Clients can also select an independent Mumble server. See the [VPS guide](server/README-SERVER.md)
and [optional Go registry](room-registry/README.md).

## One Windows PC

```text
RDR2-COOP.exe (launcher)
   +-- install / repair / update / remove files
   +-- write settings -> scripts/RDR2Coop.ini
   +-- optional character profiles -> LML -> metapeds.ymt

RDR2.exe (standard package)
   +-- ASI loader + ScriptHookRDR2
         +-- RDR2Coop.asi -> bundled .NET 9 -> RDR2Coop.Core
               +-- RDR2Coop.dll / CoopScript
                     +-- local player, menus, missions, HUD
                     +-- ServerLink <-> game relay
                     +-- Puppet / MirrorWorld -> local game entities
                     +-- VoiceChat <-> RDR2CoopVoice.exe <-> Mumble
```

The [launcher](tools/CharacterPicker/Program.cs) seeds missing settings from
[embedded defaults](tools/CharacterPicker/DefaultSettings.cs). Existing INI
values survive an update. The [native loader](host/RDR2Coop.cpp) forwards
ticks and keys to [Host.cs](api/Core/Host.cs). The [mod project](src/RDR2Coop.csproj)
also builds a separate .NET Framework 4.8 target for ScriptHookRDR2DotNet.
Use one loader path per installation.

## How movement reaches another screen

```text
Sending PC                 Relay                 Receiving PC
CoopScript.Capture --+                           DatagramInbox
OwnedWorld.Tick -----+                                 |
                     v                                 v
                 ServerLink -> route by room -> ServerLink.Poll
                                                       |
                                           +-----------+-----------+
                                           |                       |
                                      player state           world snapshot
                                           |                       |
                                      Interpolator             WorldBuffer
                                           |                       |
                                      Puppet.Follow            MirrorWorld
                                           |                       |
                                      teammate + mount        NPCs + wagons
```

The diagram combines two streams. [CoopScript](src/Mod/CoopScript.cs) captures
the local player. [OwnedWorld](src/Mod/OwnedWorld.cs) produces world snapshots.
[Protocol](src/Net/Protocol.cs) defines the wire format. On receipt,
[ServerLink](src/Net/ServerLink.cs) drains the [inbox](src/Net/DatagramInbox.cs)
during polling. The mod applies game changes on the game tick.

- **Players.** [Interpolator](src/Net/Interpolator.cs) rejects old sequences,
  adapts playback delay and limits prediction to 100 ms in the game client.
  [Puppet](src/Mod/Puppet.cs) steers the visible copy. [FollowProgress](src/Net/FollowProgress.cs)
  checks for a blocked walker while fresh updates continue.
- **World.** [WorldBuffer](src/Net/WorldLogic.cs) blends snapshots.
  [MirrorWorld](src/Mod/MirrorWorld.cs) waits for local ground before placing
  land vehicles. [VehicleSteer](src/Mod/VehicleSteer.cs) follows the path.
- **Timing.** The [INI](RDR2Coop.ini) targets 60 player updates and 20 world
  updates per second, with a 90 ms smoothing floor and 75 ms movement task
  interval. Actual rates depend on the game tick. See the [player guide](GUIDE.md).

### When to stop blending movement

Protocol 14 has no explicit teleport marker. The receiver treats displacement over
20 metres plus 40 metres per second of snapshot spacing as a jump. These are
conservative tuning values for this mod. At 20 Hz the threshold is 22 metres.
The receiver uses one complete pose for the rider and mount, and skips blending
NPCs across changes of vehicle or seat. World playback starts from the fresh
snapshot after a gap over 750 ms. Once prediction expires, NPC and vehicle
steering no longer use the old velocity.

[Quake III](https://github.com/id-Software/Quake-III-Arena/blob/master/code/cgame/cg_snapshot.c#L217-L224)
uses a teleport flag to stop interpolation.
[Source](https://github.com/ValveSoftware/source-sdk-2013/blob/master/src/game/client/c_baseentity.cpp#L2962-L2972)
also treats changes of parent or attachment as discontinuities.
[Luanti](https://github.com/luanti-org/luanti/blob/master/src/client/content_cao.cpp#L83-L95)
limits how far a remote object can continue past a received target.
[Replay tests](tests/UdpSyncTests.cs) exercise these cases without running RDR2.

## Who owns the world?

In standard mode, [Authority.Pick](src/Net/Authority.cs) selects a nearby
area owner. The story host has priority, then the lowest eligible player ID.
The 200 m join and 300 m leave radii reduce repeated switching at the boundary.
Separated players can each run their own area.

With [Bubbles](src/Net/Bubbles.cs), nearby games exchange copies of their
own entities. Priority controls ambient spawning in overlaps. Host story
missions can require nearby guests to follow the host's world.

## Where to investigate a problem

| Symptom | First checks |
| --- | --- |
| Game fails to load the mod | Check `scripts/RDR2Coop.Host.log` for loader errors and `scripts/RDR2Coop.log` for managed startup. |
| Public room missing | Compare direct join with [RoomList](src/Net/RoomList.cs) and [RoomProbe](src/Net/RoomProbe.cs). A listing does not prove UDP reachability. |
| Teammate freezes | Compare the age of the last accepted snapshot with the interpolated position and actual puppet position. Check for `sync: corrected blocked on-foot stand-in`. |
| Wagon appears above the road | Check the area owner, world snapshot age, ground query and vehicle correction logs. |
| Local character behaves differently after switching | Check [CharacterPolicy](src/Net/CharacterPolicy.cs), the active INI, `RDR2Coop.character`, and the [installed profile](tools/CharacterPicker/PlayableNpcProfiles.cs). Local input and remote animation use different code paths. |
| Voice offline | Follow [VoiceChat](src/Mod/VoiceChat.cs) through [helper startup](voice/Program.cs), [TLS and login](voice/Mumble.cs), then [audio devices](voice/Sound.cs). Search the game log for `voice local` or `voice remote`. |

## Verification

The [build guide](BUILDING.md) covers packaging. [Network tests](tests/NetTests.cs)
exercise shared policies and relay behavior. [Dedicated relay tests](server-csharp-tests)
cover the standalone executable. [Voice tests](voice-tests) exercise Mumble separately.
Verify terrain streaming, animations and physical audio devices in a live two-client session.
