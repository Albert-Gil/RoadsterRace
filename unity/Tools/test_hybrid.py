"""Run with python -B unity/Tools/test_hybrid.py on Windows or macOS."""
import contextlib
import hashlib
import io
import json
import os
import plistlib
from pathlib import Path
import shutil
import stat
import subprocess
import tempfile
import unittest
from unittest.mock import Mock, patch
from zipfile import ZipFile, ZipInfo

import export_ios
import build_hybrid as hosted
import hybrid_archive as archive
import probe_transfer as probe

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


class HostedTests(unittest.TestCase):
    def test_bad_tool_output_stays_private_and_never_reuses_previous_pass(self):
        with tempfile.TemporaryDirectory() as folder, \
                patch.object(hosted.platform, "system", return_value="Darwin"), \
                patch.object(hosted.platform, "machine", return_value="arm64"), \
                patch.dict(os.environ, dict(GITHUB_REF="refs/heads/main", GITHUB_SHA=COMMIT,
                                            ImageVersion="20261207.0551.1"), clear=True), \
                patch.object(hosted, "tool", side_effect=["26.6", "Xcode 26.6\nBuild version " + MARKER]), \
                contextlib.redirect_stdout(io.StringIO()) as out, contextlib.redirect_stderr(out):
            root = Path(folder)
            self.assertEqual(hosted.build(root, "b" * 64, COMMIT), 1)
            self.assertFalse((root / "validated/evidence.txt").exists())
            (root / "validated/evidence.txt").write_text("result: PASS")
            self.assertEqual(hosted.build(root, "b" * 64, COMMIT), 1)
            self.assertNotIn(MARKER, out.getvalue())
            self.assertNotIn("PASS", out.getvalue())
            self.assertIn("stage=toolchain exit=1", out.getvalue())

    def test_app_checks(self):
        with tempfile.TemporaryDirectory() as folder, \
                patch.object(hosted, "tool", side_effect=lambda *cmd: "arm64" if cmd[0] == "lipo" else "platform IOS"), \
                patch.object(subprocess, "run", return_value=Mock(returncode=1, stderr=b"not signed at all")) as sign:
            root = Path(folder)
            app = root / "Example.app"
            framework = app / "Frameworks/UnityFramework.framework/UnityFramework"
            framework.parent.mkdir(parents=True)
            for path in (framework, app / "Example"):
                path.write_bytes(MACHO)
                path.chmod(0o755)
            info = dict(CFBundleIdentifier=hosted.BUNDLE, MinimumOSVersion="26.0",
                        CFBundleExecutable="Example", CFBundleSupportedPlatforms=["iPhoneOS"])
            (app / "Info.plist").write_bytes(plistlib.dumps(info))
            self.assertEqual(hosted.validate_app(root), app)
            sign.return_value = Mock(returncode=0, stderr=b"")
            with self.assertRaises(ValueError):
                hosted.validate_app(root)
            sign.return_value = Mock(returncode=1, stderr=b"not signed at all")
            for key, value in (("CFBundleIdentifier", "other"), ("MinimumOSVersion", "25.0"),
                               ("CFBundleExecutable", "../escape"), ("CFBundleSupportedPlatforms", ["iPhoneSimulator"])):
                (app / "Info.plist").write_bytes(plistlib.dumps({**info, key: value}))
                with self.assertRaises(ValueError):
                    hosted.validate_app(root)
            (app / "Info.plist").write_bytes(plistlib.dumps(info))
            (app / "embedded.mobileprovision").touch()
            with self.assertRaises(ValueError):
                hosted.validate_app(root)

    def test_error_classification(self):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "build.log"
            path.write_text(MARKER + " no space left on device")
            self.assertEqual(hosted.failure_stage(path), "disk-full")
            path.write_text(MARKER)
            self.assertEqual(hosted.failure_stage(path), "xcodebuild")


class TransferTests(unittest.TestCase):
    def setUp(self):
        workflow = export_ios.ROOT / ".github/workflows/unity-ios-hybrid.yml"
        self.workflow = workflow.read_text()
        self.scripts = [part.split("\n\n")[0] for part in self.workflow.split("run: |\n")[1:]]
        self.bash = "C:/Program Files/Git/bin/bash.exe" if os.name == "nt" else shutil.which("bash")
        self.env = dict(os.environ, GITHUB_REPOSITORY=probe.REPO, GITHUB_EVENT_NAME="workflow_dispatch",
                        GITHUB_ACTOR="Albert-Gil", GITHUB_TRIGGERING_ACTOR="Albert-Gil",
                        GITHUB_REF="refs/heads/main", GITHUB_SHA=COMMIT, EXPECTED=COMMIT, ASSET="1", DIGEST="", GITHUB_RUN_ATTEMPT="1")

    def shell(self, script, **env):
        return subprocess.run([self.bash, "-c", script], capture_output=True, text=True,
                              env={**self.env, **env}, timeout=15)

    def test_guard(self):
        self.assertIn("on:\n  workflow_dispatch:", self.workflow)
        self.assertIn("\npermissions: {}\n", self.workflow)
        self.assertEqual(self.workflow.count("contents: write"), 1)
        self.assertIn("    permissions:\n      contents: write", self.workflow)
        self.assertEqual(self.workflow.count("github.token"), 2)
        self.assertLess(self.workflow.index("Require owner and exact main"), self.workflow.index("github.token"))
        self.assertNotRegex(self.workflow, r"(?m)^\s*(push|pull_request|workflow_run):")
        self.assertGreaterEqual(len(self.scripts), 1)
        self.assertEqual(self.shell(self.scripts[0]).returncode, 0)
        for key, value in (("GITHUB_REF", "refs/heads/Main"), ("GITHUB_REF", "refs/tags/main"),
                           ("EXPECTED", "b" * 40), ("GITHUB_ACTOR", "other"),
                           ("GITHUB_TRIGGERING_ACTOR", "other"), ("ASSET", "../2"), ("DIGEST", "X"), ("GITHUB_RUN_ATTEMPT", "2")):
            with self.subTest(key=key):
                self.assertEqual(self.shell(self.scripts[0], **{key: value}).returncode, 1)

    def test_job_isolation(self):
        transfer, build = self.workflow.split("\n  transfer:\n")[1].split("\n  build:\n")
        for job in (transfer, build):
            self.assertIn("needs: authorize", job)
            self.assertIn("persist-credentials: false", job)
            self.assertNotRegex(job, r"path: .*(export\.zip|receiver\.private|\.log)")
            for line in job.splitlines():
                if "uses:" in line:
                    self.assertRegex(line, r"actions/(checkout|upload-artifact)@[a-f0-9]{40} ")
        self.assertIn("contents: write", transfer)
        self.assertNotIn("contents: write", build)
        self.assertNotIn("xcodebuild", transfer)
        self.assertNotIn("receive 2>", transfer)
        self.assertIn("contents: read", build)

    def test_relay(self):
        script = """
          import {createECDH} from 'node:crypto';
          import assert from 'node:assert/strict';
          import {open, seal, checkLocation} from './hybrid_relay.mjs';
          const a = createECDH('prime256v1'), b = createECDH('prime256v1');
          b.generateKeys();
          const msg = seal(a.generateKeys(), 'PRIVATE_LOG_MARKER', 'one');
          assert(!msg.includes('PRIVATE_LOG_MARKER'));
          assert.equal(open(a, msg, 'one'), 'PRIVATE_LOG_MARKER');
          assert.throws(() => open(b, msg, 'one'));
          assert.throws(() => open(a, msg, 'other'));
          msg[88] ^= 1;
          assert.throws(() => open(a, msg, 'one'));
          for (const url of ['https://example.com', 'https://release-assets.githubusercontent.com.example.com/',
                             'http://release-assets.githubusercontent.com/github-production-release-asset/a?sig=x'])
            assert.throws(() => checkLocation(url));
        """
        subprocess.run(["node", "--input-type=module", "-e", script], cwd=Path(__file__).parent, check=True)

    def test_cleanup_on_rejection(self):
        draft = dict(id=42, draft=True, tag_name="u122-probe-abc")
        asset = dict(id=2, digest="sha256:" + hashlib.sha256(probe.PAYLOAD).hexdigest())
        absent = subprocess.CalledProcessError(1, "gh", output=b"HTTP/2.0 404 Not Found")
        replies = [json.dumps({"sha": COMMIT}), '{"login":"Albert-Gil"}', json.dumps(draft),
                   json.dumps(asset), json.dumps(draft), b"", absent, absent]
        with patch.object(probe, "clean_main", return_value=COMMIT), \
                patch.object(probe, "git", return_value=COMMIT), \
                patch.object(probe, "api", side_effect=replies) as api, \
                patch.object(probe, "uuid4", return_value=Mock(hex="abc")), \
                patch.object(probe, "anonymous_denied", side_effect=ValueError(MARKER)), \
                patch.object(probe.sys, "argv", ["probe", "--owner-quota-confirmed"]), \
                contextlib.redirect_stdout(io.StringIO()) as out, contextlib.redirect_stderr(out):
            self.assertEqual(probe.probe(), 1)
        self.assertEqual(api.call_count, 8)
        self.assertEqual(api.call_args_list[5].args, (probe.BASE + "/releases/42", None, "-X", "DELETE"))
        self.assertIn("stage=draft-cleanup exit=0", out.getvalue())
        self.assertNotIn(MARKER, out.getvalue())

    def test_refuse_without_quota(self):
        with patch.object(probe, "api") as api, patch.object(probe.sys, "argv", ["probe"]), \
                contextlib.redirect_stderr(io.StringIO()):
            self.assertEqual(probe.probe(), 1)
        api.assert_not_called()

    def test_owner_probe_round_trip(self):
        draft = dict(id=42, draft=True, tag_name="u122-probe-abc")
        asset = dict(id=2, digest="sha256:" + hashlib.sha256(probe.PAYLOAD).hexdigest())
        status = dict(head_sha=COMMIT, event="workflow_dispatch", run_attempt=1,
                      actor=dict(login="Albert-Gil"), status="completed", conclusion="success")
        absent = subprocess.CalledProcessError(1, "gh", output=b"HTTP/2.0 404 Not Found")
        replies = [json.dumps({"sha": COMMIT}), '{"login":"Albert-Gil"}', json.dumps(draft),
                   json.dumps(asset), probe.PAYLOAD, '{"workflow_run_id":11}', json.dumps(status),
                   json.dumps(draft), b"", absent, absent, '{"artifacts":[]}']
        with patch.object(probe, "clean_main", return_value=COMMIT), \
                patch.object(probe, "git", return_value=COMMIT), \
                patch.object(probe, "api", side_effect=replies) as api, \
                patch.object(probe, "uuid4", return_value=Mock(hex="abc")), \
                patch.object(probe, "anonymous_denied") as denied, \
                patch.object(probe.sys, "argv", ["probe", "--owner-quota-confirmed"]), \
                contextlib.redirect_stdout(io.StringIO()) as out, contextlib.redirect_stderr(out):
            self.assertEqual(probe.probe(), 0)
        self.assertEqual(denied.call_count, 2)
        self.assertIs(json.loads(api.call_args_list[2].args[1])["draft"], True)
        upload = api.call_args_list[3].args
        self.assertIsNone(upload[1])
        self.assertEqual(upload[-2], "--input")
        self.assertEqual(Path(upload[-1]).name, "probe.txt")
        self.assertFalse(Path(upload[-1]).exists())
        self.assertEqual(json.loads(api.call_args_list[5].args[1]),
                         dict(ref="main", inputs=dict(commit=COMMIT, probe_asset="2")))
        self.assertEqual(api.call_count, 12)
        self.assertIn("stage=transfer-probe exit=0", out.getvalue())

    def test_cleanup_refuses_published_or_different_release(self):
        for draft, tag in ((False, "same"), (True, "other")):
            with patch.object(probe, "api", return_value=json.dumps(dict(draft=draft, tag_name=tag))) as api:
                with self.assertRaises(ValueError):
                    probe.remove_draft("path", "same", None)
                api.assert_called_once_with("path")

    @patch.object(probe.time, "sleep")
    def test_cleanup_requires_confirmed_absence(self, sleep):
        for code in (403, 500):
            failure = subprocess.CalledProcessError(1, "gh", output=f"HTTP/2.0 {code}".encode())
            with patch.object(probe, "api", side_effect=failure), self.assertRaises(ValueError):
                probe.confirm_deleted("path")

    @patch.object(probe.time, "sleep")
    def test_delayed_artifact_cleanup_leaves_ipa(self, sleep):
        listing = json.dumps(dict(artifacts=[
            dict(name="delivery.sealed", id=1), dict(name="receiver.pub", id=2),
            dict(name="RoadsterRaceU1-" + COMMIT, id=3)]))
        absent = subprocess.CalledProcessError(1, "gh", output=b"HTTP/2.0 404 Not Found")
        with patch.object(probe, "api", side_effect=[listing, b"", b"", b"{}", absent, absent]) as api:
            probe.clear_exchange(9)
        sleep.assert_called_once_with(2)
        self.assertEqual([call.args[0].split("/")[-1] for call in api.call_args_list
                          if call.args[-1] == "DELETE"], ["1", "2"])


if __name__ == "__main__":
    unittest.main()
