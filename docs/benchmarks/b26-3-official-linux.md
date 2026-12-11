# B26.3 official four-hour Linux soak

**Owner disposition, 2026-12-11.** Albert accepted the lifecycle investigation and withdrew the unmet idle Node resource gate for B26.3. B26.3 is closed by owner disposition. The official qualification remains failed against the original criteria, and the original run and raw archive below remain the qualification record. The official runner passed.

The dry run validated one monitored PID, collection at both idle endpoints and full telemetry. The qualification used a fresh Linux server, one two-seat Newport Island room in repeated single-lap races, Radio off and Cup in memory. [GitHub Actions run](https://github.com/Albert-Gil/RoadsterRace/actions/runs/48657004460) · [Raw archive, provenance and checksums](results/b26-3-official-linux.tar.gz).

- Source commit 86c6b55d25df20558acebc45e7920d4c20653036, contract 10836fc1f810b7da1857d4e1b5199124, server bundle SHA-256 64dfdcda99ae1fd5ddb49c4fbc03d35ddc35685bcf36995a3cc80a15055232a9. Protocol 12, physics 22, compiler 21, seat ceiling 4, Node v24.22.3, server PID 2517.
- Run 2026-12-10T21:58:54.728Z to 2026-12-11T01:59:09.249Z. 240.25 minutes, 491 completed races, 0 race errors, 165 samples. Race duration median/p95 29305/29319 ms.
- RSS first/last 140.4/142.2 MiB, range 121.4–158.7 MiB. Whole-window OLS 1.217 MiB/h (gate strictly below 5). Diagnostic OLS from minute 60 0.681 MiB/h, late RSS 140.2–146.6 MiB.
- Half-hour sampled JS heap-used minima in MiB, cold through final: 22.08, 22.19, 22.57, 22.71, 22.63, 23.28, 23.13, 23.97. Idle heap-used first/last 22.08/24.32 MiB. Idle external first/last 5.10/4.72 MiB, array buffers 1.19/0.88 MiB.
- Open rooms first/last 0/0. File descriptors first/last 31/30 (official increase ≤2), timerfds 0/0, socket FDs 5/4. Node resource types at matching /stats responses: {"PipeWrap":2,"TCPServerWrap":1,"TCPSocketWrap":2,"Timeout":2} → {"PipeWrap":2,"TCPServerWrap":1,"TCPSocketWrap":1,"Timeout":3}.
- Peak completed-minute simulation step p95 0.137 ms, max step 3.385 ms, maximum rolling-hour discarded clock 0 ms. Process CPU over the sampled interval 12.35 ms/s.

The diagnostic late RSS fit and sampled heap minima describe retention after the cold start. The documented whole-window fit controls formal RSS acceptance. The workload and process measurements characterize this Linux job. The [earlier Windows run](2026-12-03-b26-soak-windows.md) retains its separate failed RSS result.


## B26.3 resource lifecycle follow-up — 2026-12-11

All six archived file checksums matched. All 165 official `/stats` samples reported zero open rooms. The cold sample had two Node `Timeout` resources and every subsequent sample had three. The separate Linux dry run showed the same counts, with two at startup and three after each of its three races. The observer sampled at HTTP response finish. The runner requested its next sample after leaving both seats, with a 50 ms pause before the next loop. That timing repeatedly caught a pending timer immediately after room disposal.

The Windows diagnostic used Node v24.20.0 and the same server entry SHA-256, release contract, Colyseus core 0.18.29 and WebSocket transport 0.18.5. A main-thread `async_hooks` preload captured creation stacks, async IDs and ref state at the same `/stats` response event and in an unref'd 500 ms background sampler. The race probe reused the archived runner's race path with Windows process counters omitted. Both probes used the built server with Radio off and in-memory Cup.

| Diagnostic | Cycles | Startup | First post-close sample | After drain |
| --- | ---: | --- | --- | --- |
| Two-seat Newport race, 97.7 s total | 3 completed, 0 race errors | 2 | 3 each time, extra timer 55–69 ms old | 2 after the final cycle, observed by 1.129 s after timer creation |
| Two-seat lobby create/join/leave, about 12 s | 5/5 | 2 | 3 each time, extra timer 61–66 ms old | 2 in 5/5 delayed samples, observed by 1.039–1.426 s in the background |

The two startup timers kept the same IDs within each process. They were the Colyseus matchmaker's 60 s stats interval and the WebSocket transport's 10 s ping interval. Each post-close sample added one new ref'd 1,000 ms one-shot created by `@colyseus/core` `Stats.persist()` from `MatchMaker.onClientLeaveRoom()`. The dependency clears the previous pending timeout before scheduling another and coalesces presence writes of room and client counts. Both startup timers remained after that one-shot cleared. The lobby control used `Connection: close` for every sample and had one socket at both endpoints. The race probe also observed the extra timer with a closing HTTP connection.

**Interpretation.** The third timer is bounded retention from presence bookkeeping. Cold and just-closed rooms were sampled at different points in its lifecycle. The official Linux archive contains counts, while the creation stacks and return to baseline were measured on Windows with the matching bundle. The evidence supports keeping the production code as shipped.

**Reason for withdrawing the gate.** The cold endpoint preceded room activity, while the final endpoint sampled immediately after a room closed. The 2 → 3 difference captured Colyseus’ bounded, coalesced 1 s presence timer. The matching-bundle Windows probes returned to two timers after the pending write drained and identified no application-level leak. The owner accepted this attribution with the Linux evidence limitation above and closed the task without another four-hour run or a production change. The original duration, RSS, race-error and other resource criteria remain recorded.
