"""Windows U1.2.2 export. Run from PowerShell with Python 3.11+ and Unity CLI."""
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET
from zipfile import ZipFile

from hybrid_archive import GIB, PIN, digest, manifest, pack, require, verify

ROOT = Path(__file__).resolve().parents[2]
REVISION = PIN + " (2fdaaa454674)"
# Seconds: Unity's own limit, and the one around it. All PlayMode tests take over half an hour (Q299 A).
LIMIT, PLAYMODE_LIMIT = (1800, 2400), (3600, 4200)


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT, stderr=subprocess.DEVNULL, text=True).strip()


def clean_main():
    require(git("symbolic-ref", "HEAD") == "refs/heads/main")
    require(git("remote", "get-url", "origin") in (
        "https://github.com/Albert-Gil/RoadsterRace.git", "git@github.com:Albert-Gil/RoadsterRace.git"))
    head = git("rev-parse", "HEAD")
    # Allow verification of a clean local main before publication. Transfer requires exact remote equality.
    git("merge-base", "--is-ancestor", "origin/main", head)
    require(not git("status", "--porcelain", "--untracked-files=all"))
    return head


def snapshot(project):
    return {p.relative_to(project).as_posix(): digest(p)
            for folder in ("Assets", "Packages", "ProjectSettings")
            for p in (project / folder).rglob("*")
            if p.is_file() and p != project / "ProjectSettings/PackageManager.policy"}


def test_count(path):
    report = ET.parse(path).getroot()
    cases = report.findall(".//test-case")
    require(report.tag == "test-run" and report.get("result") == "Passed" and cases)
    require(all(report.get(k) == str(len(cases)) for k in ("total", "passed", "testcasecount")))
    require(all(report.get(k) == "0" for k in ("failed", "skipped", "inconclusive")))
    require(all(case.get("result") == "Passed" for case in cases))
    return len(cases)


def check_report(report):
    expected = dict(unityVersion=PIN, platform="iOS", result="Succeeded", totalErrors=0,
                    options="None", bundleIdentifier="com.albertgil.roadsterrace.u1",
                    minimumIOSVersion="26.0", xcodeProject=True)
    require(all(report[key] == value and type(report[key]) == type(value) for key, value in expected.items()))


def unity(run, stage, limit, *args):
    with (run / (stage + ".log")).open("xb") as log:
        subprocess.run(["unity", *args], cwd=run, stdout=log, stderr=subprocess.STDOUT,
                       timeout=limit, check=True)


def export():
    stage = "preflight"
    try:
        commit = clean_main()
        builds = ROOT / "unity/Builds"
        builds.mkdir(exist_ok=True)
        require(builds.resolve() == builds and shutil.disk_usage(builds).free >= 10 * GIB)
        run = Path(tempfile.mkdtemp(prefix="hybrid-", dir=builds))
        print(f"run={run.name} commit={commit} free={shutil.disk_usage(run).free}", flush=True)
        # Import only the committed project, with no Library, IDE files or prior test results.
        source = run / "source.zip"
        git("-c", "core.autocrlf=false", "archive", "--format=zip", "-o", str(source), commit, "unity/Assets",
            "unity/Packages", "unity/ProjectSettings")
        with ZipFile(source) as archive:
            archive.extractall(run)
        project = run / "unity"
        require((project / "ProjectSettings/ProjectVersion.txt").read_text().splitlines() ==
                ["m_EditorVersion: " + PIN, "m_EditorVersionWithRevision: " + REVISION])
        before = snapshot(project)
        common = [str(project), "--editor-version", PIN, "--non-interactive"]
        counts = []
        for mode in ("EditMode", "PlayMode"):
            stage = mode
            xml = run / (stage + ".xml")
            inner, outer = PLAYMODE_LIMIT if mode == "PlayMode" else LIMIT
            unity(run, stage, outer, "test", *common, "--timeout", str(inner), "--mode", stage, "--output", str(xml), "--",
                  "-nographics", "-logFile", str(run / (stage + "-editor.log")))
            counts.append(test_count(xml))
            stage = mode + "-integrity"
            require(snapshot(project) == before)
            print(f"stage={mode} passed={counts[-1]} free={shutil.disk_usage(run).free}", flush=True)

        stage = "export"
        xcode = run / "xcode"
        report = run / "unity-build.json"
        log = run / "export-editor.log"
        unity(run, stage, LIMIT[1], "run", *common, "--timeout", str(LIMIT[0]), "--log-file", str(log), "--no-tail", "--",
              "-nographics", "-buildTarget", "iOS", "-executeMethod", "RoadsterRace.EditorTools.BuildIOS.Build",
              "-buildOutput", str(xcode), "-buildSummary", str(report))
        stage = "build-report"
        check_report(json.loads(report.read_bytes()))
        require(REVISION in log.read_bytes()[:4096].decode(errors="ignore"))
        stage = "export-integrity"
        require(snapshot(project) == before and clean_main() == commit)
        stage = "archive"
        partial = run / "export.partial"
        size = pack(xcode, partial, manifest(commit, *counts))
        sha = digest(partial)
        verify(partial, sha, commit)
        require(clean_main() == commit)
        partial.rename(run / "export.zip")
        print(f"stage=archive bytes={size} compressed={(run / 'export.zip').stat().st_size} "
              f"free={shutil.disk_usage(run).free} sha256={sha}")
        return 0
    except Exception as error:
        code = error.returncode if isinstance(error, subprocess.CalledProcessError) else 1
        print(f"FAIL stage={stage} exit={code}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(export())
