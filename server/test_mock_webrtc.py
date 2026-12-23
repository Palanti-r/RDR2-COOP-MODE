import unittest
from unittest.mock import patch

import mock_server
import mock_webrtc


class WebRTCTests(unittest.TestCase):
    def test_launcher_vector(self):
        self.assertEqual(mock_webrtc.room_key("A" * 22, "TEST"), "1I4D1qDYEMeHtNNRfqUCRg")

    def test_public_signaling_only(self):
        with patch("sys.argv", ["mock_server.py", "--webrtc", "--public", "--name", "SUPERTEST"]), \
             patch("getpass.getpass", return_value="example-test-only"), \
             patch.object(mock_server, "serve") as serve:
            mock_server.main()
        args, peer = serve.call_args.args
        self.assertTrue(args.mock_host)
        self.assertFalse(args.public)
        self.assertEqual((args.bind, args.port), ("127.0.0.1", 27460))
        self.assertEqual(peer.origin, "wss://192.144.12.248")
        key, listing = peer.input.decode().splitlines()
        self.assertNotEqual(key, peer.token)
        self.assertEqual(listing, peer.token + " 1 U1VQRVJURVNU")
        self.assertEqual(args.password, peer.game_password)

    def test_guards(self):
        for extra in (["--bind", "0.0.0.0"], ["--port", "12345"], ["--public", "--password", ""]):
            with patch("sys.argv", ["mock_server.py", "--webrtc"] + extra), patch("sys.stderr"):
                with self.assertRaises(SystemExit):
                    mock_server.main()

    def test_voice_requires_webrtc(self):
        with patch("sys.argv", ["mock_server.py", "--mumble"]), patch("sys.stderr"):
            with self.assertRaises(SystemExit):
                mock_server.main()

    def test_voice_uses_session_credentials(self):
        with patch("sys.argv", ["mock_server.py", "--webrtc", "--mumble", "--password", ""]), \
             patch("socket.socket"), patch.object(mock_server.relay, "voice_room") as voice, \
             patch.object(mock_webrtc.MockPeer, "wait_for_voice") as ready, \
             patch.object(mock_server, "serve") as serve:
            mock_server.main()
        args, peer = serve.call_args.args
        voice.assert_called_once_with("127.0.0.1", 64738, peer.game_password, 27460)
        self.assertIs(peer.voice, voice.return_value.__enter__.return_value)
        ready.assert_called_once()
        voice.return_value.__exit__.assert_called_once()
