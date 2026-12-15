"""U1.2.2 macOS only. Raw tool output stays in the runner's private temporary directory."""
import json
import os
from pathlib import Path
import platform
import plistlib
import re
import shutil
import subprocess
import sys
from zipfile import ZipFile

from hybrid_archive import GIB, TOOLS, digest, require, verify

IPA = "RoadsterRaceU1-unsigned.ipa"
BUNDLE = "com.albertgil.roadsterrace.u1"


def tool(*command, cwd=None, timeout=60):
    return subprocess.check_output(command, cwd=cwd, timeout=timeout, stderr=subprocess.STDOUT,
                                   text=True).strip()


def version(value, pattern):
    require(re.fullmatch(pattern, value))
    return value


def validate_app(products):
    app, = products.glob("*.app")
    require(app.is_dir() and not app.is_symlink())
    for item in app.rglob("*"):
        require(not item.is_symlink() and (item.is_dir() or item.is_file()))
        require(item.name.lower() not in ("_codesignature", "embedded.provisionprofile", "coderesources")
                and item.suffix.lower() not in (".mobileprovision", ".p12", ".pfx", ".cer", ".pem", ".key",
                                                ".keychain", ".keychain-db", ".ulf", ".alf", ".log"))
    info = plistlib.loads((app / "Info.plist").read_bytes())
    require(info["CFBundleIdentifier"] == BUNDLE and info["MinimumOSVersion"] == "26.0")
    require(info["CFBundleSupportedPlatforms"] == ["iPhoneOS"])
    exe = info["CFBundleExecutable"]
    require(re.fullmatch(r"[A-Za-z0-9_][A-Za-z0-9_ .-]*", exe))
    for binary in (app / exe, app / "Frameworks/UnityFramework.framework/UnityFramework"):
        require(binary.is_file() and os.access(binary, os.X_OK))
        require(tool("lipo", "-archs", binary) == "arm64")
        require(re.search(r"(?m)^\s*platform IOS\s*$", tool("xcrun", "vtool", "-show-build", binary)))
        signature = subprocess.run(["codesign", "-dv", binary], capture_output=True, timeout=30)
        require(signature.returncode == 1 and b"not signed at all" in signature.stderr)
    return app


def package(app, work):
    payload = work / "Payload"
    payload.mkdir()
    shutil.copytree(app, payload / app.name)
    ipa = work / IPA
    tool("zip", "-qry", ipa, "Payload", cwd=work, timeout=240)
    with ZipFile(ipa) as archive:
        files = [entry.filename for entry in archive.infolist() if not entry.is_dir()]
        expected = [(Path("Payload") / app.name / f.relative_to(app)).as_posix()
                    for f in app.rglob("*") if f.is_file()]
        require(files and sorted(files) == sorted(expected) and archive.testzip() is None)
    return ipa


def build(root, sha, commit):
    stage = "preflight"
    evidence = []
    provenance = {}

    def record(label, code=0):
        evidence.append(f"stage={label} exit={code}")
        print(evidence[-1], flush=True)

    def disk(label, minimum=0):
        free = shutil.disk_usage(root).free
        provenance[label] = free
        require(free >= minimum)

    public = root / "validated"
    try:
        # Never publish a prior result, even if a run is retried on a reused machine.
        public.mkdir(mode=0o700)
        work = root / "ios-build"
        work.mkdir(mode=0o700)
        require(platform.system() == "Darwin" and platform.machine() == "arm64")
        require(os.environ["GITHUB_REF"] == "refs/heads/main" and os.environ["GITHUB_SHA"] == commit)
        require("GH_TOKEN" not in os.environ and "GITHUB_TOKEN" not in os.environ)
        version(commit, r"[a-f0-9]{40}")
        version(sha, r"[a-f0-9]{64}")
        provenance["commit"] = commit
        provenance["archive_sha256"] = sha
        provenance["image"] = version(os.environ["ImageVersion"], r"[0-9.]{1,32}")
        provenance["macos"] = version(tool("sw_vers", "-productVersion"), r"26\.[0-9.]{1,12}")
        disk("before_extract", 8 * GIB)
        record(stage)
        stage = "toolchain"
        xcode, revision = tool("xcodebuild", "-version").splitlines()
        provenance["xcode"] = version(xcode, r"Xcode 26\.[0-9.]{1,10}")
        provenance["revision"] = version(revision, r"Build version [0-9]{2}[A-Z][0-9]{1,6}[a-z]?")
        provenance["sdk"] = version(tool("xcrun", "--sdk", "iphoneos", "--show-sdk-version"), r"26\.[0-9.]{1,10}")
        record(stage)
        stage = "archive"
        project = work / "xcode"
        archive = root / "export.zip"
        provenance.update(verify(archive, sha, commit, project))
        archive.unlink()
        disk("after_extract", 6 * GIB)
        record(stage)
        stage = "host-tools"
        for name in sorted(TOOLS):
            binary = project / name
            require(os.access(binary, os.X_OK) and tool("lipo", "-archs", binary) == "arm64")
        record(stage)
        stage = "xcodebuild"
        derived = work / "DerivedData"
        with (work / "xcodebuild.log").open("xb") as log:
            # Do not let generated build phases inherit Actions credentials or workflow command channels.
            clean = {k: os.environ[k] for k in ("PATH", "HOME", "USER", "TMPDIR", "DEVELOPER_DIR") if k in os.environ}
            clean["LANG"] = "en_US.UTF-8"
            result = subprocess.run(["xcodebuild", "-project", "Unity-iPhone.xcodeproj", "-scheme", "Unity-iPhone",
                            "-configuration", "Release", "-sdk", "iphoneos", "-destination", "generic/platform=iOS",
                            "-derivedDataPath", derived, "CODE_SIGNING_ALLOWED=NO", "CODE_SIGNING_REQUIRED=NO",
                            "CODE_SIGN_IDENTITY=", "ARCHS=arm64", "build"], cwd=project, env=clean,
                           stdout=log, stderr=subprocess.STDOUT, timeout=4200)
        if result.returncode:
            stage = failure_stage(work / "xcodebuild.log")
            result.check_returncode()
        disk("after_build")
        record(stage)
        stage = "app-checks"
        app = validate_app(derived / "Build/Products/Release-iphoneos")
        record(stage)
        stage = "packaging"
        ipa = package(app, work)
        provenance.update(ipa_sha256=digest(ipa), ipa_bytes=ipa.stat().st_size, architecture="arm64")
        disk("after_packaging")
        record(stage)
        stage = "publish"
        (public / "provenance.json").write_text(json.dumps(provenance, indent=2) + "\n")
        ipa.rename(public / IPA)
        (public / "evidence.txt").write_text("\n".join(evidence + ["result: PASS", ""]))
        return 0
    except Exception as error:
        code = error.returncode if isinstance(error, subprocess.CalledProcessError) else 1
        record(stage, code or 1)
        return 1


def failure_stage(log):
    # Classify only predetermined failure modes. Never print text from the private build log.
    markers = ((b"no space left on device", "disk-full"), (b"permission denied", "permissions"),
               (b"bad cpu type", "host-architecture"), (b"toolchain not found", "toolchain"),
               (b"library not loaded", "runtime-library"), (b"no such file or directory", "missing-file"),
               (b"undefined symbols", "link"), (b"phasescriptexecution failed", "script"))
    with log.open("rb") as stream:
        for line in stream:
            for marker, name in markers:
                if marker in line.lower():
                    return name
    return "xcodebuild"


if __name__ == "__main__":
    sys.exit(build(Path(os.environ["RUNNER_TEMP"]), os.environ["DIGEST"], os.environ["EXPECTED"]))
