# B26.3 Windows four-hour soak review

**Disposition.** The 241.1-minute Windows run completed 1,112 cycles (556 per loop) with zero errors. The runner correctly emitted `pass=false` against its declared RSS gate. The trace is consistent with a bounded increase in the resident working set under this load. It provides no evidence of progressive memory growth after stabilization, and it does not establish B26.3 acceptance on `main`.

## Raw evidence and regressions

Local Node v24.20.0, Windows, server PID 4440. Workload ran from 2026-12-03T09:51:37.396Z to the end checkpoint at 2026-12-03T13:52:44.415Z. The 2,889 probe rows in that interval were spaced 4.991–5.016 s apart. Regressions are ordinary least squares of RSS in MiB against elapsed hours. Both runners label bytes divided by 1,048,576 as MB. All fits below stop at the end checkpoint. The live probe file also contains rows outside the run. The Windows runner reads its probe immediately but filters only by lower timestamp. Re-running that analysis later on the still-appending file would include idle samples and can produce an apparent pass. A reusable runner must bind samples to the server PID and both run timestamps.

| Rows used | Samples | RSS MiB/h | Interpretation |
| --- | ---: | ---: | --- |
| Entire measured run | 2,889 | +15.558 | Includes the initial working-set change |
| Prespecified 15-minute warm-up excluded | 2,709 | **+9.294** | Reproduces the formal failure, limit strictly below 5 |
| From minute 30 | 2,530 | +1.087 | Sensitivity check, still includes the end of the rise |
| From minute 45 | 2,350 | +0.664 | Diagnostic plateau |
| From minute 60 | 2,170 | +0.556 | Diagnostic plateau |
| From minute 75 | 1,990 | +0.399 | Diagnostic plateau, near the first clearly stabilized idle checkpoint |
| Idle checkpoints after the baseline | 4 | +0.274 | Regression on the last probe in each actual idle window |

Idle RSS was 85.676, 203.457, 205.027, 204.539 and 204.410 MiB. All five idle windows had zero rooms, three active non-timer resources and two active timers. The probe saw two `TTYWrap` resources and one `TCPServerWrap`. Simulation backlog was zero, hourly simulation-step p95 was 0.176–0.190 ms, and median/p95 cycle time was 25.217/25.243 s.

RSS rose unevenly, with an early drop near minute 10. At the 15-minute baseline it was 85.7 MiB. Around minutes 30–31 it moved through 200 MiB at PID 4440. From minute 75 through the end, RSS ranged from 201.53 to 206.30 MiB (median 204.45). The minimum `heapUsed` in each 30-minute bin from minute 60 ranged from 22.63 to 23.59 MiB. Idle `heapUsed` fell from 70.75 MiB at the first stabilized checkpoint to 57.53 MiB at the end. Post-75-minute `external` and `arrayBuffers` slopes were both close to zero. The half-hour lows are observed samples rather than forced-GC baselines.

After the runner finished and outside every regression, the same PID's RSS later fell from 204.26 to 68.66 MiB between adjacent idle samples, while `heapUsed` was 24.50 and 24.52 MiB and `external` and `arrayBuffers` were unchanged. This confirms that most of that RSS delta was separable from live JS heap and those reported buffers. The logs cannot assign the increase to V8 heap capacity, generated code, native allocator retention, or Windows paging. The stable memory floor and resource counts weigh against a progressive leak during this workload. The absolute ~205 MiB plateau still matters for hosting headroom. [Node memory metrics](https://nodejs.org/download/release/latest-v24.x/docs/api/process.html#processmemoryusage) · [Windows working set](https://learn.microsoft.com/en-us/windows/win32/procthread/process-working-set)

Evidence retained in the repo includes the [runner JSONL](results/2026-12-03-b26-soak-windows-runner.jsonl.gz), the [in-window probe JSONL](results/2026-12-03-b26-soak-windows-probe.jsonl.gz), and the [two post-run idle samples](results/2026-12-03-b26-soak-windows-post-run.jsonl). The gzip files decompress to JSONL. Select the runner's run start through the end checkpoint's `to` inclusive before fitting. Raw runner SHA-256 is `fd767ff209c353db7c882306a1d9203218fe535c8dff654d864401f5746badf3`. In-window probe SHA-256 is `face97b1ebd9717538b5f31cb314b89bd3e245069adbbed943ddded48a978087`.

## Provenance and runner equivalence

The Windows run logged `revision:null` and contract `0a192cfeb29744515428474b9e0e05a9`. The local `dist-server/contract.json` matches. Rebuilding the owner's local source reproduced that contract and the exact local bundle bytes (SHA-256 `19b5734dd34206ef06f6d7e6a15539408eac2c0c2d4043ca1147d4582ceed2ce`). The source reports protocol 10. The GitHub `main` revision at run start, `a7e69e6a4`, already had protocol 11. Twelve of 68 hashed source/lockfile inputs differ from that revision, including `duel-room.ts`, `room-machine.ts` and Cup code. The current `main` server source and lockfile (70 inputs verified against `448d313d`) rebuilt to `ec103cc1ba39c093a6176a1a36dabf41`. The Windows run did not capture a bundle digest at launch, so this verifies a matching local bundle and identifies the revision gap, without assigning an exact source commit to PID 4440.

The official [runner](../../tools/duel-audit/bench-soak.mjs) was introduced at [`09ae420d`](https://github.com/Albert-Gil/RoadsterRace/commit/09ae420d0). The Windows runner and probe were local deliverables under `Claude outputs/b26-soak/`. Their SHA-256 values were `f483f96317ef96759e9cd8291717af85962d72d9b434062186a7283a92c252d2` and `15986526557284ce22f40322968dc2221cc704d3179b0b27e93c4809064c4429`.

| Dimension | Official runner on `main` | Claude's Windows runner |
| --- | --- | --- |
| Race workload | One room sequentially, one Newport lap, two seats by default, practice lines at 8 and 8.1. Draw, acknowledge staging, finish, leave. | Two concurrent loops, two seats per room, one Newport lap, paces 8 and 8.15. Sends one guest Thrust per race, without gating on the ability outcome. Periodic quiet pauses between races for checkpoints. |
| Isolation and identity | Spawns a fresh bundle with Radio off and Cup memory mode. Records revision, contract, protocol, physics, compiler, max seats, PID and bundle SHA-256. | Uses an externally started server and probe, with a prior three-minute smoke on the same probe. Checks protocol, physics, compiler, Newport version and Radio off. Records revision and contract, with no bundle hash or max-seat check. |
| Sampling | Linux `/proc` RSS, file descriptors and timerfds, nominally every 60 s at race boundaries plus final. Fits the whole run. | Node `memoryUsage` and active event-loop resource types every 5 s. Fits after 15 min and compares idle checkpoints. These counts cannot substitute for Windows kernel handles or Linux descriptors/timerfds. |
| Gates | RSS <5 MiB/h, zero race errors, at least 98% of planned duration, first-to-last FD increase ≤2 and no timerfd increase for runs ≥1 h. | RSS <5 MiB/h, no growth in sampled idle handles/timers, errors ≤1%, and complete handle observations. No separate duration gate. |

There is useful workload overlap, but the runners are **not equivalent** for formal acceptance. Linux timerfds and Node active timers also have different semantics. [Node active resource API](https://nodejs.org/download/release/latest-v24.x/docs/api/process.html#processgetactiveresourcesinfo)

## Follow-up decision

Keep the formal fail and B26.3 open. The plateau and lack of a rising observed heap floor do not justify production code or configuration changes. A full repeat of this Windows run would leave the same equivalence and provenance gaps.

For a later owner-approved attempt, use an identified `main` bundle and keep the existing <5 MiB/h, zero-error and resource gates. Prefer the official workload and Linux metrics. If a Windows alternative is needed, first align concurrency, race inputs, duration/error policy and sampling. Record the bundle hash, revision and both OS process handles and Node resource categories. A short calibration can log V8 heap capacity and Windows private bytes alongside RSS to help distinguish committed memory from resident pages.

A prospective warm-up is technically justified for estimating sustained growth. Candidate protocol is a fixed 60-minute preconditioning period with the same workload and two scheduled idle observations. Then start a separate, full four-hour measurement on the same process. Report the cold trajectory, absolute plateau, and both slopes. If the predeclared stabilization check fails, record an inconclusive steady-state fit without shifting the boundary. Keep the official cold-window result as the formal result until the revised measurement protocol and stability check are approved. Retrospective cutoffs are diagnostic and carry no acceptance credit.


### B26.3 verification checklist for a future approval

1. Use the official Linux runner at a pinned `main` revision. Record its SHA, the server bundle hash, `/health` revision/contract, PID, Node version and the settings it verifies. Use the standard Newport room lifecycle workload, with one room and two seats unless a separately recorded workload is requested.
2. Validate the evidence collection in a short dry run. Retain raw readings and timestamps, require a single monitored PID and a known final sample, and capture idle resource snapshots before and after the load. For Windows equivalence, also measure OS process handles and private bytes, match the workload and gate definitions, and ensure the probe cannot include post-run readings.
3. Run the existing four-hour qualification with RSS slope strictly below 5 MiB/h, zero race errors and the existing duration/resource checks. Report both the runner's descriptor result and idle handle/timer growth against §12. A separately proposed 60-minute preconditioning phase requires explicit method approval. It has no bearing on the recorded Windows failure.

The archived samples were independently refit during the B14.1 review. The formal +9.294 MiB/h and post-75-minute +0.399 MiB/h results reproduce. Keep the next long run pending until the owner approves method and scheduling. B14's short host preflight does not supply B26.3 evidence.
