#!/usr/bin/env python3
"""RDR2 Co-op test relay with one stationary synthetic peer.

Run next to relay.py: python mock_server.py --password mock-test
Join the room in Story Mode; the first usable player state anchors the guest
five metres east of the real player. Only the game renders the character.
Use --mock-host to join as a real guest and test runtime character changes.
Disable HostWorld in the real client: this fake host has no story data.
"""
import argparse
import subprocess
import getpass
import hashlib
import hmac
import ipaddress
import math
import signal
import socket
import struct
import sys
import threading
import time
from urllib.parse import urlsplit

import relay

MOCK = ("mock-peer", 0)
# Protocol.cs WriteState: v14 (same layout as v13), full state body (without seven-byte header).
STATE_SIZE = 98
BUBBLES = 128
UNREADY = 2 | 4 | 16 | 32  # dead, cutscene, faded, downed


def joaat(name):
    value = 0
    for ch in name.lower().encode("ascii"):
        value = (value + ch) & 0xffffffff
        value = (value + (value << 10)) & 0xffffffff
        value ^= value >> 6
    value = (value + (value << 3)) & 0xffffffff
    value ^= value >> 11
    return (value + (value << 15)) & 0xffffffff


def state_packet(seq, elapsed_ms, flags, model, pos, following):
    body = bytearray(STATE_SIZE)
    struct.pack_into("<IiBI3ff", body, 0, seq, elapsed_ms, flags & BUBBLES,
                     model, *pos, 90.0)
    # Velocity, mount, weapon, pose, scenario, etc. remain zero.
    body[61] = following
    body[95] = 255  # full health
    return relay.header(relay.STATE, 0, relay.BROADCAST) + body


class StaticGuest:
    def __init__(self, room, model="cs_charlessmith", distance=5.0, hz=20, mock_host=False):
        if relay.VERSION != 14:
            raise RuntimeError("Review Protocol.cs WriteState before using this mock with a different protocol version")
        self.room = room
        self.mock_host = mock_host
        self.model = joaat(model)
        self.distance = distance
        self.interval = 1.0 / hz
        self.target = None
        self.anchor = None
        self.flags = 0
        self.seq = 0
        self.started = room.clock()
        self.next_send = self.started

    @staticmethod
    def real_only(out):
        return [(data, addr) for data, addr in out if addr != MOCK]

    def join(self):
        hello = relay.header(relay.HELLO, 0, relay.BROADCAST)
        hello += struct.pack("<iB", relay.VERSION, int(self.mock_host))
        hello += relay.short_string(b"MockStatic") + relay.short_string(b"mock-server")
        challenge = self.room.handle(hello, MOCK)
        if not challenge or challenge[0][0][4] != relay.CHALLENGE:
            return []
        nonce = challenge[0][0][7:]
        mac = hmac.new(self.room.key, nonce, hashlib.sha256).digest()
        out = self.room.handle(relay.header(relay.AUTH, 0, relay.BROADCAST) + mac, MOCK)
        if MOCK in self.room.players and self.anchor is None:
            self.room.log("MockStatic waiting for a real player")
        return self.real_only(out)

    def handle(self, data, addr):
        out = self.room.handle(data, addr)
        if (addr not in self.room.players or len(data) != 7 + STATE_SIZE
                or data[:4] != relay.MAGIC or data[4] != relay.STATE):
            return self.real_only(out)
        flags = data[15]
        pos = struct.unpack_from("<3f", data, 20)
        if addr == self.target:
            self.flags = flags & BUBBLES
        if self.target is None and (MOCK in self.room.players or len(self.room.players) < relay.MAX_PLAYERS):
            if flags & UNREADY or not all(math.isfinite(x) and abs(x) <= 20000 for x in pos):
                return self.real_only(out)
            if pos == (0.0, 0.0, 0.0) or abs(pos[0] + self.distance) > 20000:
                return self.real_only(out)
            self.target = addr
            self.anchor = (pos[0] + self.distance, pos[1], pos[2])
            self.flags = flags & BUBBLES
            self.next_send = self.room.clock()
            if MOCK not in self.room.players:
                out += self.join()
            if MOCK not in self.room.players:
                self.target = self.anchor = None
            else:
                self.room.log("MockStatic anchored at ({:.2f}, {:.2f}, {:.2f})".format(*self.anchor))
        return self.real_only(out)

    def tick(self):
        now = self.room.clock()
        # A synthetic host has no external socket, so keep its seat alive while waiting.
        if self.mock_host and MOCK in self.room.players:
            self.room.players[MOCK].last_heard = now
        out = self.room.expire()
        if self.target not in self.room.players or MOCK not in self.room.players:
            if self.mock_host:
                if MOCK not in self.room.players and not self.room.players:
                    out += self.join()
            elif MOCK in self.room.players:
                out += self.room.drop(self.room.players[MOCK], "mock target left")
            self.target = self.anchor = None
            return self.real_only(out)
        if now >= self.next_send:
            self.next_send = now + self.interval
            self.seq = (self.seq + 1) & 0xffffffff
            target_id = 0 if self.mock_host else self.room.players[self.target].id
            data = state_packet(self.seq, int((now - self.started) * 1000) & 0x7fffffff,
                                self.flags, self.model, self.anchor, target_id)
            out += self.room.handle(data, MOCK)
        return self.real_only(out)


def registry_origin(value):
    url = urlsplit(value)
    if (url.scheme != "https" or not url.hostname or url.username is not None
            or url.path.rstrip("/") not in ("", "/v1/rooms") or url.query or url.fragment):
        raise argparse.ArgumentTypeError("expected an HTTPS origin or /v1/rooms URL")
    return "https://" + url.netloc


def publish(args, room, stop):
    try:
        relay.keep_listed(args.list_server, room.name, args.port, room, stop)
    finally:
        error = relay.announce(args.list_server, "/v1/remove", {"port": args.port})
        if error is not None:
            print("Could not remove mock room:", error, flush=True)


def serve(args, peer=None):
    room = relay.Relay(args.password, name=args.name,
                       log=lambda msg: print(time.strftime("%H:%M:%S"), msg, flush=True))
    guest = StaticGuest(room, args.model, args.distance, args.hz, args.mock_host)
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as sock:
        sock.bind((args.bind, args.port))
        sock.settimeout(min(0.05, 1.0 / args.hz))
        print("Mock relay listening on {}:{} UDP, protocol {}".format(
            args.bind, args.port, relay.VERSION), flush=True)
        print("Join in Story Mode, stand on flat ground, and look for MockStatic.", flush=True)
        if args.mock_host:
            guest.tick()  # take the host seat before accepting real players
            print("Mock host mode: set HostWorld=No in the client before joining.", flush=True)
        stop = threading.Event()
        listing = None
        if args.public:
            listing = threading.Thread(target=publish, args=(args, room, stop), daemon=True)
        try:
            if peer is not None:
                peer.start(stop)
            if listing is not None:
                listing.start()
            while not stop.is_set():
                if peer is not None and peer.voice is not None and peer.voice.poll() is not None:
                    raise RuntimeError("Mumble exited. Closing the room to release the voice endpoint.")
                out = []
                try:
                    data, addr = sock.recvfrom(2048)
                    out = guest.handle(data, addr)
                except (socket.timeout, ConnectionResetError):
                    pass
                for packet, target in out + guest.tick():
                    try:
                        sock.sendto(packet, target)
                    except OSError:
                        pass
        except KeyboardInterrupt:
            print("\nMock server stopped.", flush=True)
        finally:
            stop.set()
            if listing is not None and listing.ident is not None:
                listing.join(timeout=22)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--mumble", action="store_true", help="start private Mumble voice inside the WebRTC session")
    parser.add_argument("--webrtc", action="store_true", help="host a WebRTC mock via the bundled Linux peer (implies --mock-host)")
    parser.add_argument("--bind", default="127.0.0.1")
    parser.add_argument("--port", type=int, default=27460)
    parser.add_argument("--password", help="prompted when public, defaults to mock-test locally")
    parser.add_argument("--public", action="store_true", help="publish this mock room online")
    parser.add_argument("--name", default="RDR2 Mock - Static Player")
    parser.add_argument("--list-server", type=registry_origin,
                        default="https://192.144.12.248", help="HTTPS registry origin or /v1/rooms URL")
    parser.add_argument("--model", default="cs_charlessmith")
    parser.add_argument("--distance", type=float, default=5.0)
    parser.add_argument("--hz", type=int, default=20)
    parser.add_argument("--mock-host", action="store_true", help="join as a synthetic host before the real guest")
    args = parser.parse_args()
    if not (1 <= args.port <= 65535 and 1 <= args.hz <= 60 and 1 <= args.distance <= 30):
        parser.error("port must be 1..65535, hz 1..60, distance 1..30 metres")
    if args.mumble and not args.webrtc:
        parser.error("--mumble requires --webrtc")
    if args.webrtc:
        if args.bind != "127.0.0.1" or args.port != 27460:
            parser.error("--webrtc uses 127.0.0.1:27460 internally. Omit --bind and --port.")
        args.mock_host = True
        if args.public and (not args.name.strip() or len(args.name) > 32 or not args.name.isprintable()):
            parser.error("public room name must be 1..32 printable characters")
        if args.password is None:
            args.password = getpass.getpass("Invite password (12+ characters, blank for private invite only): ")
        if (args.public or args.password) and not 12 <= len(args.password) <= 128:
            parser.error("use a 12..128 character password for protected rooms")
    elif args.public:
        try:
            address = ipaddress.IPv4Address(args.bind)
        except ValueError:
            parser.error("--public requires an IPv4 bind address")
        if address.is_loopback or args.port < 1024:
            parser.error("--public requires a non-loopback IPv4 --bind and port 1024..65535")
        if not args.name.strip() or len(args.name) > 32:
            parser.error("public room name must be 1..32 characters")
        if args.password is None:
            args.password = getpass.getpass("Room password (12+ characters): ")
    elif args.password is None:
        args.password = "mock-test"
    if args.bind != "127.0.0.1" and (args.password == "mock-test" or len(args.password) < 12):
        parser.error("non-loopback binding requires a private password of at least 12 characters")
    try:
        args.model.encode("ascii")
    except UnicodeEncodeError:
        parser.error("model must be an ASCII RDR2 model name")
    if args.public or args.webrtc:
        signal.signal(signal.SIGTERM, lambda *_: sys.exit(0))
    if args.webrtc:
        from mock_webrtc import MockPeer
        peer = MockPeer(args)
        # WebRTC advertises through signaling only. Never publish the UDP socket.
        args.public = False
        args.password = peer.game_password
        try:
            if args.mumble:
                # Do not forward guests to an unrelated local Mumble instance.
                for kind in (socket.SOCK_STREAM, socket.SOCK_DGRAM):
                    with socket.socket(socket.AF_INET, kind) as check:
                        if kind == socket.SOCK_STREAM:
                            check.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
                        try:
                            check.bind((args.bind, 64738))
                        except OSError as exc:
                            raise RuntimeError("Port 64738 is busy. Check existing Mumble services.") from exc
            with relay.voice_room(args.bind, 64738 if args.mumble else None, args.password, args.port) as voice:
                peer.voice = voice
                if voice is not None:
                    peer.wait_for_voice()
                try:
                    serve(args, peer)
                finally:
                    peer.close()
        except (OSError, RuntimeError, subprocess.SubprocessError) as exc:
            sys.exit("WebRTC mock: " + str(exc))
        if peer.error:
            sys.exit(peer.error)
    else:
        serve(args)


if __name__ == "__main__":
    main()
