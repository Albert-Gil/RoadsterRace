"""U1.2.2 owner dispatch. Default to harmless text. Build only an explicitly named, verified export."""
import hashlib
import http.client
import json
from pathlib import Path
import re
import ssl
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
EXCHANGE = ["delivery.sealed", "receiver.pub"]


def api(path, body=None, *options):
    return subprocess.run(["gh", "api", "--hostname", "github.com", "-H",
                           "X-GitHub-Api-Version: 2026-03-10", *options, path],
                          input=body, capture_output=True, timeout=600 if path.startswith("https://uploads.") else 30,
                          check=True).stdout


def post(path, **values):
    return json.loads(api(path, json.dumps(values).encode(), "--input", "-"))


def reason(error):
    # Never the text of an error: it can hold an address or an answer. A refused certificate is named by OpenSSL's own words.
    if isinstance(error, ssl.SSLCertVerificationError):
        return "certificate refused, code %d: %s" % (error.verify_code, error.verify_message)
    return type(error).__name__


def unexpired(der):
    look = ssl.SSLContext(ssl.PROTOCOL_TLS_CLIENT)
    try:
        look.load_verify_locations(cadata=der)
    except ssl.SSLError:
        return False
    found = look.get_ca_certs()
    return len(found) == 1 and ssl.cert_time_to_seconds(found[0]["notAfter"]) > time.time()


def trust():
    # Every check of the connection stays on. Windows also hands Python expired authorities, and Python prefers one of them to the
    # valid certificate of the same name that GitHub sends, so it refuses GitHub (OI-30). They are left out here and nowhere else.
    if not hasattr(ssl, "enum_certificates"):
        return ssl.create_default_context()
    server = ssl.Purpose.SERVER_AUTH.oid
    kept = [der for store in ("CA", "ROOT") for der, encoding, use in ssl.enum_certificates(store)
            if encoding == "x509_asn" and (use is True or server in use) and unexpired(der)]
    require(kept)  # With nothing to trust, Python would fall back to the whole store.
    return ssl.create_default_context(cadata=b"".join(kept))


def anonymous_denied(host, path):
    # No cookies or authentication. A redirect could itself grant access.
    conn = http.client.HTTPSConnection(host, timeout=15, context=trust())
    try:
        conn.request("GET", path, headers={"User-Agent": "roadster-transfer-probe",
                                          "Accept": "application/octet-stream"})
        status = conn.getresponse().status
    except Exception as error:
        print("anonymous %s: no answer (%s)" % (host, reason(error)), flush=True)
        raise
    finally:
        conn.close()
    print("anonymous %s: %d" % (host, status), flush=True)
    require(status == 404)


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


def finish_run(run_id):
    # A live run can still upload an exchange artifact. Cancel it and require GitHub to report it completed.
    path = BASE + "/actions/runs/" + str(run_id)
    cancelled = False
    for delay in (0, 5, 10, 20, 30, 60):
        if delay:
            time.sleep(delay)
        try:
            if json.loads(api(path))["status"] == "completed":
                return
            if not cancelled:
                api(path + "/cancel", None, "-X", "POST")
                cancelled = True
        except (subprocess.CalledProcessError, subprocess.TimeoutExpired):
            continue  # Includes a run that completed just before the cancel request.
    raise ValueError("run still active")


def list_exchange(run_id):
    found = []
    for item in json.loads(api(BASE + "/actions/runs/" + str(run_id) + "/artifacts"))["artifacts"]:
        if item["name"] in EXCHANGE:
            require(type(item["id"]) is int)
            found.append((item["name"], item["id"]))
    return sorted(found)


def clear_exchange(run_id, received):
    # A successful receive proves that both artifacts exist, so each must be listed exactly once.
    # Otherwise either may be absent: stop the run, then keep listing so a late entry is still found.
    if not received:
        finish_run(run_id)
    found = []
    for delay in (0, 2, 5, 10):
        if delay:
            time.sleep(delay)
        listed = list_exchange(run_id)
        if received:
            found = listed
            if [name for name, _ in found] == EXCHANGE:
                break
        else:
            found = sorted({*found, *listed})
    require(not received or [name for name, _ in found] == EXCHANGE)
    paths = [BASE + "/actions/artifacts/" + str(item) for _, item in found]
    for path in paths:
        api(path, None, "-X", "DELETE")
    for path in paths:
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
        received = False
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
            received = True
        finally:
            previous = stage
            stage = "draft-cleanup"
            remove_draft(path, tag, endpoint)
            print("stage=draft-cleanup exit=0", flush=True)
            if run_id is not None:
                stage = "exchange-cleanup"
                clear_exchange(run_id, received)
            stage = previous
        print("stage=private-download exit=0" if source else "stage=transfer-probe exit=0")
        return 0
    except Exception as error:
        print("reason: " + reason(error), file=sys.stderr)
        print(f"FAIL stage={stage} exit=1", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(probe())
