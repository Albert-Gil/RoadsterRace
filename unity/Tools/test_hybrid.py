"""Run with python -B unity/Tools/test_hybrid.py on Windows or macOS."""
import contextlib
import io
from pathlib import Path
import stat
import subprocess
import tempfile
import unittest
from unittest.mock import patch
from zipfile import ZipFile, ZipInfo

import export_ios
import hybrid_archive as archive

COMMIT = "a" * 40
MACHO = bytes.fromhex("cffaedfe0c0000010000000002000000")
MARKER = "PRIVATE_LOG_MARKER"


class ArchiveTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.source = self.root / "source"
        self.path = self.root / "export.zip"
        self.dest = self.root / "export"
        for name in archive.REQUIRED:
            path = self.source / name
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(MACHO if name in archive.TOOLS else b"data")

    def pack(self):
        archive.pack(self.source, self.path, archive.manifest(COMMIT, 15, 1))

    def reject(self, sha=None, commit=COMMIT):
        with self.assertRaises((ValueError, KeyError)):
            archive.verify(self.path, sha or archive.digest(self.path), commit, self.dest)
        self.assertFalse(self.dest.exists())

    def test_round_trip(self):
        self.pack()
        result = archive.verify(self.path, archive.digest(self.path), COMMIT, self.dest)
        self.assertEqual(result["edit"], 15)
        for name in archive.REQUIRED:
            copied = self.dest / name
            self.assertEqual(copied.read_bytes(), (self.source / name).read_bytes())
            if stat.S_IXUSR & self.root.stat().st_mode and not hasattr(self.root.stat(), "st_file_attributes"):
                self.assertEqual(bool(copied.stat().st_mode & stat.S_IXUSR), name in archive.TOOLS)

    def test_provenance(self):
        self.pack()
        self.reject(sha="0" * 64)
        self.reject(commit="b" * 40)
        with self.assertRaises(ValueError):
            archive.manifest(COMMIT, 15, 0)

    def test_paths_and_aliases(self):
        self.pack()
        for name in ("Data/../outside", "Data/./test", "Data//test", "/absolute",
                     "Data/secret.ulf", "Data/xcuserdata/file", "Data/foo:bar",
                     "Data\\..\\foo", "Data/LEVEL0", ".git/config"):
            with self.subTest(name=name):
                altered = self.root / "altered.zip"
                altered.write_bytes(self.path.read_bytes())
                with ZipFile(altered, "a") as z:
                    z.writestr(name, b"secret")
                with self.assertRaises(ValueError):
                    archive.verify(altered, archive.digest(altered), COMMIT, self.dest)
                self.assertFalse(self.dest.exists())

    def test_symlink(self):
        self.pack()
        with ZipFile(self.path, "a") as z:
            link = ZipInfo("Data/link")
            link.external_attr = (stat.S_IFLNK | 0o777) << 16
            z.writestr(link, "../private")
        self.reject()

    def test_missing_resource(self):
        (self.source / archive.PROJECT).unlink()
        self.pack()
        self.reject()

    def test_wrong_host(self):
        (self.source / (archive.DEPLOY + "il2cpp")).write_bytes(b"MZ" + bytes(32))
        self.pack()
        self.reject()

    def test_limits(self):
        self.pack()
        with patch.object(archive, "MAX_FILE", 8):
            self.reject()
        with patch.object(archive, "MAX_COUNT", 1):
            self.reject()

    def test_stale_output(self):
        self.pack()
        with self.assertRaises(FileExistsError):
            self.pack()
        self.dest.mkdir()
        with self.assertRaises(FileExistsError):
            archive.verify(self.path, archive.digest(self.path), COMMIT, self.dest)

    def test_nunit(self):
        xml = self.root / "test.xml"
        passed = ('<test-run testcasecount="1" total="1" passed="1" failed="0" skipped="0" '
                  'inconclusive="0" result="Passed"><test-case result="Passed"/></test-run>')
        xml.write_text(passed)
        self.assertEqual(export_ios.test_count(xml), 1)
        for field in ("failed", "skipped", "inconclusive", "total", "passed", "testcasecount"):
            xml.write_text(passed.replace(field + '="', field + '="2'))
            with self.assertRaises(ValueError):
                export_ios.test_count(xml)

    def test_exact_ref(self):
        for ref in ("refs/heads/Main", "refs/tags/main", "refs/heads/main/x", ""):
            with patch.object(export_ios, "git", return_value=ref), self.assertRaises(ValueError):
                export_ios.clean_main()

    def test_preflight_failure_is_private_and_fresh(self):
        out = io.StringIO()
        failure = subprocess.CalledProcessError(6, MARKER, output=MARKER, stderr=MARKER)
        with patch.object(export_ios, "clean_main", side_effect=failure), \
                contextlib.redirect_stdout(out), contextlib.redirect_stderr(out):
            self.assertEqual(export_ios.export(), 1)
        self.assertEqual(out.getvalue(), "FAIL stage=preflight exit=6\n")


if __name__ == "__main__":
    unittest.main()
