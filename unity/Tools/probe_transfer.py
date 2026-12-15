"""Q128 transfer preflight. Only fixed harmless bytes ever leave this machine."""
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

from export_ios import clean_main, git, require

REPO = "Albert-Gil/RoadsterRace"
BASE = "repos/" + REPO
PAYLOAD = b"RoadsterRace U1.2.2 transport check\n"
ASSET = "probe.txt"


def api(path, body=None, *options):
    return subprocess.run(["gh", "api", "--hostname", "github.com", "-H",
                           "X-GitHub-Api-Version: 2026-03-10", *options, path],
                          input=body, capture_output=True, timeout=30, check=True).stdout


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
    try:
        api(path, None, "--include")
    except subprocess.CalledProcessError as error:
        require(re.match(rb"HTTP/\S+ 404\b", error.stdout))
        return
    raise ValueError("resource retained")


def remove_draft(path, tag, asset_path):
    current = json.loads(api(path))
    require(current["draft"] is True and current["tag_name"] == tag)
    api(path, None, "-X", "DELETE")
    confirm_deleted(path)
    if asset_path:
        confirm_deleted(asset_path)


def probe():
    stage = "preflight"
    try:
        require(sys.argv[1:] == ["--owner-quota-confirmed"])
        commit = clean_main()
        require(commit == git("rev-parse", "origin/main") == json.loads(api(BASE + "/commits/main"))["sha"])
        require(json.loads(api("user"))["login"] == "Albert-Gil")
        tag = "u122-probe-" + uuid4().hex
        stage = "draft"
        draft = post(BASE + "/releases", tag_name=tag, target_commitish=commit, draft=True,
                     name="U1.2.2 temporary transfer check (do not publish)")
        require(type(draft["id"]) is int)
        path = BASE + "/releases/" + str(draft["id"])
        endpoint = None
        print("probe draft=%d" % draft["id"], flush=True)
        try:
            require(draft["draft"] is True and draft["tag_name"] == tag)
            stage = "probe-upload"
            # uploads.github.com rejected the pipe with HTTP 400. A regular file gives gh a known size.
            with tempfile.TemporaryDirectory() as folder:
                probe_file = Path(folder) / ASSET
                probe_file.write_bytes(PAYLOAD)
                asset = json.loads(api("https://uploads.github.com/" + path + "/assets?name=" + ASSET,
                                       None, "-H", "Content-Type: application/octet-stream", "--input", str(probe_file)))
            require(type(asset["id"]) is int)
            endpoint = BASE + "/releases/assets/" + str(asset["id"])
            require(asset["digest"] == "sha256:" + hashlib.sha256(PAYLOAD).hexdigest())
            stage = "anonymous-denial"
            anonymous_denied("api.github.com", "/" + endpoint)
            anonymous_denied("github.com", "/" + REPO + "/releases/download/" + tag + "/" + ASSET)
            stage = "owner-read"
            require(api(endpoint, None, "-H", "Accept: application/octet-stream") == PAYLOAD)
            stage = "dispatch"
            run = post(BASE + "/actions/workflows/unity-ios-hybrid.yml/dispatches",
                       ref="main", inputs={"commit": commit, "probe_asset": str(asset["id"])})
            run_id = run["workflow_run_id"]
            require(type(run_id) is int)
            print("probe run=%d" % run_id, flush=True)
            stage = "runner-read"
            deadline = time.monotonic() + 600
            while time.monotonic() < deadline:
                status = json.loads(api(BASE + "/actions/runs/" + str(run_id)))
                require(status["head_sha"] == commit and status["event"] == "workflow_dispatch"
                        and status["run_attempt"] == 1 and status["actor"]["login"] == "Albert-Gil")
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
            print("stage=draft-cleanup exit=0")
            stage = previous
        print("stage=transfer-probe exit=0")
        return 0
    except Exception:
        print(f"FAIL stage={stage} exit=1", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(probe())
