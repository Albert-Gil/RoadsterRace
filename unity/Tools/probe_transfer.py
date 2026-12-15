"""U1.2.2 owner dispatch. Default to harmless text. Build only an explicitly named, verified export."""
import hashlib
import http.client
import json
from pathlib import Path
import re
import subprocess
import sys
import tempfile
import time
from uuid import uuid4

from export_ios import ROOT, clean_main, git, require
from hybrid_archive import verify

REPO = "Albert-Gil/RoadsterRace"
BASE = "repos/" + REPO
PAYLOAD = b"RoadsterRace U1.2.2 transport check\n"
ASSET = "probe.txt"


def api(path, body=None, *options):
    return subprocess.run(["gh", "api", "--hostname", "github.com", "-H",
                           "X-GitHub-Api-Version: 2026-03-10", *options, path],
                          input=body, capture_output=True, timeout=600 if path.startswith("https://uploads.") else 30,
                          check=True).stdout


def post(path, **values):
    return json.loads(api(path, json.dumps(values).encode(), "--input", "-"))


def anonymous_denied(host, path):
    # No cookies or authentication. A redirect could itself grant access.
    conn = http.client.HTTPSConnection(host, timeout=15)
    try:
        conn.request("GET", path, headers={"User-Agent": "roadster-transfer-probe",
                                          "Accept": "application/octet-stream"})
        require(conn.getresponse().status == 404)
    finally:
        conn.close()


def confirm_deleted(path):
    # A successful DELETE can precede disappearance from a subsequent GET.
    # Retry only the read and still require an explicit 404.
    for delay in (0, 2, 5, 10):
        if delay:
            time.sleep(delay)
        try:
            api(path, None, "--include")
        except subprocess.CalledProcessError as error:
            if re.match(rb"HTTP/\S+ 404\b", error.stdout):
                return
            require(not re.match(rb"HTTP/\S+ (401|403)\b", error.stdout))
        except subprocess.TimeoutExpired:
            continue
    raise ValueError("deletion unconfirmed")


def remove_draft(path, tag, asset_path):
    current = json.loads(api(path))
    require(current["draft"] is True and current["tag_name"] == tag)
    api(path, None, "-X", "DELETE")
    confirm_deleted(path)
    if asset_path:
        confirm_deleted(asset_path)


def clear_exchange(run_id):
    endpoint = BASE + "/actions/runs/" + str(run_id) + "/artifacts"
    deleted = []
    for item in json.loads(api(endpoint))["artifacts"]:
        if item["name"] in ("delivery.sealed", "receiver.pub"):
            require(type(item["id"]) is int)
            path = BASE + "/actions/artifacts/" + str(item["id"])
            api(path, None, "-X", "DELETE")
            deleted.append(path)
    for path in deleted:
        confirm_deleted(path)


def probe():
    stage = "preflight"
    try:
        require(sys.argv[1:2] == ["--owner-quota-confirmed"])
        commit = clean_main()
        require(commit == git("rev-parse", "origin/main") == json.loads(api(BASE + "/commits/main"))["sha"])
        require(json.loads(api("user"))["login"] == "Albert-Gil")
        inputs = {"commit": commit}
        source = None
        digest = hashlib.sha256(PAYLOAD).hexdigest()
        if len(sys.argv) != 2:
            require(len(sys.argv) == 5 and sys.argv[2] == "--build")
            folder, digest = sys.argv[3:]
            require(re.fullmatch("hybrid-[a-z0-9_]{8}", folder) and re.fullmatch("[a-f0-9]{64}", digest))
            source = ROOT / "unity/Builds" / folder / "export.zip"
            require(source.resolve() == source)
            verify(source, digest, commit)
            inputs["digest"] = digest
        tag = ("u122-export-" if source else "u122-probe-") + uuid4().hex
        stage = "draft"
        draft = post(BASE + "/releases", tag_name=tag, target_commitish=commit, draft=True,
                     name="U1.2.2 temporary transfer check (do not publish)")
        require(type(draft["id"]) is int)
        path = BASE + "/releases/" + str(draft["id"])
        endpoint = None
        run_id = None
        print("temporary draft=%d" % draft["id"], flush=True)
        try:
            require(draft["draft"] is True and draft["tag_name"] == tag)
            stage = "upload"
            # uploads.github.com rejected the pipe with HTTP 400. A regular file gives gh a known size.
            with tempfile.TemporaryDirectory() as folder:
                probe_file = Path(folder) / ASSET
                probe_file.write_bytes(PAYLOAD)
                upload = source or probe_file
                asset = json.loads(api("https://uploads.github.com/" + path + "/assets?name=" + upload.name,
                                       None, "-H", "Content-Type: application/octet-stream", "--input", str(upload)))
            require(type(asset["id"]) is int)
            endpoint = BASE + "/releases/assets/" + str(asset["id"])
            require(asset["digest"] == "sha256:" + digest)
            stage = "anonymous-denial"
            anonymous_denied("api.github.com", "/" + endpoint)
            anonymous_denied("github.com", "/" + REPO + "/releases/download/" + tag + "/" + upload.name)
            if not source:
                stage = "owner-read"
                require(api(endpoint, None, "-H", "Accept: application/octet-stream") == PAYLOAD)
            stage = "dispatch"
            inputs["probe_asset"] = str(asset["id"])
            run = post(BASE + "/actions/workflows/unity-ios-hybrid.yml/dispatches",
                       ref="main", inputs=inputs)
            run_id = run["workflow_run_id"]
            require(type(run_id) is int)
            print("workflow run=%d" % run_id, flush=True)
            stage = "runner-read"
            deadline = time.monotonic() + 600
            while time.monotonic() < deadline:
                status = json.loads(api(BASE + "/actions/runs/" + str(run_id)))
                require(status["head_sha"] == commit and status["event"] == "workflow_dispatch"
                        and status["run_attempt"] == 1 and status["actor"]["login"] == "Albert-Gil")
                if source and status["status"] == "in_progress":
                    jobs = json.loads(api(BASE + "/actions/runs/" + str(run_id) + "/jobs"))["jobs"]
                    if any(step["name"] == "Receive and verify the private download" and
                           step["conclusion"] == "success" for job in jobs for step in job.get("steps", [])):
                        break
                if status["status"] == "completed":
                    require(status["conclusion"] == "success")
                    break
                time.sleep(10)
            else:
                raise TimeoutError
        finally:
            previous = stage
            stage = "draft-cleanup"
            remove_draft(path, tag, endpoint)
            print("stage=draft-cleanup exit=0", flush=True)
            if run_id is not None:
                stage = "exchange-cleanup"
                clear_exchange(run_id)
            stage = previous
        print("stage=private-download exit=0" if source else "stage=transfer-probe exit=0")
        return 0
    except Exception:
        print(f"FAIL stage={stage} exit=1", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(probe())
