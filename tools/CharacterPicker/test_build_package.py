"""Offline tests of the personal ASI loader packaging option."""
import hashlib
import importlib.util
from pathlib import Path
import re
import tempfile
import unittest
from unittest.mock import patch
from zipfile import ZipFile

spec = importlib.util.spec_from_file_location("builder", Path(__file__).with_name("build-package.py"))
builder = importlib.util.module_from_spec(spec)
spec.loader.exec_module(builder)


class PersonalLoaderTests(unittest.TestCase):
    def test_unlocker_requires_exact_input(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "unknown.zip"
            with ZipFile(path, "w") as archive:
                archive.writestr("version.dll", b"untrusted")
            with self.assertRaises(SystemExit):
                builder.personal_unlocker(path)

    def test_unlocker_repairs_and_checks_mappings(self):
        from xml.etree import ElementTree as ET

        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "test.zip"
            folder = "lml/Online Content Unlocker/"
            parts = ["<EasyInstall><Resources><Resource>"]
            with ZipFile(path, "w") as archive:
                for n in range(23):
                    parts.append(f"<FileReplacement><GamePath>pack{n}:/content.xml</GamePath>"
                                 f"<FilePath>{n}/content.xml</FilePath></FileReplacement>")
                    archive.writestr(folder + f"{n}/content.xml", "<data/>")
                for pack in ("001", "003"):
                    for subdir in ("", "Dlc/"):
                        archive.writestr(folder + f"X64/Patchpack_Mp{pack}/{subdir}content.xml", "<data/>")
                for target in ("dlc_mp009", "dlc_patchpack_mp001", "dlc_patchpack_mp001"):
                    parts.append(f"<FileReplacement><GamePath>{target}:/content.xml</GamePath>"
                                 "<FilePath>absent.xml</FilePath></FileReplacement>")
                parts.append("</Resource></Resources></EasyInstall>")
                archive.writestr(folder + "install.xml", "".join(parts))
            with patch.object(builder, "OCU_SHA256", hashlib.sha256(path.read_bytes()).hexdigest()):
                result = builder.personal_unlocker(path)
            xml = ET.fromstring(result[folder + "install.xml"])
            entries = {item.findtext("GamePath"): item.findtext("FilePath") for item in xml.iter("FileReplacement")}
            self.assertEqual(len(entries), 27)
            self.assertEqual(entries["dlc_patchpack_mp003:/content.xml"], "X64/Patchpack_Mp003/content.xml")
            self.assertNotIn("dlc_mp009:/content.xml", entries)

    def test_single_loader(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp) / "dinput8(2).dll"
            payload = b"test fixture, not a runtime DLL"
            path.write_bytes(payload)
            with patch.object(builder, "DINPUT8_SHA256", hashlib.sha256(payload).hexdigest()):
                additions = builder.local_dinput8(path)
                self.assertEqual(additions, {"dinput8.dll": path.resolve()})
                base, output = Path(temp) / "base.zip", Path(temp) / "out.zip"
                with ZipFile(base, "w") as z:
                    z.writestr(builder.PACKAGE_ROOT + "VERSION.txt", builder.BASE_VERSION)
                    for name in builder.OMIT_SETUP:
                        z.writestr(name, b"old setup")
                builder.write_package(base, output, {}, {builder.PACKAGE_ROOT + n: p for n, p in additions.items()})
                with ZipFile(output) as z:
                    self.assertEqual(z.read(builder.PACKAGE_ROOT + "dinput8.dll"), payload)
                    self.assertFalse(builder.OMIT_SETUP.intersection(z.namelist()))
            with self.assertRaises(SystemExit):
                builder.local_dinput8(path)

    def test_repository_runtime_pair(self):
        files = builder.local_scripthook_files(builder.ROOT / "third_party" / "scripthook")
        self.assertEqual(set(files), {"dinput8.dll", "ScriptHookRDR2.dll"})
        with tempfile.TemporaryDirectory() as temp:
            base, output = Path(temp) / "base.zip", Path(temp) / "out.zip"
            with ZipFile(base, "w") as z:
                z.writestr(builder.PACKAGE_ROOT + "VERSION.txt", builder.BASE_VERSION)
                for name in builder.OMIT_SETUP:
                    z.writestr(name, b"old setup")
            builder.write_package(base, output, {}, {builder.PACKAGE_ROOT + n: p for n, p in files.items()})
            with ZipFile(output) as z:
                for name, path in files.items():
                    self.assertEqual(z.read(builder.PACKAGE_ROOT + name), path.read_bytes())
                self.assertFalse(builder.OMIT_SETUP.intersection(z.namelist()))

    def test_missing_loader(self):
        with tempfile.TemporaryDirectory() as temp:
            with self.assertRaises(SystemExit):
                builder.local_dinput8(Path(temp) / "missing.dll")

    def test_conflicting_inputs(self):
        with self.assertRaises(SystemExit):
            builder.build_package(scripthook_dir=Path("unused"), dinput8=Path("unused.dll"))


class BuiltInLmlTests(unittest.TestCase):
    def test_pins_match_lml_installer(self):
        source = Path(__file__).with_name("LmlInstaller.cs").read_text(encoding="utf-8")
        pins = dict(
            (name, (int(size), checksum))
            for name, size, checksum in re.findall(
                r'\("([^"]+)",\s*(\d+),\s*"([0-9a-f]{64})"\)', source))
        self.assertEqual(set(pins), set(builder.LML_BETA11_FILES))
        for name, (size, checksum) in builder.LML_BETA11_FILES.items():
            self.assertEqual((size, checksum), pins[name], f"{name} pins drifted from LmlInstaller.cs")

    def test_lml_runtime_uses_game_root_names(self):
        files = builder.lml_runtime_files()
        self.assertEqual(set(files), {"vfs.asi", "lml.ini", "NLog.dll",
                                      "ModManager.Core.dll", "ModManager.NativeInterop.dll"})
        for name, path in files.items():
            self.assertEqual(path, builder.ROOT / "third_party" / "lml" / name)

    def test_personal_archive_uses_same_runtime(self):
        with tempfile.TemporaryDirectory() as temp:
            archive = Path(temp) / "loader.zip"
            with ZipFile(archive, "w") as package:
                for name, path in builder.lml_runtime_files().items():
                    package.write(path, "ModLoader/" + name)
            files = builder.unpack_personal_lml(archive, Path(temp))
            self.assertEqual(set(files), set(builder.LML_BETA11_FILES))

    def test_rejects_missing_or_corrupt_file(self):
        with tempfile.TemporaryDirectory() as temp:
            source = Path(temp) / "src"
            source.mkdir()
            with self.assertRaises(SystemExit):
                builder.lml_runtime_files(source)
            for name, (size, _) in builder.LML_BETA11_FILES.items():
                (source / name).write_bytes(b"\0" * size)
            with self.assertRaises(SystemExit):
                builder.lml_runtime_files(source)


if __name__ == "__main__":
    unittest.main()
