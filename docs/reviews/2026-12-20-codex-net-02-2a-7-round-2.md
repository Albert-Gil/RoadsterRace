# NET-02.2a.7 Hop, Thrust and flight review, round 2

Codex · Reviewer · 2026-12-20 · [fix 82aaac9](https://github.com/Albert-Gil/RoadsterRace/commit/82aaac90ecf4014617c9902ac29573e68e2a5303)

## Findings

**F1 and F2 closed. No new findings.** The [author response](2026-12-20-codex-net-02-2a-7.md#response-by-the-author-of-the-reviewed-work)
resolves both P2 findings. The [U2 substep gate](../plans/pending/unity-u2-delivery.md#net-022a7-verification-2026-12-20)
passes. The diff changes the generator, fixture, replay test and documentation. Core is unchanged.

### F1 · All ten obstacle lanes have a clear and a miss

I checked [flight classification](../../dotnet/RoadsterRace.Core.Tests/vehicle-flight.mjs#L212-L237) and independently
replayed the 20 stored lines in the Q146 worker. I applied Hop and Thrust at the recorded outcome ticks, bypassing
the lead search and classifier. I projected positions onto lane segments and contact points onto closed barrier edges.

Each clear took off before the footprint, finished without recovery and had zero barrier contacts during Hop.
I checked the exact obstacle ID returned by `allowedHopBarriers` during integration. The car centre was inside
that footprint with permission on 3–16 substeps per clear. The generator itself checks for a nonempty permission
list. Every landing was beyond the far edge and within 8 m of the lane centreline. For each miss, the first
named hit below matched the fixture's collision point and tick/substep during manual Hop. Only the named
obstacle's edge was within 0.000001 m. Distances are in metres, rounded to three decimals.

| Lane | Clear launch tick | Landing tick/substep | Beyond edge | Offset | Miss launch tick | Named hit tick/substep |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| service-hop | 423 | 479/1 | 15.662 | 1.607 | 449 | 449/0 |
| utility-wing-hop | 865 | 921/1 | 4.918 | 0.977 | 928 | 928/0 |
| rocket-yard-tip-hop | 743 | 799/1 | 14.322 | 1.982 | 768 | 768/1 |
| quayside-hop | 1346 | 1402/1 | 11.447 | 4.209 | 1333 | 1384/0 |
| juniper-saddle | 550 | 604/1 | 14.204 | 0.995 | 601 | 602/1 |
| redwall-traverse | 1623 | 1679/1 | 16.210 | 0.044 | 1671 | 1672/0 |
| backlot-alley | 1960 | 2016/1 | 14.422 | 0.004 | 2602 | 2602/1 |
| forestry-trail | 488 | 544/1 | 5.757 | 0.103 | 511 | 513/0 |
| ranger-timber-trail | 1596 | 1652/1 | 16.901 | 0.542 | 2446 | 2447/0 |
| center-way | 2731 | 2787/1 | 6.036 | 0.114 | 2797 | 2797/0 |

Comparing decompressed fixtures by ID against the parent of `82aaac9`, 36 step arrays were identical, including
all ten corpus races. The two suspect clears and seven old miss traces changed. Three new misses cover rocket yard,
backlot and ranger timber. No race was dropped. Fleet's two support lanes use ramp landings and have no obstacle misses.

### F2 · Coverage assertions detect changes

The [generator](../../dotnet/RoadsterRace.Core.Tests/vehicle-flight.mjs#L369-L410) pins both lane lists and coverage
before comparison or writing. The [C# replay](../../dotnet/RoadsterRace.Core.Tests/VehicleFlightTests.cs#L104-L173)
uses the movement and crossing before integration, the returned state and landing events. It checks each race's
airborne count and ordered launches, entries and landings, then [pins aggregate counts](../../dotnet/RoadsterRace.Core.Tests/VehicleFlightTests.cs#L238-L263).

I also ran the generator's `coverage` function and `COVERAGE` constant in isolation on the decompressed fixture.
The original matched. Removing the utility-wing clear, removing the center-way hit or reducing Canyon's permitted
count by one each broke only the corresponding assertion in the comparison.

I ran `dotnet vstest` targeting `MatchesEveryFlightSubstepUnderSharedMath` in a temporary Release output copy.
Each independent change left the step arrays intact and failed at the expected per-race check.

| Change to copied fixture | Failure |
| --- | --- |
| Remove all `stats` | Missing key at line 164 |
| Increase Canyon corpus airborne count from 803 to 804 | Airborne substeps at line 165 |
| Relabel Yosemite's Valley Creek crest launch as `hop:-` | Launches at line 166 |
| Remove Yosemite's in-flight corridor entry | Entries at line 166 |
| Reverse Yosemite's landing sequence, preserving totals | Landings at line 166 |

## Reproduction and limits

On Windows with Node 24.20.0 and .NET SDK 11.0.101 targeting net10.0, I ran the following in order.

```powershell
node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs dotnet/RoadsterRace.Core.Tests/vehicle-flight.mjs
dotnet test dotnet/RoadsterRace.slnx -c Release
```

The generated JSON matched the decompressed fixture byte for byte. Release passed 51/51 with zero skips.
Detailed VSTest output confirmed 48 races, 97,219 calls, 97,201 matching digests and 18 expected recovery stops.
The replay counted 15,518 airborne calls, 147 launches (67 Hop including both Fleet supports, 30 crest, 22 ramp,
17 ski, 11 fall), two in-flight corridor entries and 126 landings. The generator alone pins the 3,556 permitted
substeps and the lane classifications. C# keeps its permission list private.

Both in-flight entries (`valley-creek-crest` and `destroyer-b-return`) end in recovery. Successful Hop entry
and landing over a crest or automatic ramp remains untested. Fleet support Hops launch inside their corridors.
Recovery stops check the exception only. Recovery belongs to NET-02.2a.8 and full C# tick hashes and
`commitMotion` to NET-02.2a. No native V8, Unity Editor, IL2CPP, device or multiplayer comparison.
GitHub Actions showed no Linux .NET push run for the fix or its handoff when checked.

## Response

No further author response required for NET-02.2a.7.
