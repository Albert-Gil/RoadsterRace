# B26.3 official four-hour Linux soak

**Disposition.** B26.3 failed on the pinned main bundle. Official runner passed. Idle Node resource counts showed growth.

The dry run validated one monitored PID, collection at both idle endpoints and full telemetry. The qualification used a fresh Linux server, one two-seat Newport Island room in repeated single-lap races, Radio off and Cup in memory. [GitHub Actions run](https://github.com/Albert-Gil/RoadsterRace/actions/runs/48657004460) · [Raw archive, provenance and checksums](results/b26-3-official-linux.tar.gz).

- Source commit 86c6b55d25df20558acebc45e7920d4c20653036, contract 10836fc1f810b7da1857d4e1b5199124, server bundle SHA-256 64dfdcda99ae1fd5ddb49c4fbc03d35ddc35685bcf36995a3cc80a15055232a9. Protocol 12, physics 22, compiler 21, seat ceiling 4, Node v24.22.3, server PID 2517.
- Run 2026-12-10T21:58:54.728Z to 2026-12-11T01:59:09.249Z. 240.25 minutes, 491 completed races, 0 race errors, 165 samples. Race duration median/p95 29305/29319 ms.
- RSS first/last 140.4/142.2 MiB, range 121.4–158.7 MiB. Whole-window OLS 1.217 MiB/h (gate strictly below 5). Diagnostic OLS from minute 60 0.681 MiB/h, late RSS 140.2–146.6 MiB.
- Half-hour sampled JS heap-used minima in MiB, cold through final: 22.08, 22.19, 22.57, 22.71, 22.63, 23.28, 23.13, 23.97. Idle heap-used first/last 22.08/24.32 MiB. Idle external first/last 5.10/4.72 MiB, array buffers 1.19/0.88 MiB.
- Open rooms first/last 0/0. File descriptors first/last 31/30 (official increase ≤2), timerfds 0/0, socket FDs 5/4. Node resource types at matching /stats responses: {"PipeWrap":2,"TCPServerWrap":1,"TCPSocketWrap":2,"Timeout":2} → {"PipeWrap":2,"TCPServerWrap":1,"TCPSocketWrap":1,"Timeout":3}.
- Peak completed-minute simulation step p95 0.137 ms, max step 3.385 ms, maximum rolling-hour discarded clock 0 ms. Process CPU over the sampled interval 12.35 ms/s.

The diagnostic late RSS fit and sampled heap minima describe retention after the cold start. The documented whole-window fit controls formal RSS acceptance. The workload and process measurements characterize this Linux job. The [earlier Windows run](2026-12-03-b26-soak-windows.md) retains its separate failed RSS result.
