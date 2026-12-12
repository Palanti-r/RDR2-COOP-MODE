"""Run after building the net9.0 voice helper and C# relay in Release.
Requires OpenSSL and Mumble 1.5 on PATH. Only uses loopback.
"""
import base64
import hashlib
import hmac
from pathlib import Path
import socket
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
                self.assertNotEqual(probe(voice, game, "wrong"), 0)
                self.assertNotEqual(probe(voice, game, "test-only", "remote"), 0)
            finally:
                server.terminate()
                self.assertEqual(server.wait(timeout=10), 0)
            with self.assertRaises(OSError):
                socket.create_connection((HOST, voice), timeout=.5)
            self.assertNotEqual(probe(voice, game, "test-only"), 0)

    def test_python(self):
        self.exercise([sys.executable, str(ROOT / "server/relay.py")])

    def test_csharp(self):
        self.exercise(["dotnet", str(SERVER)])


if __name__ == "__main__":
    unittest.main()
