"""Exercise release preparation and retries with a temporary Git remote and no GitHub credentials."""
import hashlib
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest
from zipfile import ZipFile

import windows_release as release


TOOLS = Path(__file__).resolve().parent


class WindowsReleaseTests(unittest.TestCase):
    def setUp(self):
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.root = Path(directory.name)
        original = Path.cwd()
        os.chdir(self.root)
        self.addCleanup(os.chdir, original)
        release.VERSION.write_text("1.0.0\n")
        release.README.write_text("![Version](https://img.shields.io/badge/version-1.0.0-8b221e)\n")
        release.CHANGELOG.parent.mkdir(parents=True)
        release.CHANGELOG.write_text("# Changes\n\n## Unreleased\n\n- Fix reconnect.\n\n## 1.0.0 (fork release, December)\n- First release.\n")
        protocol = Path("src/Net/RoomProbe.cs")
        protocol.parent.mkdir(parents=True)
        protocol.write_text("public const int Version = 14;")

    def test_master_channel(self):
        sha = "a" * 40
        folder = Path("release-assets")
        folder.mkdir()
        package = folder / "RDR2-COOP.zip"
        with ZipFile(package, "w") as archive:
            archive.writestr("RDR2-Coop/VERSION.txt", "1.0.0\n")
        digest = hashlib.sha256(package.read_bytes()).hexdigest()
        gh = self.root / "gh"
        gh.write_text("""#!/bin/bash
case "$1 $2" in
    'api '*) echo "$TIP" ;;
    'release view') [ -n "$STATE" ] || exit 1; echo "$STATE" ;;
    *) echo "$@" >> calls ;;
esac
""")
        gh.chmod(0o755)

        def publish(state, tip=sha, success=True):
            calls = folder / "calls"
            calls.write_text("")
            env = dict(os.environ, GITHUB_SHA=sha, GITHUB_REPOSITORY="test/repo",
                       PATH=f"{self.root}:{os.environ['PATH']}", STATE=state, TIP=tip)
            result = subprocess.run(["bash", TOOLS / "publish-master-build.sh"], env=env, capture_output=True)
            self.assertEqual(result.returncode == 0, success, result.stderr)
            return calls.read_text()

        self.assertIn("--prerelease --latest=false", publish(""))
        self.assertEqual((folder / "master-build.txt").read_text(), f"1.0.0 {sha} {digest}\n")
        calls = publish("true,false")
        self.assertLess(calls.index("upload master-build RDR2-COOP.zip"), calls.index("upload master-build master-build.txt"))
        self.assertEqual(publish("true,false", tip="b" * 40), "")
        self.assertEqual(publish("false,false", success=False), "")
        release.VERSION.write_text("1.0.1")
        self.assertEqual(publish("true,false", success=False), "")

    def test_successive_release_prs(self):
        for old, new in (("1.0.0", "1.0.1"), ("1.0.1", "1.0.2")):
            release.prepare(new, "Update the launcher." if new == "1.0.2" else "")
            self.assertEqual(release.publish_version(old), new)
            self.assertEqual(release.publish_version(new), "")
            self.assertIn(new, release.README.read_text())
        self.assertEqual(release.release_notes("1.0.1"), "- Fix reconnect.")
        self.assertEqual(release.release_notes("1.0.2"), "- Update the launcher.")
        self.assertIn("## Unreleased\n\n## 1.0.2", release.CHANGELOG.read_text())

    def test_prepare_from_repository_metadata(self):
        for path in (release.VERSION, release.README, release.CHANGELOG, Path("src/Net/RoomProbe.cs")):
            shutil.copyfile(TOOLS.parent / path, path)
        previous = release.VERSION.read_text().strip()
        major, minor, patch = release.number(previous)
        version = f"{major}.{minor}.{patch + 1}"
        release.prepare(version, "")
        self.assertEqual(release.publish_version(previous), version)
        self.assertTrue(release.release_notes(version))

    def test_invalid_duplicate_and_development_versions(self):
        for version in ("1.0.0", "0.9.9", "1.01.2", "v1.0.1", "1.0.1\nbad", "1.0.1;exit"):
            with self.subTest(version=version), self.assertRaises(ValueError):
                release.prepare(version, "")
        self.assertEqual(release.VERSION.read_text(), "1.0.0\n")
        release.VERSION.write_text("1.0.1\n")
        release.CHANGELOG.write_text("## 1.0.1 (fork development, December)\n- Change.\n")
        self.assertEqual(release.publish_version("1.0.0"), "")

    def test_publish_retry_and_asset_checks(self):
        release.prepare("1.0.1", "")
        for cmd in (["git", "init", "-q"], ["git", "add", "VERSION"],
                    ["git", "-c", "user.name=Test", "-c", "user.email=test@example.com", "commit", "-qm", "Release"],
                    ["git", "clone", "-q", "--bare", ".", "remote.git"], ["git", "remote", "add", "origin", "remote.git"]):
            subprocess.run(cmd, check=True)
        sha = subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip()
        shutil.copy(TOOLS / "windows_release.py", "tools")
        Path("release-assets").mkdir()
        package = Path("release-assets/RDR2-COOP.zip")
        def make_zip(version):
            with ZipFile(package, "w") as archive:
                archive.writestr("RDR2-Coop/VERSION.txt", version + "\n")
        # Simulate the GitHub operations only. Git tag resolution, version checks,
        # artifact reading, and SHA-256 generation all use the real command-line tools.
        fake = Path("gh")
        fake.write_text("""#!/bin/bash
set -eu
case "$1 $2" in
  'api --method') git --git-dir=remote.git update-ref refs/tags/v1.0.1 "$GITHUB_SHA" ;;
  'release view')
    [[ -f draft ]] || exit 1
    if [[ "$*" == *'.assets[].name'* ]]; then cat uploaded; else cat draft; fi ;;
  'release create') echo true > draft ;;
  'release upload')
    if [[ -f interrupt ]]; then rm interrupt; exit 1; fi
    (cd release-assets/publish && sha256sum --check SHA256SUMS.txt)
    printf '%s\\n' RDR2-COOP.zip RDR2-COOP-Players.zip SHA256SUMS.txt > uploaded ;;
  'release edit') echo false > draft ;;
  *) exit 2 ;;
esac
""")
        fake.chmod(0o755)
        env = dict(os.environ, PATH=str(self.root) + os.pathsep + os.environ["PATH"],
                   GITHUB_SHA=sha, GITHUB_REPOSITORY="fixture/repo", RUNNER_TEMP=str(self.root))

        def publish(success, expected):
            proc = subprocess.run(["bash", TOOLS / "publish-windows-release.sh"], env=env, text=True,
                                  stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
            self.assertEqual(proc.returncode == 0, success, proc.stdout)
            self.assertIn(expected, proc.stdout)

        make_zip("1.0.0")
        publish(False, "differs from VERSION")
        self.assertFalse(Path("draft").exists())
        make_zip("1.0.1")
        Path("interrupt").touch()
        publish(False, "")
        self.assertEqual(Path("draft").read_text().strip(), "true")
        publish(True, "OK")
        self.assertEqual(Path("draft").read_text().strip(), "false")
        published = Path("release-assets/publish")
        players = published / "RDR2-COOP-Players.zip"
        legacy = published / package.name
        self.assertEqual(players.read_bytes(), package.read_bytes())
        with ZipFile(players) as clean, ZipFile(legacy) as old:
            config = "RDR2-Coop/RDR2-COOP.exe.config"
            self.assertNotIn(config, clean.namelist())
            self.assertEqual(old.namelist(), clean.namelist() + [config])
            self.assertIn(b"Version=v4.8", old.read(config))
        self.assertEqual((published / "SHA256SUMS.txt").read_text().splitlines(),
                         [hashlib.sha256(asset.read_bytes()).hexdigest() + "  " + asset.name
                          for asset in (players, legacy)])
        publish(True, "already published")
        subprocess.run(["git", "-c", "user.name=Test", "-c", "user.email=test@example.com",
                        "commit", "--allow-empty", "-qm", "Merge identical tagged sources"], check=True)
        env["GITHUB_SHA"] = subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip()
        publish(True, "already published")
        Path("draft").write_text("true")
        publish(False, "points to a different commit")
        env["GITHUB_SHA"] = "0" * 40
        publish(False, "points to a different commit")


if __name__ == "__main__":
    unittest.main()
