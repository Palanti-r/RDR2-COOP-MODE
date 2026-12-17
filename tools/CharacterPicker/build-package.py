"""Build and verify a complete Windows co-op package with the settings app."""

import argparse
from copy import copy
import hashlib
from pathlib import Path
import shutil
import subprocess
import tempfile
from urllib.error import HTTPError, URLError
from urllib.request import Request, urlopen
from zipfile import ZIP_DEFLATED, ZipFile


TOOL = Path(__file__).resolve().parent
ROOT = TOOL.parents[1]
PACKAGE_ROOT = "RDR2-Coop/"
# The pinned upstream archive still contains the retired Windows installer.
# Never reintroduce it into the fork's copy-to-game package.
OMIT_SETUP = {PACKAGE_ROOT + "RDR2CoopSetup.exe", PACKAGE_ROOT + "RDR2CoopSetup.exe.config"}
BASE_VERSION = "0.9.0-beta.8.7"
BASE_NAME = f"RDR2-Coop-Windows-{BASE_VERSION}.zip"
BASE_URL = f"https://github.com/BigCheeseThe3st/rdr2-coop/releases/download/v{BASE_VERSION}/{BASE_NAME}"
BASE_SHA256 = "4fc19dac24ce443bcd4914186e1d4a49c11cd24db03c2bcb86ebd48fa703d938"


def run(*command):
    subprocess.run(command, cwd=ROOT, check=True)


def verify_sha256(path, expected):
    if hashlib.sha256(path.read_bytes()).hexdigest() != expected:
        raise SystemExit(f"SHA-256 check failed for {path}")


def download(url, path, expected):
    request = Request(url, headers={"User-Agent": "RDR2Coop-Builder"})
    try:
        with urlopen(request, timeout=90) as response, path.open("wb") as output:
            shutil.copyfileobj(response, output)
    except HTTPError as exc:
        raise SystemExit(
            f"Upstream archive unavailable (HTTP {exc.code}): {url}\n"
            f"Restore a checksum-matching copy at build/{path.name}, or review "
            "and pin a compatible published upstream release."
        ) from exc
    except (URLError, TimeoutError) as exc:
        raise SystemExit(f"Could not download {url}: {exc}") from exc
    verify_sha256(path, expected)


def voice_files():
    version = "1.5.939"
    installer = ROOT / "build" / f"mumble_server-{version}.x64.exe"
    checksum = "6a028fbf36bb35713c38864c5dfcf1e76a4eb81bd49b02746deab3dad66719bf"
    if not installer.exists():
        url = f"https://github.com/mumble-voip/mumble/releases/download/v{version}/{installer.name}"
        with tempfile.TemporaryDirectory(dir=installer.parent) as temp:
            pending = Path(temp) / installer.name
            download(url, pending, checksum)
            pending.replace(installer)
    verify_sha256(installer, checksum)
    server = ROOT / "build" / "voice-server"
    if server.exists():
        shutil.rmtree(server)
    server.mkdir()
    run("cabextract", "-q", "-F", "a0", "-d", server, installer)
    run("msiextract", "-C", server, server / "a0")
    bundle = server / "ProgramFiles64Folder/Mumble/server"
    project = ROOT / "voice"
    run("dotnet", "restore", project, "--locked-mode")
    output = server / "helper"
    run("dotnet", "build", project, "--no-restore", "-c", "Release", "-f", "net48", "-o", output)
    prefix = "RDR2Coop/Voice/"
    files = {prefix + "mumble-server.exe": bundle / "mumble-server.exe",
             prefix + "THIRD-PARTY.txt": project / "THIRD-PARTY.txt",
             prefix + "RDR2CoopVoice.exe": output / "RDR2CoopVoice.exe",
             prefix + "RDR2CoopVoice.exe.config": output / "RDR2CoopVoice.exe.config"}
    for library in output.glob("*.dll"):
        files[prefix + library.name] = library
    for license_file in (bundle / "licenses").iterdir():
        files[prefix + "licenses/" + license_file.name] = license_file
    return files


def prepare_base():
    # The base is the checksum-pinned upstream loader/runtime, not our fork version.
    # Review compatibility and pin a new base if the upstream API/runtime changes.

    base = ROOT / "build" / BASE_NAME
    base.parent.mkdir(exist_ok=True)
    if base.is_file():
        verify_sha256(base, BASE_SHA256)
    else:
        with tempfile.TemporaryDirectory(dir=base.parent) as temporary:
            downloaded = Path(temporary) / BASE_NAME
            download(BASE_URL, downloaded, BASE_SHA256)
            downloaded.replace(base)
    return base


def prepare_legacy_reference(base):
    reference = ROOT / "lib" / "ScriptHookRDRNetAPI.dll"
    with ZipFile(base) as upstream:
        data = upstream.read(PACKAGE_ROOT + "scripthookdotnet/ScriptHookRDRNetAPI.dll")
    if reference.is_file():
        if reference.read_bytes() != data:
            raise SystemExit(f"{reference} differs from the legacy API in the official ZIP.")
        return

    reference.parent.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=reference.parent) as temporary:
        extracted = Path(temporary) / reference.name
        extracted.write_bytes(data)
        extracted.replace(reference)


def write_package(base, output, replacements, additions):
    with ZipFile(base) as upstream:
        upstream_names = set(upstream.namelist())
        if (upstream.read(PACKAGE_ROOT + "VERSION.txt").decode().strip() != BASE_VERSION
                or not replacements.keys() <= upstream_names or additions.keys() & upstream_names
                or not OMIT_SETUP <= upstream_names or OMIT_SETUP & (replacements.keys() | additions.keys())):
            raise SystemExit("The official ZIP layout does not match the expected Windows package.")

        with ZipFile(output, "w", ZIP_DEFLATED) as package:
            for entry in upstream.infolist():
                if entry.filename in OMIT_SETUP:
                    continue
                if entry.filename in replacements:
                    package.writestr(copy(entry), replacements[entry.filename].read_bytes())
                else:
                    with upstream.open(entry) as source, package.open(copy(entry), "w") as destination:
                        shutil.copyfileobj(source, destination)
            for name, path in additions.items():
                package.write(path, name)

        overridden = {**replacements, **additions}
        with ZipFile(output) as package:
            expected_names = [name for name in upstream.namelist() if name not in OMIT_SETUP] + list(additions)
            if package.namelist() != expected_names:
                raise SystemExit("The output ZIP is missing files or has unexpected entries.")
            for name in package.namelist():
                expected = overridden[name].read_bytes() if name in overridden else upstream.read(name)
                if package.read(name) != expected:
                    raise SystemExit(f"File verification failed for {name}")
        preserved = len(upstream_names) - len(replacements) - len(OMIT_SETUP)
        print(f"Verified {preserved} unchanged upstream entries, {len(replacements)} replacements, "
              f"{len(additions)} additions; omitted the two setup files.")


DINPUT8_SHA256 = "956fb3765572d00f6c08bcae11e9856a00a68107464a87b6ccc6c1ffed46b88a"


def local_dinput8(path):
    """Accept an individually supplied, checksum-pinned ASI loader."""
    path = path.resolve()
    if not path.is_file():
        raise SystemExit(f"Missing local ASI loader: {path}")
    verify_sha256(path, DINPUT8_SHA256)
    return {"dinput8.dll": path}


def local_scripthook_files(directory):
    """Verify and collect the two pinned ScriptHook runtime files."""
    files = {
        "dinput8.dll": DINPUT8_SHA256,
        "ScriptHookRDR2.dll": "3ac29fbe8c92b664e358f7d4f0af2ec9f1ca674885975087ef76bd98bf972a4c",
    }
    result = {}
    for name, checksum in files.items():
        path = directory / name
        if not path.is_file():
            raise SystemExit(f"Missing local ScriptHook dependency: {path}")
        verify_sha256(path, checksum)
        result[name] = path
    return result


def personal_character_inputs(directory):
    """Add the local LML runtime to the picker and an optional original ScriptHook ZIP for manual extraction."""
    loader = (directory / "lml_rdr_beta_11.zip").resolve()
    if not loader.is_file():
        raise SystemExit(f"Missing personal LML archive: {loader}")
    verify_sha256(loader, "ab2c4303ad708389abea19a6c7845851743ce3bd7d10b917f20623c1ae34d65c")
    setup_files = {}
    hook = directory / "ScriptHookRDR2_1.0.1491.17.zip"
    if hook.is_file():
        verify_sha256(hook, "a3be69dcd33e6cffe316d7c17ee5c4f7fcedf0c7b7fa8cf68177398e6594c39f")
        setup_files[f"CharacterMods/{hook.name}"] = hook
    return loader, setup_files


# Keep in sync with the pins in tools/CharacterPicker/LmlInstaller.cs;
# test_build_package.py fails when the two copies drift apart.
LML_BETA11_FILES = {
    "lml.ini": (108, "d1932b7eb430177ea3f00c7ad61f8cd817cff954da2a5516a153d0838a6197dd"),
    "ModManager.Core.dll": (253440, "af7414144c9fe726bee4b8031024758cf92b25917deed41c7d76fa1a056a4a65"),
    "ModManager.NativeInterop.dll": (5120, "9ba96b8d9df870e94ff6acb5c9a18403f4d09fd014d5d5e54d0674c2738efd0f"),
    "NLog.dll": (803840, "a1e0d80c512ce3bff6295b886c14b5ce72c21a7aa87168a49f7ed8324a309591"),
    "vfs.asi": (879104, "b54021d4f86b2136ef371a8ec0a8c05e98717605f27caf9c06f5893070cca918")
}


def lml_runtime_files(source=None):
    source = Path(source) if source is not None else ROOT / "third_party" / "lml"
    files = {}
    for name, (size, checksum) in LML_BETA11_FILES.items():
        path = source / name
        if not path.is_file():
            raise SystemExit(f"Missing built-in LML file: {path}")
        if path.stat().st_size != size:
            raise SystemExit(f"{path}: expected {size} bytes, found {path.stat().st_size}")
        verify_sha256(path, checksum)
        files[name] = path
    return files


def built_in_lml_archive(output_dir, source=None):
    """Zip the repository's pinned LML Beta 11 copy for the picker's built-in archive.

    The entries use the author's ModLoader/ layout, which is what
    LmlInstaller.OpenEntry expects from the embedded CoopLmlBeta11.zip.
    """
    archive = Path(output_dir) / "CoopLmlBeta11.zip"
    with ZipFile(archive, "w", ZIP_DEFLATED) as package:
        for name, path in lml_runtime_files(source).items():
            package.write(path, "ModLoader/" + name)
    return archive


def build_package(scripthook_dir=None, character_mods_dir=None, dinput8=None):
    picker_config = "Release"
    picker_args = []
    setup_files = {}
    if character_mods_dir:
        loader, setup_files = personal_character_inputs(character_mods_dir)
        picker_config = "Personal"
        picker_args = ["--no-incremental", f"-p:PersonalLmlArchive={loader}"]
    if scripthook_dir and dinput8:
        raise SystemExit("Use either --scripthook-dir or --dinput8, not both.")
    local_files = (local_dinput8(dinput8) if dinput8 else
                   local_scripthook_files(scripthook_dir or ROOT / "third_party" / "scripthook"))
    # Loose files beside RDR2.exe activate the profiles on first launch.
    local_files.update(lml_runtime_files())
    base = prepare_base()
    prepare_legacy_reference(base)
    voice = voice_files()
    for target in ("net9.0", "net48"):
        run("dotnet", "build", "src/RDR2Coop.csproj", "-c", "Release", f"-p:TargetFrameworks={target}")
    # Embed the exact private runtime paths from the verified base. The uninstaller
    # never needs to trust a list supplied by the game directory.
    prefix = PACKAGE_ROOT + "RDR2Coop/"
    with ZipFile(base) as upstream:
        runtime_files = sorted(entry.filename[len(PACKAGE_ROOT):] for entry in upstream.infolist()
                               if entry.filename.startswith(prefix) and not entry.is_dir())
    runtime_files.extend(sorted(voice))
    if "RDR2Coop/RDR2Coop.dll" not in runtime_files:
        raise SystemExit("The upstream package has no co-op runtime.")
    with tempfile.TemporaryDirectory() as temporary:
        manifest = Path(temporary) / "runtime-files.txt"
        manifest.write_text("\n".join(runtime_files) + "\n", encoding="utf-8")
        if not character_mods_dir:
            # The standard package embeds the repository's pinned LML copy, so the
            # launcher installs the loader together with the character profiles.
            picker_config = "Personal"
            picker_args.append(f"-p:PersonalLmlArchive={built_in_lml_archive(temporary)}")
        run("dotnet", "build", "tools/CharacterPicker/RDR2-COOP.csproj", "-c", picker_config,
            f"-p:CoopRuntimeManifest={manifest}", *picker_args)
    picker = TOOL / "bin" / picker_config / "net48"
    mod = ROOT / "src" / "bin" / "Release"
    ini = ROOT / "RDR2Coop.ini"
    replacements = {
        "VERSION.txt": ROOT / "VERSION",
        "README-WINDOWS.txt": TOOL / "README-WINDOWS.txt",
        "README-PLAYERS.txt": ROOT / "README-PLAYERS.txt",
        "server/relay.py": ROOT / "server" / "relay.py",
        "RDR2Coop/RDR2Coop.dll": mod / "net9.0" / "RDR2Coop.dll",
        "shdn/scripts/RDR2Coop.dll": mod / "net48" / "RDR2Coop.dll",
        "scripts/RDR2Coop.ini": ini,
        "shdn/scripts/RDR2Coop.ini": ini,
    }
    additions = {
        "server/mock_server.py": ROOT / "server" / "mock_server.py",
        "server/test_mock_server.py": ROOT / "server" / "test_mock_server.py",
        "RDR2-COOP.exe": picker / "RDR2-COOP.exe",
        "RDR2-COOP.exe.config": picker / "RDR2-COOP.exe.config",
        "README-SETTINGS.txt": TOOL / "INSTALL.txt",
        "LICENSE-FORK.txt": ROOT / "LICENSE",
        "NOTICE-FORK.txt": ROOT / "NOTICE",
    }
    # The repository ScriptHook pair ships in the standard package. Explicit local
    # runtime overrides and personal character inputs retain a separate filename.
    if local_files:
        with ZipFile(base) as upstream:
            upstream_names = set(upstream.namelist())
        for name, path in local_files.items():
            (replacements if PACKAGE_ROOT + name in upstream_names else additions)[name] = path
    additions.update(voice)
    additions.update(setup_files)
    package_name = "RDR2-COOP-Local.zip" if scripthook_dir or dinput8 or character_mods_dir else "RDR2-COOP.zip"
    package = ROOT / "dist" / package_name
    package.parent.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=package.parent) as temporary:
        staging = Path(temporary)
        run("dotnet", "run", "--project", "tools/GuestProfiles", "-c", "Release", "--", staging)
        for file in ("metapeds.ymt", "install.xml"):
            relative = "lml/RDR2CoopPlayableCharacters/" + file
            additions[relative] = staging / relative
        pending = staging / package.name
        write_package(
            base, pending,
            {PACKAGE_ROOT + name: path for name, path in replacements.items()},
            {PACKAGE_ROOT + name: path for name, path in additions.items()},
        )
        pending.replace(package)
    print(f"Built {package.relative_to(ROOT)}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    hooks = parser.add_mutually_exclusive_group()
    hooks.add_argument("--scripthook-dir", type=Path,
                        help="Directory with the pinned ScriptHookRDR2.dll and dinput8.dll for a personal-use ZIP")
    hooks.add_argument("--dinput8", type=Path,
                       help="Path to the pinned dinput8 DLL for a personal-use ZIP (ScriptHookRDR2.dll still required separately)")
    parser.add_argument("--character-mods-dir", type=Path,
                        help="Folder with the original LML Beta 11 ZIP to embed in a personal-use picker")
    args = parser.parse_args()
    build_package(args.scripthook_dir, args.character_mods_dir, args.dinput8)
