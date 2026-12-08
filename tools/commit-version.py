#!/usr/bin/env python3
"""Commit staged changes with a version increment and history entry.

Usage: python tools/commit-version.py "Describe the change"
Run instead of git commit. No automatic push or release.
"""
import datetime
import pathlib
import re
import subprocess
import sys


def git(*args):
    return subprocess.check_output(["git", *args], text=True)


def main():
    if len(sys.argv) != 2 or not sys.argv[1].strip() or "\n" in sys.argv[1] or "\r" in sys.argv[1]:
        sys.exit('Usage: python tools/commit-version.py "Describe the change"')
    subject = sys.argv[1].strip()
    root = pathlib.Path(git("rev-parse", "--show-toplevel").strip())
    import os
    os.chdir(root)
    metadata = ["VERSION", "CHANGELOG.md", "COMMIT_HISTORY.md"]
    if git("status", "--porcelain", "--", *metadata).strip():
        sys.exit("Version/history files must be clean before running this helper.")
    staged = git("diff", "--cached", "--name-only", "-z").split("\0")
    staged = [path for path in staged if path]
    if not staged:
        sys.exit("Stage source changes with git add before running this helper.")
    paths = [root / name for name in metadata]
    originals = [p.read_bytes() for p in paths]
    current = originals[0].decode("utf-8").strip()
    match = re.fullmatch(r"(.+\.)([0-9]+)", current)
    if not match:
        sys.exit("Unrecognized version: " + current)
    version = match[1] + str(int(match[2]) + 1)
    day = datetime.datetime.now(datetime.timezone.utc).date().isoformat()
    protocol = re.search(r"public const int Version\s*=\s*(\d+)", git("show", ":src/Net/RoomProbe.cs"))
    if not protocol:
        sys.exit("Cannot identify staged protocol version.")
    changelog = originals[1].decode("utf-8")
    history = originals[2].decode("utf-8")
    heading = "## "
    if heading not in changelog or heading not in history:
        sys.exit("Cannot locate history sections.")
    safe_subject = subject.replace("<", "&lt;").replace(">", "&gt;")
    files = ", ".join("`" + p.replace("`", "'").replace("\n", " ") + "`" for p in staged)
    new_changelog = changelog.replace(heading,
        "## {} (fork development, {}) - protocol {}\n- {}\n\n## ".format(
            version, day, protocol[1], safe_subject), 1)
    new_history = history.replace(heading,
        "## {} — {}\n\n- **Commit:** {}\n- **Files:** {}, `VERSION`, `CHANGELOG.md`, `COMMIT_HISTORY.md`.\n\n## ".format(
            version, day, safe_subject, files), 1)
    try:
        for path, value in zip(paths, [version + "\n", new_changelog, new_history]):
            path.write_bytes(value.encode("utf-8"))
        subprocess.check_call(["git", "add", "--", *metadata])
        subprocess.check_call(["git", "commit", "-m", "v{}: {}".format(version, subject)])
    except (OSError, subprocess.CalledProcessError):
        # The metadata was clean on entry; preserve the user's staged source changes.
        for path, original in zip(paths, originals):
            path.write_bytes(original)
        subprocess.call(["git", "reset", "-q", "HEAD", "--", *metadata])
        raise
    print("Committed mod version " + version)


if __name__ == "__main__":
    main()
