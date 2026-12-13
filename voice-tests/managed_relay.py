"""Run after building the net9.0 voice helper and C# relay in Release.
Requires OpenSSL and Mumble 1.5 on PATH. Only uses loopback.
"""
import base64
import hashlib
import hmac
from pathlib import Path
import socket
import threading
import subprocess
import sys
import tempfile
import time
import unittest

ROOT = Path(__file__).resolve().parents[1]
VOICE = ROOT / "voice/bin/Release/net9.0/RDR2CoopVoice.dll"
SERVER = ROOT / "server-csharp/bin/Release/net9.0/RDR2Coop.Server.dll"
HOST = "127.0.0.1"


def free_port():
    with socket.socket() as sock:
        sock.bind((HOST, 0))
        return sock.getsockname()[1]


def probe(port, game, password, mode="local"):
    key = hmac.new(password.encode(), f"RDR2Coop Voice {game}".encode(), hashlib.sha256).digest()
    secret = base64.b64encode(base64.b64encode(key)).decode()
    return subprocess.run(["dotnet", str(VOICE), "probe-" + mode],
                          input=f"{HOST}\n{port}\nProbe\n{secret}\n".encode(), timeout=8).returncode


class ManagedRelay(unittest.TestCase):
    def check_failure(self, port, expected):
        # Exercise the actual game/helper pipe. Leave stdin open during login.
        password = "wrong-private-room-secret"
        encoded = base64.b64encode(password.encode()).decode()
        with subprocess.Popen(["dotnet", str(VOICE), "local"], stdin=subprocess.PIPE,
                              stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True) as helper:
            watchdog = threading.Timer(12, helper.kill)
            watchdog.start()
            try:
                helper.stdin.write(f"{HOST}\n{port}\nPlayer-2\n{encoded}\n")
                helper.stdin.flush()
                lines = []
                for line in helper.stdout:
                    lines.append(line.strip())
                    if lines[-1] == "offline":
                        break
                self.assertEqual(lines[:2], ["starting", "checkpoint tcp"])
                self.assertEqual(lines[-1], "offline")
                self.assertTrue(lines[-2].startswith("fault " + expected + " "), lines)
                self.assertNotIn(password, str(lines))
                self.assertNotIn(encoded, str(lines))
            finally:
                watchdog.cancel()
                helper.kill()

    def exercise(self, command):
        game, voice = free_port(), free_port()
        while game == voice:
            voice = free_port()
        with tempfile.TemporaryDirectory() as folder:
            password = Path(folder) / "password"
            password.write_text("test-only\n")
            server = subprocess.Popen(command + ["--bind", HOST, "--port", str(game),
                                      "--password-file", str(password), "--mumble", "--mumble-port", str(voice)])
            try:
                for _ in range(100):
                    self.assertIsNone(server.poll())
                    try:
                        socket.create_connection((HOST, voice), timeout=.2).close()
                        break
                    except OSError:
                        time.sleep(.1)
                else:
                    self.fail("Mumble never listened")
                self.assertEqual(probe(voice, game, "test-only"), 0)
                self.check_failure(voice, "tls")
                self.assertNotEqual(probe(voice, game, "wrong"), 0)
                self.assertNotEqual(probe(voice, game, "test-only", "remote"), 0)
            finally:
                server.terminate()
                self.assertEqual(server.wait(timeout=10), 0)
            with self.assertRaises(OSError):
                socket.create_connection((HOST, voice), timeout=.5)
            self.assertNotEqual(probe(voice, game, "test-only"), 0)

    def test_closed_port(self):
        self.check_failure(free_port(), "tcp")

    def test_python(self):
        self.exercise([sys.executable, str(ROOT / "server/relay.py")])

    def test_csharp(self):
        self.exercise(["dotnet", str(SERVER)])


if __name__ == "__main__":
    unittest.main()
