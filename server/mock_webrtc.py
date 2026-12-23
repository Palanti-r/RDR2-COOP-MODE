"""WebRTC host adapter for mock_server.py. Uses the same peer protocol as OnlinePage.cs."""
import base64
import hashlib
import os
from pathlib import Path
import secrets
import socket
import subprocess
import time
import threading


def encode(data):
    return base64.urlsafe_b64encode(data).decode("ascii").rstrip("=")


def room_key(token, password):
    if not password:
        return token
    return encode(hashlib.pbkdf2_hmac("sha256", password.encode("utf-8"),
                                      ("coop-v1:" + token).encode("ascii"), 600000, 16))


class MockPeer:
    def __init__(self, args):
        self.token = encode(secrets.token_bytes(16))
        key = room_key(self.token, args.password)
        self.game_password = hashlib.sha256(("coop-game:" + key).encode("ascii")).hexdigest()[:32].upper()
        metadata = self.token + " 1 " + encode(args.name.strip().encode("utf-8")) if args.public else "-"
        self.input = (key + "\n" + metadata + "\n").encode("ascii")
        self.origin = "wss://" + args.list_server[len("https://"):]
        self.process = self.reader = self.error = None
        self.closing = threading.Event()
        self.voice = None

    def wait_for_voice(self):
        # The Go host connects to this local TCP endpoint for each voice stream.
        deadline = time.monotonic() + 10
        while self.voice.poll() is None and time.monotonic() < deadline:
            try:
                with socket.create_connection(("127.0.0.1", 64738), timeout=0.25):
                    print("Mumble ready on loopback. Guests connect through WebRTC.", flush=True)
                    return
            except OSError:
                time.sleep(0.1)
        raise RuntimeError("Mumble could not start. Check mumble-server 1.5 and local port 64738.")

    def start(self, stop):
        binary = Path(__file__).resolve().with_name("RDR2CoopPeer")
        if not binary.is_file():
            raise FileNotFoundError("missing RDR2CoopPeer. From server/ run: "
                                    "(cd ../p2p && go build -mod=readonly -o ../server/RDR2CoopPeer .)")
        mode = "voice" if self.voice is not None else "silent"
        print("WebRTC signaling:", self.origin, mode, flush=True)
        self.process = subprocess.Popen([str(binary), "host", mode], stdin=subprocess.PIPE,
                                        stdout=subprocess.PIPE, env=dict(os.environ, RDR2COOP_SIGNAL_URL=self.origin))
        self.process.stdin.write(self.input)
        self.process.stdin.flush()
        self.reader = threading.Thread(target=self.monitor, args=(stop,), daemon=True)
        self.reader.start()

    def monitor(self, stop):
        try:
            for raw in self.process.stdout:
                event = raw.decode("ascii", "replace").strip()
                if self.closing.is_set():
                    return
                if event == "ready":
                    print("Room ready. Invite: R2-" + self.token, flush=True)
                elif event in ("offline", "upgrade", "missing"):
                    self.error = "WebRTC signaling " + event + ". Check the listener and WebSocket support."
                    return
                elif event in ("turn", "direct", "relayed", "connected", "disconnected",
                               "timeout", "failed", "invalid", "full", "game-error"):
                    print("WebRTC:", "TURN available" if event == "turn" else event.upper(), flush=True)
        finally:
            if not self.closing.is_set():
                self.error = self.error or "WebRTC peer stopped unexpectedly."
                stop.set()

    def close(self):
        self.closing.set()
        if self.process is None:
            return
        try:
            self.process.stdin.close()
        except BrokenPipeError:
            pass
        try:
            self.process.wait(timeout=3)
        except subprocess.TimeoutExpired:
            self.process.kill()
            self.process.wait()
        if self.reader is not None:
            self.reader.join(timeout=2)
        self.process.stdout.close()
