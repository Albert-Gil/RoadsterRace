# Protocol version 2 fixtures (NET-03.1.1)

Contract: [NET_PROTOCOL_V1.md](../../../docs/NET_PROTOCOL_V1.md), which describes version 2. The version 1 fixtures in [`../protocol`](../protocol) are unchanged.

## `protocol/`: message examples

- `valid/`: one example or more of each message.
- `invalid/`: `{ expect, detail, message }`. `expect` is the `reject` reason, `detail` the check that fails (`tools/duel-audit/net-messages.ts`). With `needs: "restore"`, every check that needs no race
  passes and only a restore into scratch state refuses the checkpoint; `ProtocolExampleTests` (C#) checks those.
- Too large for a file: a line of more than 16,384 samples. The test builds it.

`valid/checkpoint.json` is `coastal-launch-2p-1l` of `corpus-u2` at tick 600. Write the examples again after a rules, compiler, contact, track or checkpoint layout change:

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- checkpoints --race coastal-launch-2p-1l --tick 600 --out artifacts/state-600.json
node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/duel-audit/write-protocol-examples.mjs artifacts/state-600.json
```

## `traces/`: what the server receives and sends

The 26 traces of `../protocol/traces`, played by the TypeScript reference server and clients under the shared math (Q146), from the `corpus-u2` lines cut to x, z and time. One gzipped JSON file per trace:

| Field | Meaning |
| --- | --- |
| `race`, `circuit`, `laps`, `gridRotation`, `countdownTicks`, `timing` | The race. The timing is complete, with the trace's own values |
| `lines` | Each seat's line in the version 2 form |
| `boundaries` | Every server tick boundary with traffic. `at` is the wall tick, negative in the countdown; `tick` is the race tick before that boundary's step |
| `boundaries[].received` | Messages in the order the server read them, those from a fenced connection included |
| `boundaries[].sent` | Messages in the order the server sent them, before the network delays, loses or corrupts them. Only the order within one connection matters |
| `seat`, `connection` | The connection: seats from 0, connections from 1 per seat. A rejoin opens the next one |
| `lastBoundary` | The last boundary to run, with or without traffic |
| `ticks`, `hashes` | The server's last race tick, and its state hash at each tick from 0, 16 characters each |

**Where the reference is not the contract.** A comparison must allow for these, and the C# room needs its own tests for them:

- `checkpoint.state` is the JSON snapshot. The room's compact state must restore to `hash`.
- `welcome` has only `seat`, `round` and `lastSequence`. A received `join` has only a placeholder `seatKey`: the harness puts in the real identity.
- The `welcome` and `start` of each seat's first connection are not recorded: both had arrived before the first boundary. Those of a rejoin are.
- The reference never sends `finish`. The server's race ends in traces 24 and 25 only.
- The reference does not notice a dropped connection. It keeps sending on the old one until the rejoin fences it.

Record them again, after a change to the traces, `corpus-u2` or the reference server, by deleting `traces/` first:

```powershell
Set-Location C:\Users\alber\Documents\ChatGPT\RoadsterRace
node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs tools/duel-audit/record-server-traces.mjs --output fixtures/net/server/traces
```
