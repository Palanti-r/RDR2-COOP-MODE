"""Protocol-level tests; run from server/: python -m unittest test_mock_server."""
import argparse
import hashlib
import hmac
import struct
import unittest
from unittest.mock import Mock, patch

import mock_server

import relay
from mock_server import StaticGuest, MOCK, STATE_SIZE, state_packet


class MockTests(unittest.TestCase):
    def setUp(self):
        self.now = 100.0
        self.room = relay.Relay("test", clock=lambda: self.now, log=lambda _: None)
        self.guest = StaticGuest(self.room)
        self.addr = ("127.0.0.1", 54321)
        hello = relay.header(relay.HELLO, 0, relay.BROADCAST)
        hello += struct.pack("<iB", relay.VERSION, 1) + relay.short_string(b"Real")
        challenge = self.guest.handle(hello, self.addr)[0][0]
        mac = hmac.new(b"test", challenge[7:], hashlib.sha256).digest()
        self.guest.handle(relay.header(relay.AUTH, 0, relay.BROADCAST) + mac, self.addr)

    def send(self, pos, flags=0):
        data = bytearray(state_packet(1, 0, flags, 1, pos, 0))
        data[15] = flags
        return self.guest.handle(bytes(data), self.addr)

    def test_stationary_guest(self):
        self.assertNotIn(MOCK, self.room.players)
        self.send((100, 200, 30))
        self.assertEqual(self.room.host().addr, self.addr)
        self.assertEqual(self.room.players[MOCK].role, relay.GUEST)
        out = self.guest.tick()
        packet, addr = next((p, a) for p, a in out if p[4] == relay.STATE)
        self.assertEqual(addr, self.addr)
        self.assertEqual(len(packet), 7 + STATE_SIZE)
        self.assertEqual(packet[5], self.room.players[MOCK].id)
        self.assertEqual(struct.unpack_from("<3f", packet, 20), (105, 200, 30))
        self.assertEqual(struct.unpack_from("<3f", packet, 36), (0, 0, 0))
        self.assertEqual(packet[102], 255)
        self.send((200, 300, 30), 128)
        self.now += 0.1
        packet = next(p for p, _ in self.guest.tick() if p[4] == relay.STATE)
        self.assertEqual(struct.unpack_from("<3f", packet, 20), (105, 200, 30))
        self.assertEqual(packet[15], 128)
        self.assertEqual(struct.unpack_from("<I", packet, 7)[0], 2)

    def test_no_spawn_in_cutscene(self):
        self.send((100, 200, 30), 4)
        self.assertNotIn(MOCK, self.room.players)

    def test_leave_removes_guest(self):
        self.send((100, 200, 30))
        self.guest.handle(relay.header(relay.BYE, 0, relay.BROADCAST), self.addr)
        self.guest.tick()
        self.assertFalse(self.room.players)

    def test_mock_host_anchors_and_keeps_seat(self):
        room = relay.Relay("test", clock=lambda: self.now, log=lambda _: None)
        guest = StaticGuest(room, mock_host=True)
        guest.tick()
        self.assertEqual(room.host().addr, MOCK)
        self.now += relay.TIMEOUT_S + 1
        guest.tick()
        self.assertEqual(room.host().addr, MOCK)
        hello = relay.header(relay.HELLO, 0, relay.BROADCAST)
        hello += struct.pack("<iB", relay.VERSION, 0) + relay.short_string(b"Real")
        challenge = guest.handle(hello, self.addr)[0][0]
        mac = hmac.new(b"test", challenge[7:], hashlib.sha256).digest()
        guest.handle(relay.header(relay.AUTH, 0, relay.BROADCAST) + mac, self.addr)
        self.assertEqual(room.players[self.addr].role, relay.GUEST)
        guest.handle(state_packet(1, 0, 0, 1, (100, 200, 30), 0), self.addr)
        packet = next(p for p, _ in guest.tick() if p[4] == relay.STATE)
        self.assertEqual(struct.unpack_from("<3f", packet, 20), (105, 200, 30))
        self.assertEqual(packet[68], 0)  # mock host owns its own area
        guest.handle(relay.header(relay.BYE, 0, relay.BROADCAST), self.addr)
        guest.tick()
        self.assertEqual(len(room.players), 1)
        self.assertEqual(room.host().addr, MOCK)
        self.assertIsNone(guest.anchor)

    def test_timeout_removes_guest(self):
        self.send((100, 200, 30))
        self.now += relay.TIMEOUT_S + 1
        self.guest.tick()
        self.assertFalse(self.room.players)


class PublicMockTests(unittest.TestCase):
    def test_listing_uses_origin_and_removes_on_shutdown(self):
        origin = "https://192.144.12.248"
        args = argparse.Namespace(port=27460, list_server=mock_server.registry_origin(
            origin + "/v1/rooms"))
        room = relay.Relay("example-long-password", name="SUPERTEST")
        stop = Mock()
        stop.wait.side_effect = [False, True]
        with patch.object(relay, "announce", return_value=None) as post:
            mock_server.publish(args, room, stop)
        first, second, remove = post.call_args_list
        self.assertEqual(first, second)
        self.assertEqual(first[0], (origin, "/v1/announce", {
            "name": "SUPERTEST", "port": 27460, "players": 0,
            "max": relay.MAX_PLAYERS, "version": relay.VERSION, "hasPassword": True}))
        self.assertEqual(remove[0], (origin, "/v1/remove", {"port": 27460}))
        stop.wait.assert_called_with(60)

    def test_local_default(self):
        with patch("sys.argv", ["mock_server.py"]), patch.object(mock_server, "serve") as serve:
            mock_server.main()
        args = serve.call_args[0][0]
        self.assertFalse(args.public)
        self.assertEqual(args.bind, "127.0.0.1")
        self.assertEqual(args.password, "mock-test")

    def test_public_guards(self):
        for extra in ([], ["--bind", "0.0.0.0", "--password", "TEST"],
                      ["--bind", "0.0.0.0", "--port", "443"]):
            with patch("sys.argv", ["mock_server.py", "--public"] + extra), patch("sys.stderr"):
                with self.assertRaises(SystemExit):
                    mock_server.main()


if __name__ == "__main__":
    unittest.main()
