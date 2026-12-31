"""Run with python -B unity/Tools/test_hybrid.py on Windows or macOS."""
import contextlib
import hashlib
import io
import json
import os
import plistlib
from pathlib import Path
import shutil
import ssl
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
                     "Data\\..\\foo", "Data/LEVEL0", ".git/config", "Other/file", "other.txt"):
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

    def test_only_playmode_gets_more_time(self):
        """Q299 A: Unity's own limit and the one around it, for each of the export's three calls."""
        calls = {}

        class Stop(Exception):
            pass

        def run(command, **options):
            stage = command[command.index("--mode") + 1] if command[1] == "test" else "export"
            calls[stage] = (command[command.index("--timeout") + 1], options["timeout"])
            if stage == "export":
                raise Stop
            Path(command[command.index("--output") + 1]).write_text(
                '<test-run testcasecount="1" total="1" passed="1" failed="0" skipped="0" inconclusive="0" '
                'result="Passed"><test-case result="Passed"/></test-run>')

        def git(*args):
            settings = "unity/ProjectSettings/ProjectVersion.txt"
            with ZipFile(args[args.index("-o") + 1], "w") as source:
                source.writestr(settings, f"m_EditorVersion: {archive.PIN}\nm_EditorVersionWithRevision: {export_ios.REVISION}\n")

        out = io.StringIO()
        with patch.object(export_ios, "ROOT", self.root.resolve()), patch.object(export_ios, "clean_main", return_value=COMMIT), \
                patch.object(export_ios, "git", side_effect=git), patch.object(export_ios.subprocess, "run", side_effect=run), \
                patch.object(export_ios.shutil, "disk_usage", return_value=Mock(free=20 * archive.GIB)), \
                contextlib.redirect_stdout(out), contextlib.redirect_stderr(out):
            (self.root / "unity").mkdir()
            self.assertEqual(export_ios.export(), 1)
        self.assertIn("FAIL stage=export", out.getvalue())
        self.assertEqual(calls, {"EditMode": ("1800", 2400), "PlayMode": ("3600", 4200), "export": ("1800", 2400)})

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
    # What a hosted runner exposes. Only PATH, HOME, USER, TMPDIR and DEVELOPER_DIR may reach generated code.
    ALLOWED = dict(PATH="/usr/bin", HOME="/Users/runner", USER="runner", TMPDIR="/tmp", DEVELOPER_DIR="/Xcode")
    RUNNER = dict(ALLOWED, GITHUB_REF="refs/heads/main", GITHUB_SHA=COMMIT, ImageVersion="20261207.0551.1",
                  GITHUB_ENV="/env", GITHUB_OUTPUT="/out", GITHUB_PATH="/path", RUNNER_TEMP="/runner",
                  ACTIONS_RUNTIME_TOKEN=MARKER, ACTIONS_ID_TOKEN_REQUEST_TOKEN=MARKER, DIGEST="b" * 64)

    def build(self, arch="arm64", **extra):
        """Run the build with macOS and the archive faked, up to a failing xcodebuild."""
        def tool(*command, **options):
            return {"sw_vers": "26.6", "xcodebuild": "Xcode 26.6\nBuild version 17F113",
                    "xcrun": "26.5", "lipo": arch}[command[0]]

        def extract(path, sha, commit, destination):
            for name in archive.TOOLS:
                (destination / name).parent.mkdir(parents=True, exist_ok=True)
                (destination / name).write_bytes(MACHO)
                (destination / name).chmod(0o700)
            return {}

        with tempfile.TemporaryDirectory() as folder, \
                patch.object(hosted.platform, "system", return_value="Darwin"), \
                patch.object(hosted.platform, "machine", return_value="arm64"), \
                patch.object(hosted.shutil, "disk_usage", return_value=Mock(free=100 * archive.GIB)), \
                patch.object(hosted, "tool", side_effect=tool), \
                patch.object(hosted, "verify", side_effect=extract), \
                patch.object(hosted.subprocess, "run",
                             return_value=subprocess.CompletedProcess("xcodebuild", 65)) as run, \
                patch.dict(os.environ, {**self.RUNNER, **extra}, clear=True), \
                contextlib.redirect_stdout(io.StringIO()) as out:
            (Path(folder) / "export.zip").touch()
            self.assertEqual(hosted.build(Path(folder), "b" * 64, COMMIT), 1)
        return run, out.getvalue().splitlines()[-1]

    def test_xcodebuild_gets_no_runner_credentials(self):
        run, last = self.build()
        self.assertEqual(last, "stage=xcodebuild exit=65")
        run.assert_called_once()
        self.assertEqual(run.call_args.args[0][0], "xcodebuild")
        self.assertEqual(run.call_args.kwargs.get("env"), dict(self.ALLOWED, LANG="en_US.UTF-8"))

    def test_build_refuses_a_job_token(self):
        for name in ("GH_TOKEN", "GITHUB_TOKEN"):
            with self.subTest(name=name):
                run, last = self.build(**{name: MARKER})
                self.assertEqual(last, "stage=preflight exit=1")
                run.assert_not_called()

    def test_build_requires_arm64_host_tools(self):
        for arch in ("x86_64", "x86_64 arm64"):
            with self.subTest(arch=arch):
                run, last = self.build(arch)
                self.assertEqual(last, "stage=host-tools exit=1")
                run.assert_not_called()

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
        self.assertTrue(out.getvalue().endswith("reason: ValueError\nFAIL stage=anonymous-denial exit=1\n"))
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
                   json.dumps(draft), b"", absent, absent,
                   json.dumps(dict(artifacts=[dict(name="receiver.pub", id=4), dict(name="delivery.sealed", id=3)])),
                   b"", b"", absent, absent]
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
        self.assertEqual(api.call_count, 16)
        self.assertIn("stage=transfer-probe exit=0", out.getvalue())

    def finish(self, conclusion, artifacts):
        """Dispatch the text probe, end its run with this conclusion and list these artifacts."""
        draft = dict(id=42, draft=True, tag_name="u122-probe-abc")
        status = dict(head_sha=COMMIT, event="workflow_dispatch", run_attempt=1,
                      actor=dict(login="Albert-Gil"), status="completed", conclusion=conclusion)
        replies = {"commits/main": dict(sha=COMMIT), "releases": draft, "releases/42": draft,
                   "actions/workflows/unity-ios-hybrid.yml/dispatches": dict(workflow_run_id=11),
                   "actions/runs/11": status, "actions/runs/11/artifacts": dict(artifacts=artifacts)}

        def api(path, body=None, *options):
            if path == "user":
                return '{"login":"Albert-Gil"}'
            if path.startswith("https://uploads."):
                return json.dumps(dict(id=2, digest="sha256:" + hashlib.sha256(probe.PAYLOAD).hexdigest()))
            if path.endswith("/releases/assets/2") and "--include" not in options:
                return probe.PAYLOAD
            if "--include" in options:
                raise subprocess.CalledProcessError(1, "gh", output=b"HTTP/2.0 404 Not Found")
            return json.dumps(replies[path.removeprefix(probe.BASE + "/")])

        with patch.object(probe, "clean_main", return_value=COMMIT), \
                patch.object(probe, "git", return_value=COMMIT), \
                patch.object(probe, "api", side_effect=api), \
                patch.object(probe, "uuid4", return_value=Mock(hex="abc")), \
                patch.object(probe, "anonymous_denied"), patch.object(probe.time, "sleep"), \
                patch.object(probe.sys, "argv", ["probe", "--owner-quota-confirmed"]), \
                contextlib.redirect_stdout(io.StringIO()) as out, contextlib.redirect_stderr(out):
            return probe.probe(), out.getvalue().splitlines()[-1]

    def test_missing_exchange_is_reported_only_after_a_successful_receive(self):
        self.assertEqual(self.finish("success", []), (1, "FAIL stage=exchange-cleanup exit=1"))
        self.assertEqual(self.finish("failure", []), (1, "FAIL stage=runner-read exit=1"))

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

    def exchange(self, received, listings, statuses=("completed",), absent=True):
        """Run the cleanup against a fake GitHub. The last listing and status repeat."""
        listings, statuses = list(listings), list(statuses)
        calls = []

        def api(path, body=None, *options):
            calls.append((options[-1] if options else "GET", path.removeprefix(probe.BASE + "/actions/")))
            if options == ("-X", "POST"):
                return b""
            if options == ("-X", "DELETE"):
                return b""
            if path.endswith("/artifacts"):
                items = listings.pop(0) if len(listings) > 1 else listings[0]
                return json.dumps(dict(artifacts=[dict(name=name, id=item) for name, item in items]))
            if "/actions/runs/" in path:
                return json.dumps(dict(status=statuses.pop(0) if len(statuses) > 1 else statuses[0]))
            raise subprocess.CalledProcessError(1, "gh", output=b"HTTP/2.0 404 Not Found" if absent else b"")

        error = None
        with patch.object(probe, "api", side_effect=api), patch.object(probe.time, "sleep"):
            try:
                probe.clear_exchange(9, received)
            except ValueError as caught:
                error = caught
        return error, calls, [path for method, path in calls if method == "DELETE"]

    SEALED, PUBLIC, IPA = ("delivery.sealed", 1), ("receiver.pub", 2), ("RoadsterRaceU1-" + COMMIT, 3)
    BOTH = ["artifacts/1", "artifacts/2"]

    def test_received_exchange_is_deleted_without_the_ipa(self):
        error, calls, deleted = self.exchange(True, [[self.IPA, self.PUBLIC, self.SEALED]])
        self.assertIsNone(error)
        self.assertEqual(deleted, self.BOTH)
        # The build is still compiling at this point and must not be cancelled.
        self.assertNotIn("POST", [method for method, _ in calls])

    def test_received_exchange_requires_each_artifact_once(self):
        for listing in ([], [self.SEALED], [self.PUBLIC, self.IPA],
                        [self.SEALED, self.PUBLIC, ("receiver.pub", 4)]):
            with self.subTest(listing=listing):
                error, _, deleted = self.exchange(True, [listing])
                self.assertIsNotNone(error)
                self.assertEqual(deleted, [])

    def test_received_exchange_waits_for_a_late_listing(self):
        error, _, deleted = self.exchange(True, [[], [self.SEALED], [self.SEALED, self.PUBLIC]])
        self.assertIsNone(error)
        self.assertEqual(deleted, self.BOTH)

    def test_failed_run_is_stopped_before_listing(self):
        error, calls, deleted = self.exchange(
            False, [[self.SEALED], [self.SEALED, self.PUBLIC, self.IPA]], ["in_progress", "in_progress", "completed"])
        self.assertIsNone(error)
        self.assertEqual(calls[:5], [("GET", "runs/9"), ("POST", "runs/9/cancel"), ("GET", "runs/9"),
                                     ("GET", "runs/9"), ("GET", "runs/9/artifacts")])
        self.assertEqual(deleted, self.BOTH)

    def test_failed_run_may_have_no_exchange(self):
        error, calls, deleted = self.exchange(False, [[self.IPA]])
        self.assertIsNone(error)
        self.assertEqual(deleted, [])
        self.assertNotIn("POST", [method for method, _ in calls])
        # An empty first listing alone does not confirm absence.
        self.assertEqual(calls.count(("GET", "runs/9/artifacts")), 4)

    def test_active_run_or_unconfirmed_deletion_fails(self):
        error, calls, _ = self.exchange(False, [[]], ["in_progress"])
        self.assertIsNotNone(error)
        self.assertNotIn(("GET", "runs/9/artifacts"), calls)
        self.assertIsNotNone(self.exchange(True, [[self.SEALED, self.PUBLIC]], absent=False)[0])

    def test_completion_racing_the_cancel_request(self):
        conflict = subprocess.CalledProcessError(1, "gh", output=b"HTTP/2.0 409 Conflict")
        with patch.object(probe, "api", side_effect=['{"status":"in_progress"}', conflict,
                                                     '{"status":"completed"}']), patch.object(probe.time, "sleep"):
            probe.finish_run(9)

    @patch.object(probe.time, "sleep")
    def test_deletion_waits_for_delayed_absence(self, sleep):
        absent = subprocess.CalledProcessError(1, "gh", output=b"HTTP/2.0 404 Not Found")
        with patch.object(probe, "api", side_effect=[b"{}", absent]):
            probe.confirm_deleted("path")
        sleep.assert_called_once_with(2)


# Loaded before the real relay. Stands in for GitHub, its artifact storage and /usr/bin/unzip.
FAKE_GITHUB = """
import cp from 'node:child_process';
import {syncBuiltinESMExports} from 'node:module';
import {createHash} from 'node:crypto';
import {readFileSync} from 'node:fs';
import timers from 'node:timers/promises';
const fake = JSON.parse(process.env.FAKE);
cp.execFileSync = (command, args) => readFileSync(args[1]);
timers.setTimeout = async ms => { console.error('SLEEP ' + ms); };
syncBuiltinESMExports();
// zip and storage: comma list, one outcome per request (ok, reset, timeout, an HTTP status, http-redirect).
const plans = {zip: (fake.zip ?? '').split(',').filter(Boolean), storage: (fake.storage ?? '').split(',').filter(Boolean)};
const step = kind => {
  console.error('REQUEST ' + kind);
  const outcome = plans[kind].shift() ?? 'ok';
  if (outcome === 'reset') throw new TypeError('fetch failed');
  if (outcome === 'timeout') throw new DOMException('The operation was aborted due to timeout', 'TimeoutError');
  return outcome;
};
const redirect = location => new Response(null, {status: 302, headers: {location}});
globalThis.fetch = async input => {
  const url = new URL(input);
  if (url.pathname.endsWith('/artifacts')) {
    const name = url.searchParams.get('name');
    const digest = fake.peerDigest ?? createHash('sha256').update(readFileSync(fake.peer)).digest('hex');
    return Response.json({total_count: 1, artifacts: [{name, id: 5, expired: false, size_in_bytes: 100,
      digest: 'sha256:' + digest}]});
  }
  if (url.pathname.endsWith('/artifacts/5/zip')) {
    const outcome = step('zip');
    if (outcome === 'http-redirect') return redirect('http://storage.example/peer');
    return /^\\d+$/.test(outcome) ? new Response(null, {status: Number(outcome)}) : redirect('https://storage.example/peer');
  }
  if (url.pathname.includes('/releases/assets/'))
    return redirect('https://release-assets.githubusercontent.com/github-production-release-asset/a?sig=x');
  if (url.hostname === 'storage.example') {
    const outcome = step('storage');
    if (/^\\d+$/.test(outcome) && outcome !== '200') return new Response(null, {status: Number(outcome)});
  }
  const body = readFileSync(url.hostname === 'storage.example' ? fake.peer : fake.download);
  return new Response(body, {headers: {'content-length': String(body.length)}});
};
"""


class TrustTests(unittest.TestCase):
    """
    The anonymous request against a server in memory, with throwaway certificates in the shape found on the owner's PC (OI-30). Not over
    the network, not even this PC's own: Avast answers there with a certificate of its own.
    """
    CONFIG = """
[ca]
default_ca = test
[test]
dir = .
database = index.txt
new_certs_dir = .
rand_serial = yes
unique_subject = no
default_md = sha256
policy = any
[any]
commonName = supplied
[req]
distinguished_name = name
[name]
[authority]
basicConstraints = critical,CA:TRUE
keyUsage = critical,keyCertSign
[server]
subjectAltName = DNS:api.github.com
extendedKeyUsage = serverAuth
[elsewhere]
subjectAltName = DNS:github.example.com
extendedKeyUsage = serverAuth
"""

    @classmethod
    def setUpClass(cls):
        temp = tempfile.TemporaryDirectory()
        cls.addClassCleanup(temp.cleanup)
        cls.root = Path(temp.name)
        (cls.root / "test.cnf").write_text(cls.CONFIG)
        (cls.root / "index.txt").write_text("")
        for key in ("old", "new", "middle", "leaf", "other"):
            cls.openssl("ecparam", "-name", "prime256v1", "-genkey", "-noout", "-out", key + ".key")
        # GitHub's chain: an old authority, a new one that the old one signed, one in between, and the server.
        cls.issue("old", "old", "old", "authority")
        cls.issue("new", "new", "old", "authority")
        cls.issue("new-expired", "new", "old", "authority", end="20250915000000Z")
        cls.issue("middle", "middle", "new", "authority")
        cls.issue("server", "leaf", "middle", "server")
        cls.issue("server-expired", "leaf", "middle", "server", end="20250915000000Z")
        cls.issue("server-elsewhere", "leaf", "middle", "elsewhere")
        cls.issue("server-alone", "leaf", "leaf", "server")
        cls.issue("other", "other", "other", "authority")

    @classmethod
    def openssl(cls, *args):
        # Git for Windows and macOS bring it. Without it these checks fail; they are never skipped.
        subprocess.run([shutil.which("openssl") or "openssl", *args], cwd=cls.root, check=True, capture_output=True, timeout=30)

    @classmethod
    def issue(cls, name, key, by, extensions, end="20450101000000Z"):
        cls.openssl("req", "-new", "-config", "test.cnf", "-key", key + ".key", "-subj", "/CN=Test " + key, "-out", name + ".csr")
        signer = ["-selfsign"] if key == by else ["-cert", by + ".pem"]
        cls.openssl("ca", "-batch", "-notext", "-config", "test.cnf", "-in", name + ".csr", "-out", name + ".pem", *signer,
                    "-keyfile", by + ".key", "-extensions", extensions, "-startdate", "20200101000000Z", "-enddate", end)

    def der(self, name):
        return ssl.PEM_cert_to_DER_cert((self.root / (name + ".pem")).read_text())

    def ask(self, *chain, status=404, store=("old", "new-expired")):
        """One anonymous request; the server sends this chain, and Windows trusts this store. Returns the error, the print and the requests."""
        (self.root / "sent.pem").write_text("".join((self.root / (name + ".pem")).read_text() for name in chain))
        ours = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
        ours.load_cert_chain(self.root / "sent.pem", self.root / "leaf.key")
        requests = []

        class Wire:
            """What http.client needs of a socket, with the server at the other end."""
            def __init__(self, context, host):
                there, back = ssl.MemoryBIO(), ssl.MemoryBIO()
                self.client = context.wrap_bio(back, there, server_hostname=host)
                self.server = ours.wrap_bio(there, back, server_side=True)
                for side in (self.client, self.server) * 3:
                    with contextlib.suppress(ssl.SSLWantReadError):
                        side.do_handshake()

            def sendall(self, data):
                self.client.write(data)
                requests.append(self.server.read(65536).decode())

            def makefile(self, *_):
                self.server.write(b"HTTP/1.1 %d Any\r\nLocation: https://example.com/%s\r\nContent-Length: 0\r\n\r\n"
                                  % (status, MARKER.encode()))
                return io.BytesIO(self.client.read(65536))

            def close(self):
                pass

        def connect(connection):
            connection.sock = Wire(connection._context, connection.host)

        stores = {"ROOT": [(self.der(store[0]), "x509_asn", True)],
                  "CA": [(self.der(name), "x509_asn", True) for name in store[1:]]}
        error = None
        with patch.object(ssl, "enum_certificates", side_effect=stores.get, create=True), \
                patch.object(probe.http.client.HTTPSConnection, "connect", connect), \
                contextlib.redirect_stdout(io.StringIO()) as out:
            try:
                probe.anonymous_denied("api.github.com", "/asset")
            except (ssl.SSLError, ValueError) as caught:
                error = caught
        self.assertNotIn(MARKER, out.getvalue())
        return error, out.getvalue(), requests

    GITHUB = ("server", "middle", "new")

    def test_expired_authority_of_windows_is_left_out(self):
        # The control: with the expired one Python refuses this chain, as it refused GitHub.
        everything = ssl.create_default_context(cadata=self.der("old") + self.der("new-expired"))
        with patch.object(probe, "trust", return_value=everything):
            error, said, requests = self.ask(*self.GITHUB)
        self.assertIsInstance(error, ssl.SSLCertVerificationError)
        self.assertEqual(said, "anonymous api.github.com: no answer (certificate refused, code 10: certificate has expired)\n")
        self.assertEqual(requests, [])

        error, said, requests = self.ask(*self.GITHUB)
        self.assertIsNone(error)
        self.assertEqual(said, "anonymous api.github.com: 404\n")
        self.assertEqual(len(requests), 1)
        self.assertTrue(requests[0].startswith("GET /asset HTTP/1.1\r\n"))
        self.assertNotRegex(requests[0], r"(?i)authorization|cookie")

    def test_every_other_check_stays_on(self):
        for name, chain, code in (("expired server", ("server-expired", "middle", "new"), 10),
                                  ("self-signed server", ("server-alone",), 18),
                                  ("another name", ("server-elsewhere", "middle", "new"), 62),
                                  ("incomplete chain", ("server",), 20)):
            with self.subTest(name):
                error, said, requests = self.ask(*chain)
                self.assertIsInstance(error, ssl.SSLCertVerificationError)
                self.assertEqual(error.verify_code, code)
                self.assertIn("code %d: " % code, said)
                self.assertEqual(requests, [])
        with self.subTest("unknown authority"):
            error, _, requests = self.ask(*self.GITHUB, store=("other",))
            self.assertIsInstance(error, ssl.SSLCertVerificationError)
            self.assertEqual(requests, [])

    def test_only_404_is_a_denial(self):
        for status in (200, 302, 401, 403, 500):
            with self.subTest(status=status):
                error, said, requests = self.ask(*self.GITHUB, status=status)
                self.assertIsInstance(error, ValueError)
                self.assertEqual(said, "anonymous api.github.com: %d\n" % status)
                self.assertEqual(len(requests), 1)

    def test_no_trusted_authority_is_refused(self):
        with patch.object(ssl, "enum_certificates", return_value=[(self.der("new-expired"), "x509_asn", True), (b"x", "x509_asn", True)],
                          create=True), self.assertRaises(ValueError):
            probe.trust()

    def test_reason_never_quotes_an_error(self):
        for error in (ValueError(MARKER), OSError(MARKER), subprocess.CalledProcessError(1, MARKER, output=MARKER.encode())):
            self.assertEqual(probe.reason(error), type(error).__name__)


class RelayTests(unittest.TestCase):
    """Run the unmodified relay script as the workflow does, one process per step."""

    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.preload = self.root / "fake.mjs"
        self.preload.write_text(FAKE_GITHUB)
        self.export = self.root / "source.zip"
        self.export.write_bytes(b"verified export")
        self.env = dict(GITHUB_RUN_ID="11", GITHUB_RUN_ATTEMPT="1", GITHUB_SHA=COMMIT, ASSET="2",
                        DIGEST=archive.digest(self.export), GH_TOKEN="test")
        self.builder = self.root / "builder"
        self.sender = self.root / "sender"
        for folder in (self.builder, self.sender):
            folder.mkdir()
        self.assertEqual(self.relay("prepare", self.builder), (0, ""))

    def relay(self, mode, folder, env=(), **fake):
        fake = {key: str(value) for key, value in fake.items()}
        result = subprocess.run(["node", "--import", self.preload.as_uri(),
                                 str(Path(__file__).resolve().parent / "hybrid_relay.mjs"), mode],
                                env={**os.environ, **self.env, **dict(env), "RUNNER_TEMP": str(folder),
                                     "FAKE": json.dumps(fake)}, capture_output=True, text=True, timeout=30)
        self.stderr = result.stderr.splitlines()
        return result.returncode, result.stdout.strip()

    def transfer(self, **fake):
        return self.relay("transfer", self.sender, peer=self.builder / "receiver.pub", **fake)

    def receive(self, name, env=(), **fake):
        folder = self.root / name
        folder.mkdir()
        shutil.copy(self.builder / "receiver.private", folder)
        result = self.relay("receive", folder, env,
                            **{"peer": self.sender / "delivery.sealed", "download": self.export, **fake})
        return result, folder / "export.zip"

    def test_round_trip(self):
        self.assertEqual(self.transfer(), (0, ""))
        result, output = self.receive("good")
        self.assertEqual(result, (0, ""))
        self.assertEqual(output.read_bytes(), self.export.read_bytes())

    def test_envelope_is_bound_to_this_run(self):
        self.assertEqual(self.transfer(), (0, ""))
        for key, value in (("GITHUB_RUN_ID", "12"), ("GITHUB_SHA", "b" * 40), ("ASSET", "3"), ("DIGEST", "b" * 64)):
            with self.subTest(key=key):
                result, output = self.receive(key, {key: value})
                self.assertEqual(result, (1, "FAIL stage=unseal exit=1"))
                self.assertFalse(output.exists())

    def test_peer_digest(self):
        self.assertEqual(self.transfer(peerDigest="0" * 64), (1, "FAIL stage=peer-integrity exit=1"))
        self.assertFalse((self.sender / "delivery.sealed").exists())
        self.assertEqual(self.transfer(), (0, ""))
        result, output = self.receive("peer", peerDigest="0" * 64)
        self.assertEqual(result, (1, "FAIL stage=peer-integrity exit=1"))
        self.assertFalse(output.exists())

    def test_export_digest(self):
        self.assertEqual(self.transfer(), (0, ""))
        altered = self.root / "altered.zip"
        altered.write_bytes(b"Verified export")
        result, output = self.receive("altered", download=altered)
        self.assertEqual(result, (1, "FAIL stage=digest exit=1"))
        self.assertFalse(output.exists())

    def requests(self, kind):
        return self.stderr.count("REQUEST " + kind)

    def pauses(self):
        return [line for line in self.stderr if line.startswith("SLEEP")]

    def test_first_attempt_needs_no_retry(self):
        self.assertEqual(self.transfer(), (0, ""))
        self.assertEqual((self.requests("zip"), self.requests("storage"), self.pauses()), (1, 1, []))
        result, output = self.receive("first")
        self.assertEqual(result, (0, ""))
        self.assertEqual((self.requests("zip"), self.requests("storage"), self.pauses()), (1, 1, []))
        self.assertTrue(output.exists())

    def test_transient_failure_recovers(self):
        cases = (("zip", "reset", "network"), ("zip", "timeout", "timeout"), ("zip", "503", "http-503"),
                 ("zip", "429", "http-429"), ("storage", "reset", "network"), ("storage", "502", "http-502"),
                 ("storage", "404", "http-404"))
        for kind, outcome, cause in cases:
            with self.subTest(kind=kind, outcome=outcome):
                folder = self.root / f"{kind}-{outcome}"
                folder.mkdir()
                result = self.relay("transfer", folder, peer=self.builder / "receiver.pub", **{kind: outcome})
                self.assertEqual(result, (0, "\n".join((
                    f"RELAY run=11 stage=peer-download attempt=1/3 outcome=retry cause={cause}",
                    "RELAY run=11 stage=peer-download attempt=2/3 outcome=ok"))))
                self.assertEqual(self.pauses(), ["SLEEP 3000"])
                self.assertTrue((folder / "delivery.sealed").exists())

    def test_recovery_on_the_last_attempt(self):
        self.assertEqual(self.transfer(zip="reset,503"), (0, "\n".join((
            "RELAY run=11 stage=peer-download attempt=1/3 outcome=retry cause=network",
            "RELAY run=11 stage=peer-download attempt=2/3 outcome=retry cause=http-503",
            "RELAY run=11 stage=peer-download attempt=3/3 outcome=ok"))))
        self.assertEqual(self.pauses(), ["SLEEP 3000", "SLEEP 3000"])

    def test_receive_recovers_and_still_verifies_the_export(self):
        self.assertEqual(self.transfer(), (0, ""))
        result, output = self.receive("retried", zip="reset")
        self.assertEqual(result[0], 0)
        self.assertIn("attempt=2/3 outcome=ok", result[1])
        self.assertEqual(output.read_bytes(), self.export.read_bytes())
        altered = self.root / "altered-after-retry.zip"
        altered.write_bytes(b"Verified export")
        result, output = self.receive("retried-altered", zip="reset", download=altered)
        self.assertEqual(result[0], 1)
        self.assertTrue(result[1].endswith("FAIL stage=digest exit=1"))
        self.assertFalse(output.exists())

    def test_permanent_failure_stops_after_three_attempts(self):
        for kind, outcome, cause in (("zip", "reset,reset,reset,reset", "network"),
                                     ("storage", "500,500,500,500", "http-500")):
            with self.subTest(kind=kind):
                folder = self.root / f"permanent-{kind}"
                folder.mkdir()
                result = self.relay("transfer", folder, peer=self.builder / "receiver.pub", **{kind: outcome})
                self.assertEqual(result, (1, "\n".join((
                    f"RELAY run=11 stage=peer-download attempt=1/3 outcome=retry cause={cause}",
                    f"RELAY run=11 stage=peer-download attempt=2/3 outcome=retry cause={cause}",
                    f"RELAY run=11 stage=peer-download attempt=3/3 outcome=fail cause={cause}",
                    "FAIL stage=peer-download exit=1"))))
                self.assertEqual((self.requests("zip"), self.requests("storage")), (3, 0 if kind == "zip" else 3))
                self.assertEqual(self.pauses(), ["SLEEP 3000", "SLEEP 3000"])
                self.assertFalse((folder / "delivery.sealed").exists())

    def test_receive_failure_leaves_no_export(self):
        self.assertEqual(self.transfer(), (0, ""))
        result, output = self.receive("down", zip="reset,reset,reset")
        self.assertEqual(result[0], 1)
        self.assertTrue(result[1].endswith("attempt=3/3 outcome=fail cause=network\nFAIL stage=peer-download exit=1"))
        self.assertFalse(output.exists())

    def test_authentication_failure_is_not_retried(self):
        for kind, outcome in (("zip", "401"), ("zip", "403"), ("storage", "401"), ("storage", "403")):
            with self.subTest(kind=kind, outcome=outcome):
                result = self.transfer(**{kind: outcome + ",ok"})
                self.assertEqual(result, (1, "\n".join((
                    f"RELAY run=11 stage=peer-download attempt=1/3 outcome=fail cause=http-{outcome}",
                    "FAIL stage=peer-download exit=1"))))
                self.assertEqual(self.pauses(), [])
                self.assertEqual(self.requests(kind), 1)
                self.assertFalse((self.sender / "delivery.sealed").exists())

    def test_failed_redirect_check_is_not_retried(self):
        result = self.transfer(zip="http-redirect")
        self.assertEqual(result, (1, "RELAY run=11 stage=peer-download attempt=1/3 outcome=fail cause=check\n"
                                     "FAIL stage=peer-download exit=1"))
        self.assertEqual((self.requests("zip"), self.requests("storage"), self.pauses()), (1, 0, []))

    def test_integrity_failure_is_not_retried_or_bypassed(self):
        self.assertEqual(self.transfer(peerDigest="0" * 64), (1, "FAIL stage=peer-integrity exit=1"))
        self.assertEqual((self.requests("zip"), self.requests("storage"), self.pauses()), (1, 1, []))
        self.assertFalse((self.sender / "delivery.sealed").exists())
        self.assertEqual(self.transfer(peerDigest="0" * 64, zip="reset"), (1, "\n".join((
            "RELAY run=11 stage=peer-download attempt=1/3 outcome=retry cause=network",
            "RELAY run=11 stage=peer-download attempt=2/3 outcome=ok",
            "FAIL stage=peer-integrity exit=1"))))
        self.assertFalse((self.sender / "delivery.sealed").exists())

    def test_envelope_binding_survives_a_retry(self):
        self.assertEqual(self.transfer(zip="reset")[0], 0)
        result, output = self.receive("bound", {"GITHUB_SHA": "b" * 40}, zip="reset")
        self.assertEqual(result[0], 1)
        self.assertTrue(result[1].endswith("FAIL stage=unseal exit=1"))
        self.assertFalse(output.exists())

    def test_evidence_never_carries_secrets(self):
        self.assertEqual(self.transfer(zip="reset,reset,reset")[0], 1)
        folder = self.root / "tokens"
        folder.mkdir()
        result = self.relay("transfer", folder, {"GH_TOKEN": "SECRET_TOKEN_VALUE"}, peer=self.builder / "receiver.pub",
                            storage="503,ok")
        self.assertEqual(result[0], 0)
        for text in (result[1], *self.stderr):
            for forbidden in ("SECRET_TOKEN_VALUE", "storage.example", "https://", "sig="):
                self.assertNotIn(forbidden, text)


if __name__ == "__main__":
    unittest.main()
