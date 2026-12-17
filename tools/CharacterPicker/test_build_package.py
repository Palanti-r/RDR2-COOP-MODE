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

    def test_archive_uses_author_layout(self):
        with tempfile.TemporaryDirectory() as temp:
            archive = builder.built_in_lml_archive(temp, source=builder.ROOT / "third_party" / "lml")
            self.assertEqual(archive, Path(temp) / "CoopLmlBeta11.zip")
            with ZipFile(archive) as package:
                self.assertEqual(set(package.namelist()), {"ModLoader/" + name for name in builder.LML_BETA11_FILES})
                for name in builder.LML_BETA11_FILES:
                    self.assertEqual(package.read("ModLoader/" + name),
                                     (builder.ROOT / "third_party" / "lml" / name).read_bytes())

    def test_rejects_missing_or_corrupt_file(self):
        with tempfile.TemporaryDirectory() as temp:
            source = Path(temp) / "src"
            source.mkdir()
            with self.assertRaises(SystemExit):
                builder.built_in_lml_archive(temp, source=source)
            for name, (size, _) in builder.LML_BETA11_FILES.items():
                (source / name).write_bytes(b"\0" * size)
            with self.assertRaises(SystemExit):
                builder.built_in_lml_archive(temp, source=source)


if __name__ == "__main__":
    unittest.main()
