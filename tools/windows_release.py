"""Prepare release metadata and select Windows releases for the build workflow."""
import argparse
from datetime import datetime, timezone
from pathlib import Path
import re


VERSION = Path("VERSION")
CHANGELOG = Path("CHANGELOG.md")
HISTORY = Path("COMMIT_HISTORY.md")
README = Path("README.md")


def number(value):
    if not re.fullmatch(r"(?:0|[1-9][0-9]*)(?:\.(?:0|[1-9][0-9]*)){2}", value):
        raise ValueError(f"Expected a version like 1.0.1, got {value!r}.")
    return tuple(map(int, value.split(".")))


def section(text, heading):
    return re.search(r"^## " + heading + r"[ \t]*\n(?P<body>.*?)(?=^## |\Z)", text, re.M | re.S)


def version_heading(version):
    return re.escape(version) + r"(?:[ \t]+[^\n]*)?"


def release_notes(version):
    match = section(CHANGELOG.read_text(encoding="utf-8"), version_heading(version))
    if not match or not match["body"].strip():
        raise ValueError(f"CHANGELOG.md has no release notes for {version}.")
    return match["body"].strip()


def prepare(version, note):
    current = VERSION.read_text().strip()
    if number(version) <= number(current):
        raise ValueError(f"Choose a version newer than {current}.")
    if len(note.splitlines()) > 1:
        raise ValueError("Enter a single line for the optional release note.")
    changelog = CHANGELOG.read_text(encoding="utf-8")
    unreleased = section(changelog, "Unreleased")
    if not unreleased or section(changelog, version_heading(version)):
        raise ValueError("Expected an Unreleased section and a new version in CHANGELOG.md.")
    protocol = re.search(r"public const int Version\s*=\s*(\d+)", Path("src/Net/RoomProbe.cs").read_text())
    if not protocol:
        raise ValueError("Cannot identify the co-op protocol version.")
    date = datetime.now(timezone.utc).date().isoformat()
    notes = [part for part in (unreleased["body"].strip(), "- " + note.strip() if note.strip() else "") if part]
    body = "\n".join(notes) or f"- Windows co-op package for version {version}."
    entry = f"## {version} (fork release, {date}) - protocol {protocol[1]}\n\n{body}\n\n"
    history = HISTORY.read_text(encoding="utf-8")
    history, count = re.subn(r"^## ", lambda m: f"## {version} — {date}\n\n{body}\n\n## ", history, count=1, flags=re.M)
    if not count:
        raise ValueError("Cannot locate the release history.")
    readme = README.read_text(encoding="utf-8")
    # Keep the existing badge style in player documentation.
    readme = re.sub(r"(shields\.io/badge/version-)[0-9]+\.[0-9]+\.[0-9]+-", rf"\g<1>{version}-", readme, count=1)
    VERSION.write_text(version + "\n", encoding="utf-8")
    CHANGELOG.write_text(changelog[:unreleased.start()] + "## Unreleased\n\n" + entry + changelog[unreleased.end():], encoding="utf-8")
    HISTORY.write_text(history, encoding="utf-8")
    README.write_text(readme, encoding="utf-8")


def publish_version(previous):
    version = VERSION.read_text().strip()
    if previous == version:
        return ""
    # tools/commit-version.py also bumps VERSION for development builds.
    heading = re.escape(version) + r" \(fork release,[^\n]*"
    if not section(CHANGELOG.read_text(encoding="utf-8"), heading):
        return ""
    if number(version) <= number(previous):
        raise ValueError(f"Release {version} must be newer than {previous}.")
    release_notes(version)
    return version


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest="command", required=True)
    prep = commands.add_parser("prepare")
    prep.add_argument("version")
    prep.add_argument("--note", default="")
    commands.add_parser("candidate").add_argument("previous")
    commands.add_parser("notes")
    args = parser.parse_args()
    try:
        if args.command == "prepare":
            prepare(args.version, args.note)
        elif args.command == "candidate":
            print(publish_version(args.previous))
        else:
            version = VERSION.read_text().strip()
            number(version)
            print(release_notes(version))
    except ValueError as exc:
        parser.exit(1, f"{exc}\n")


if __name__ == "__main__":
    main()
