"""Tests for relay.py's routing (no sockets)."""
import hashlib
import hmac
import struct
import unittest
from unittest.mock import patch
import argparse
import threading

import relay as R


class VoiceControlTests(unittest.TestCase):
    def test_override(self):
        for mode, flags, expected in [
            ("on", [], 64738), ("off", ["--mumble", "--mumble-port", "64000"], None),
            ("on", ["--mumble", "--mumble-port", "64000"], 64000),
            ("", ["--mumble"], 64738), ("", [], None)
        ]:
            with patch.dict(R.os.environ, RDR2COOP_MUMBLE=mode), \
                    patch("sys.argv", ["relay.py", "--password", "test"] + flags), \
                    patch("signal.signal"), patch.object(R, "serve") as serve:
                R.main()
                self.assertEqual(serve.call_args[0][7], expected)

    @unittest.skipUnless(R.os.name == "posix", "systemd helper")
    def test_voice_dropin(self):
        from pathlib import Path
        import tempfile
        import subprocess
        with tempfile.TemporaryDirectory() as folder:
            script = Path(__file__).with_name("voice-control.sh").read_text()
            script = script.replace("/etc/systemd/system/", "./").replace("/run/rdr2coop-voice.lock", "lock")
            mock = """
id() { echo 0; }
command() { return 0; }
openssl() { :; }
sleep() { :; }
systemctl() {
  echo "$@" >> calls
  case "$1" in
    is-active) case "$3" in mumble-server.service) test -f standalone;; *) test -f active;; esac;;
    restart) if [ -f fail ]; then rm fail; return 1; fi;;
    show) echo '--port 27460';;
    daemon-reload) return 0;;
    *) exit 99;;
  esac
}
"""
            root = Path(folder)
            helper = root / "helper.sh"
            helper.write_text(mock + script)
            def run(arg, expected):
                result = subprocess.run(["sh", helper, arg], cwd=folder)
                self.assertEqual(result.returncode, expected)
            run("status", 31)
            (root / "standalone").touch()
            run("on", 33)
            (root / "standalone").unlink()
            run("on", 30)
            run("status", 30)
            self.assertNotIn("restart", (root / "calls").read_text())
            config = root / "rdr2coop-relay.service.d/60-rdr2coop-voice.conf"
            self.assertIn("SystemCallFilter=sched_setscheduler", config.read_text())
            (root / "active").touch()
            (root / "fail").touch()
            run("off", 26)
            run("status", 30)
            run("off", 31)
            run("status", 31)
            self.assertEqual((root / "calls").read_text().count("restart rdr2coop-relay.service"), 3)


class Clock:
    def __init__(self):
        self.t = 1000.0

    def __call__(self):
        return self.t


def hello(name, prefer_host=False, version=R.VERSION):
    return R.header(R.HELLO, 0, 0) + struct.pack("<iB", version, 1 if prefer_host else 0) + R.short_string(name.encode())


def auth(nonce, password="pw"):
    return R.header(R.AUTH, 0, 0) + hmac.new(password.encode(), nonce, hashlib.sha256).digest()


def roster(pkt):
    n, pos, out = pkt[7], 8, []
    for _ in range(n):
        pid, role = pkt[pos], pkt[pos + 1]
        name, pos = R.read_string(pkt, pos + 2)
        out.append((pid, role, name))
    return out


class RelayTest(unittest.TestCase):
    def setUp(self):
        self.clock = Clock()
        self.r = R.Relay("pw", clock=self.clock, log=lambda m: None)

    def join(self, name, addr, prefer_host=False, password="pw"):
        out = self.r.handle(hello(name, prefer_host), addr)
        self.assertEqual(out[0][0][4], R.CHALLENGE)
        nonce = out[0][0][7:]
        return self.r.handle(auth(nonce, password), addr)

    def welcome_of(self, out, addr):
        pkt = next(p for p, a in out if a == addr and p[4] == R.WELCOME)
        version, my_id, host_id = struct.unpack_from("<iBB", pkt, 7)
        self.assertEqual(version, 14)
        return my_id, host_id

    def test_first_in_hosts_others_guest(self):
        a, b = ("1.1.1.1", 5000), ("2.2.2.2", 5000)
        out = self.join("Alice", a)
        self.assertEqual(self.welcome_of(out, a), (1, 1))
        out = self.join("Friend", b)
        self.assertEqual(self.welcome_of(out, b), (2, 1))
        r = roster(next(p for p, to in out if to == a and p[4] == R.ROSTER))
        self.assertEqual(r, [(1, R.HOST, "Alice"), (2, R.GUEST, "Friend")])

    def test_join_log_names_the_mod_build(self):
        lines = []
        r = R.Relay("pw", clock=self.clock, log=lines.append)
        a, b = ("1.1.1.1", 5000), ("2.2.2.2", 5000)
        out = r.handle(hello("Al", True) + R.short_string(b"0.9.0-beta.7 net9"), a)   # mods from 0.9.0-beta.7 add their build
        r.handle(auth(out[0][0][7:]), a)
        out = r.handle(hello("Bo"), b)                                                  # older mods don't
        r.handle(auth(out[0][0][7:]), b)
        self.assertTrue(any("Al joined as host" in l and "mod 0.9.0-beta.7 net9" in l for l in lines), lines)
        self.assertTrue(any("Bo joined as guest" in l and "mod older than 0.9.0-beta.7" in l for l in lines), lines)

    def test_wrong_password_and_strangers(self):
        a = ("1.1.1.1", 5000)
        out = self.join("Bad", a, password="nope")
        self.assertEqual(out[0][0][4], R.REJECT)
        self.assertEqual(self.r.players, {})
        state = R.header(R.STATE, 0, R.BROADCAST) + b"x" * 40
        self.assertEqual(self.r.handle(state, ("9.9.9.9", 1)), [], "unknown senders are ignored")
        self.assertEqual(self.r.handle(b"junk", a), [])

    def test_auth_without_challenge_or_replayed(self):
        a = ("1.1.1.1", 5000)
        self.assertEqual(self.r.handle(auth(b"0" * 16), a), [])
        out = self.r.handle(hello("x"), a)
        nonce = out[0][0][7:]
        self.r.handle(auth(nonce), a)
        b = ("6.6.6.6", 1)
        self.assertEqual(self.r.handle(auth(nonce), b), [], "a captured Auth is useless from elsewhere")

    def test_challenge_is_not_an_amplifier(self):
        h = hello("someone")
        out = self.r.handle(h, ("3.3.3.3", 1))
        self.assertLessEqual(len(out[0][0]), len(h) + 16)

    def test_version_mismatch(self):
        self.assertEqual(R.VERSION, 14)
        for version in (2, 13, 15):
            with self.subTest(version=version):
                out = self.r.handle(hello("incompatible", version=version), ("1.1.1.1", 1))
                self.assertEqual(out[0][0][4], R.REJECT)
                self.assertIn(b"version mismatch: server 14", out[0][0])
        self.assertEqual(self.r.players, {})
        self.assertEqual(self.welcome_of(self.join("current", ("1.1.1.1", 1)), ("1.1.1.1", 1)), (1, 1))

    def test_routing_and_sender_stamping(self):
        h, g1, g2 = ("1.1.1.1", 1), ("2.2.2.2", 2), ("3.3.3.3", 3)
        self.join("Host", h); self.join("G1", g1); self.join("G2", g2)
        state = R.header(R.STATE, 99, R.BROADCAST) + b"s" * 40   # forged sender 99
        out = self.r.handle(state, g1)
        self.assertEqual(sorted(a for _, a in out), sorted([h, g2]))
        self.assertTrue(all(p[5] == 2 for p, _ in out), "sender stamped as G1's real id")

        world = R.header(R.WORLD, 0, R.BROADCAST) + b"w" * 100
        self.assertEqual(sorted(a for _, a in self.r.handle(world, h)), sorted([g1, g2]))
        self.assertEqual(sorted(a for _, a in self.r.handle(world, g1)), sorted([h, g2]),
                         "any game can run its own area and share it")

        hit_to_host = R.header(R.HIT, 0, 1) + b"h" * 12
        self.assertEqual([a for _, a in self.r.handle(hit_to_host, g2)], [h], "hit goes to the owner named in to")
        hit_to_g2 = R.header(R.HIT, 0, 3) + b"h" * 12
        out = self.r.handle(hit_to_g2, g1)
        self.assertEqual([a for _, a in out], [g2], "guest-owned NPCs can be hit too")
        self.assertEqual(out[0][0][5], 2, "stamped with the shooter")
        self.assertEqual(self.r.handle(R.header(R.HIT, 0, 1) + b"h" * 12, h), [], "not to yourself")
        self.assertEqual(self.r.handle(R.header(R.HIT, 0, 77) + b"h" * 12, h), [], "unknown target dropped")

        action = R.header(R.ACTION, 0, 1) + b"a" * 7
        self.assertEqual([a for _, a in self.r.handle(action, g1)], [h], "actions go to the owner named in to")
        notice_one = R.header(R.NOTICE, 0, 2) + b"\x00\x02\x00hi"
        self.assertEqual([a for _, a in self.r.handle(notice_one, h)], [g1], "a notice for one player")
        notice_all = R.header(R.NOTICE, 0, R.BROADCAST) + b"\x00\x02\x00hi"
        self.assertEqual(sorted(a for _, a in self.r.handle(notice_all, h)), sorted([g1, g2]), "news for everyone else")
        objectives = R.header(R.OBJECTIVES, 0, R.BROADCAST) + bytes((0,))
        self.assertEqual(sorted(a for _, a in self.r.handle(objectives, h)), sorted([g1, g2]), "objectives to everyone else")

    def test_party_goes_to_everyone_else(self):
        h, g1, g2 = ("1.1.1.1", 1), ("2.2.2.2", 2), ("3.3.3.3", 3)
        self.join("Host", h); self.join("G1", g1); self.join("G2", g2)
        party = R.header(R.PARTY, 0, R.BROADCAST) + bytes((1,)) + b"\x07\x00\x00\x00" + bytes((0,)) + b"\x00\x00\x00\x00"
        out = self.r.handle(party, h)
        self.assertEqual(sorted(a for _, a in out), sorted([g1, g2]))
        self.assertTrue(all(p[5] == 1 for p, _ in out))

    def test_full_room(self):
        for i in range(4):
            self.join(f"P{i}", (f"10.0.0.{i}", 1))
        out = self.join("Fifth", ("10.0.0.9", 1))
        self.assertEqual(out[0][0][4], R.REJECT)

    def test_host_leaves_preferred_guest_takes_over(self):
        h, g1, g2 = ("1.1.1.1", 1), ("2.2.2.2", 2), ("3.3.3.3", 3)
        self.join("Host", h); self.join("G1", g1); self.join("Alice", g2, prefer_host=True)
        out = self.r.handle(R.header(R.BYE, 0, 0), h)
        r = roster(out[0][0])
        self.assertEqual(r, [(2, R.GUEST, "G1"), (3, R.HOST, "Alice")])
        self.assertEqual(sorted(a for _, a in out), sorted([g1, g2]))

    def test_host_leaves_oldest_guest_takes_over(self):
        h, g1, g2 = ("1.1.1.1", 1), ("2.2.2.2", 2), ("3.3.3.3", 3)
        self.join("Host", h); self.join("G1", g1); self.join("G2", g2)
        self.clock.t += 5
        self.r.handle(R.header(R.STATE, 0, R.BROADCAST) + b"s", g1)
        self.r.handle(R.header(R.STATE, 0, R.BROADCAST) + b"s", g2)
        self.clock.t += 6        # host silent for 11 s
        out = self.r.expire()
        self.assertEqual(roster(out[0][0])[0], (2, R.HOST, "G1"))

    def test_lost_welcome_is_resent(self):
        a = ("1.1.1.1", 1)
        self.join("Alice", a)
        out = self.r.handle(hello("Alice"), a)
        self.assertEqual(out[0][0][4], R.WELCOME)

    def test_repeat_hello_same_nonce(self):
        a = ("1.1.1.1", 1)
        n1 = self.r.handle(hello("A"), a)[0][0][7:]
        self.clock.t += 2
        n2 = self.r.handle(hello("A"), a)[0][0][7:]
        self.assertEqual(n1, n2, "a repeated Hello gets the same challenge")
        self.assertEqual(self.welcome_of(self.r.handle(auth(n1), a), a), (1, 1), "the first challenge's answer is accepted")
        b = ("2.2.2.2", 2)
        m1 = self.r.handle(hello("B"), b)[0][0][7:]
        self.clock.t += 11
        m2 = self.r.handle(hello("B"), b)[0][0][7:]
        self.assertNotEqual(m1, m2, "after the challenge expired: a new one")

    def test_keepalive_hellos_keep_a_silent_player(self):
        a, b = ("1.1.1.1", 1), ("2.2.2.2", 2)
        self.join("A", a); self.join("B", b)
        state = R.header(R.STATE, 0, R.BROADCAST) + b"s" * 40
        for _ in range(30):   # A's game is paused: its link sends only Hellos, once a second
            self.clock.t += 1
            self.assertEqual(self.r.handle(hello("A"), a)[0][0][4], R.WELCOME)
            self.r.handle(state, b)
            self.assertEqual(self.r.expire(), [])
        self.assertEqual(len(self.r.players), 2)
        self.clock.t += 11
        self.r.handle(state, b)
        out = self.r.expire()
        self.assertEqual(roster(out[0][0]), [(2, R.HOST, "B")], "11 s of silence: A dropped, B told")

    def drop_host_by_timeout(self, b):
        state = R.header(R.STATE, 0, R.BROADCAST) + b"s" * 40
        self.clock.t += 5; self.r.handle(state, b)
        self.clock.t += 6; self.r.expire()   # the host silent 11 s: dropped, b stands in

    def test_prefer_host_gets_role_back_on_rejoin(self):
        a, b = ("1.1.1.1", 1), ("2.2.2.2", 2)
        self.join("Host", a, prefer_host=True); self.join("Friend", b)
        self.drop_host_by_timeout(b)
        self.assertEqual(self.r.host().name, "Friend")
        back = ("1.1.1.1", 3)   # same machine, a new socket
        out = self.join("Host", back, prefer_host=True)
        self.assertEqual(self.welcome_of(out, back), (1, 1), "the host gets its role back")
        r = roster(next(p for p, to in out if to == b and p[4] == R.ROSTER))
        self.assertEqual(r, [(1, R.HOST, "Host"), (2, R.GUEST, "Friend")])

    def test_prefer_host_is_a_guest_on_a_first_join(self):
        self.join("Host", ("1.1.1.1", 1))
        c = ("3.3.3.3", 3)
        self.assertEqual(self.welcome_of(self.join("Newcomer", c, prefer_host=True), c), (2, 1), "someone else's room: a guest")

    def test_prefer_host_does_not_take_from_a_preferring_stand_in_or_late(self):
        a, b = ("1.1.1.1", 1), ("2.2.2.2", 2)
        self.join("Host", a, prefer_host=True); self.join("Alice", b, prefer_host=True)
        self.drop_host_by_timeout(b)
        self.assertEqual(self.welcome_of(self.join("Host", a, prefer_host=True), a), (1, 2), "a stand-in who prefers hosting too keeps it")
        self.r = R.Relay("pw", clock=self.clock, log=lambda m: None)
        self.join("Host", a, prefer_host=True); self.join("Friend", b)
        self.drop_host_by_timeout(b)
        self.clock.t += 121
        self.r.handle(R.header(R.STATE, 0, R.BROADCAST) + b"s" * 40, b); self.r.expire()
        self.assertEqual(self.welcome_of(self.join("Host", a, prefer_host=True), a), (1, 2), "two minutes later: the stand-in keeps it")

    def test_status_file(self):
        import json, os, tempfile
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        path = os.path.join(temp.name, "status.json")
        R.write_status(path, self.r, 123.0, 456.0)
        with open(path, encoding="utf-8") as f:
            st = json.load(f)
        self.assertEqual((st["players"], st["names"], st["empty_since"], st["updated"]), (0, [], 123.0, 456.0))
        self.join("Arthur", ("10.0.0.2", 5000))
        R.write_status(path, self.r, None, 457.0)
        with open(path, encoding="utf-8") as f:
            st = json.load(f)
        self.assertEqual((st["players"], st["names"], st["empty_since"]), (1, ["Arthur"], None))

    def test_ids_reused_after_leaving(self):
        a, b = ("1.1.1.1", 1), ("2.2.2.2", 2)
        self.join("A", a); self.join("B", b)
        self.r.handle(R.header(R.BYE, 0, 0), a)
        out = self.join("C", ("3.3.3.3", 3))
        self.assertEqual(self.welcome_of(out, ("3.3.3.3", 3))[0], 1)

    def test_spoofed_hello_flood_is_bounded(self):
        for i in range(2000):
            self.r.handle(hello(f"x{i}"), (f"10.{i // 250}.{i % 250}.1", 5000 + i))
        self.assertLessEqual(len(self.r.pending), R.MAX_PENDING)
        self.assertLessEqual(len(self.r.hello_times), R.MAX_HELLO_ADDRESSES)
        self.clock.t += 60
        self.r.expire()
        self.assertEqual(len(self.r.pending), 0, "expired logins go")
        self.assertEqual(len(self.r.hello_times), 0, "old rate-limit entries go")
        h = ("1.1.1.1", 1)
        self.join("Host", h)
        self.assertTrue(any(p.name == "Host" for p in self.r.players.values()), "real players still get in")

    def test_browser_query_answered_only_when_padded(self):
        self.join("Host", ("1.1.1.1", 1))
        self.assertEqual(self.r.handle(R.QUERY + bytes(20), ("9.9.9.9", 5)), [], "short query: no answer (amplification)")
        q = R.QUERY + bytes(R.QUERY_SIZE - 4)
        [(ans, to)] = self.r.handle(q, ("9.9.9.9", 5))
        self.assertEqual(to, ("9.9.9.9", 5))
        self.assertLessEqual(len(ans), len(q), "answer never bigger than the question")
        version, players, most = struct.unpack_from("<iBB", ans, 4)
        name, end = R.read_string(ans, 10)
        self.assertEqual((ans[:4], version, players, most, name), (R.ANSWER, R.VERSION, 1, 4, "RDR2 Co-op server"))
        self.assertEqual(ans[end:], b"\x01")
        [(open_ans, _)] = R.Relay("").handle(q, ("9.9.9.9", 5))
        _, end = R.read_string(open_ans, 10)
        self.assertEqual(open_ans[end:], b"\x00")

    def test_login_cooldown(self):
        ip = "10.0.0.3"
        active, other = (ip, 1), (ip, 2)
        self.join("A", active)
        pending = self.r.handle(hello("B"), other)[0][0][7:]
        for duration in (900, 3600):
            for i in range(1, 11):
                reply = self.join("Guest", (ip, 100 + i), password="bad")[0][0]
                self.assertEqual(reply[4], R.REJECT)
                if i < 5:
                    self.assertIn(b"wrong password", reply)
                if i == 5 and duration == 900:
                    self.assertIn(b"Retry in 5s", self.r.handle(auth(pending), other)[0][0])
                if 5 <= i < 10:
                    self.assertIn(b"Retry in 5s", reply)
                    self.clock.t += 5
            self.clock.t += .25
            self.assertIn(f"Retry in {duration}s".encode(), self.r.handle(hello("B"), other)[0][0])
            answer = self.r.handle(R.QUERY + bytes(R.QUERY_SIZE - 4), other)[0][0]
            self.assertEqual(struct.unpack("<I", answer[-4:])[0], duration)
            if duration == 900:
                self.assertEqual(self.r.handle(hello("A"), active)[0][0][4], R.WELCOME)
                self.join("C", ("10.0.0.4", 1))
            self.clock.t += duration - .25
            self.r.expire()
        self.join("B", other)
        self.assertNotIn(ip, self.r.login_history)

    def test_login_window_and_reset(self):
        self.r = R.Relay("pw", self.clock, lambda _: None, max_login_attempts=2, login_window=20, login_ban_duration=45)
        addr = ("10.0.0.3", 1)
        self.join("A", addr, password="bad")
        self.clock.t += 20
        self.assertIn(b"wrong password", self.join("A", addr, password="bad")[0][0])
        self.join("B", (addr[0], 2))
        self.assertIn(b"wrong password", self.join("A", addr, password="bad")[0][0])
        self.assertIn(b"Retry in 45s", self.join("A", addr, password="bad")[0][0])
        self.clock.t += 3645
        self.r.expire()
        self.assertFalse(self.r.login_history)

    def test_hello_flood_is_rate_limited(self):
        outs = [self.r.handle(hello("spam"), ("4.4.4.4", p)) for p in range(30)]
        self.assertEqual(sum(1 for o in outs if o), 20)
        self.assertEqual(len(self.r.hello_times["4.4.4.4"]), R.MAX_HELLOS)
        self.clock.t += 9
        self.assertTrue(self.r.rate_limited("4.4.4.4", self.clock()))
        self.clock.t += 1
        self.assertFalse(self.r.rate_limited("4.4.4.4", self.clock()))


if __name__ == "__main__":
    unittest.main()

class PublicListingTest(unittest.TestCase):
    def test_validate_public_ipv4(self):
        self.assertEqual(R.public_ipv4("144.31.11.144"), "144.31.11.144")
        for value in ("::1", "127.0.0.1", "192.168.1.1", "100.64.0.1", "224.0.0.1", "0.0.0.0", "not-an-ip"):
            with self.subTest(value=value), self.assertRaises(argparse.ArgumentTypeError):
                R.public_ipv4(value)

    def test_announce_explicit_ipv4(self):
        stop = threading.Event()
        stop.set()
        with patch.object(R, "announce", return_value=None) as announce:
            R.keep_listed("https://registry.example", "room", 27460, R.Relay("pw"), stop, "144.31.11.144")
        body = announce.call_args[0][2]
        self.assertEqual(body["ipv4"], "144.31.11.144")
        self.assertEqual(body["version"], R.VERSION)
        self.assertTrue(body["hasPassword"])

    def test_remove_explicit_ipv4(self):
        with patch.object(R.threading, "Thread"), patch.object(R, "run"), patch.object(R, "announce") as announce:
            R.serve(27460, "pw", list_server="https://registry.example", public_ip="144.31.11.144")
        announce.assert_called_once_with("https://registry.example", "/v1/remove", {"port": 27460, "ipv4": "144.31.11.144"})

    def test_default_listing_unchanged(self):
        self.assertEqual(R.listing_address({"port": 27460}), {"port": 27460})
