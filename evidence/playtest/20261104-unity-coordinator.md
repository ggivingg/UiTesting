# Unity execution coordinator verification — 2026-11-04

**Status: PARTIAL — coordinator and repeat reference validation pass; host service contention remains observable and recoverable, not eliminated.** Unity stays pinned to `6000.6.5f1`.

## Root-cause findings

- `unity license status` returned exit 0 with `License: active`, while the Editor repeatedly logged `Channel LicenseClient-air doesn't exist` and initialization/reconnect timeouts.
- The Licensing Client log records repeated failures to acquire `Unity-LicenseClient-air`, including at 21:25–21:30 UTC. This supports client IPC/mutex contention or an unresponsive client. It does not prove that every process holding the pipe was stale.
- During the controlled retry, process inspection found one batch Editor (the current attempt) and a Licensing Client. No competing Editor job was observed. Hub and Editor client launches occurred at separate points; there is not enough evidence to attribute the failure to concurrent Editors/agents.
- The Editor connected successfully to UPM's IPC stream before licensing failed. Earlier sandbox errors reported UPM local socket `EPERM`, which is a separate sandbox permission issue. Therefore licensing channel failure is not attributed solely to sandbox restrictions.
- In the final successful Editor log, Unity also initially reports `Channel LicenseClient-air doesn't exist`, then connects to the licensing channel in 0.64 seconds and initializes licensing in 0.31 seconds. The job passes on its first attempt. This validates treating the initial missing-channel line as transient and not retrying unless an actual initialization timeout/failure is logged.
- Host-level execution plus one bounded retry recovered from an IPC-failed first attempt. A subsequent direct coordinated run passed, then a full sequential EditMode/PlayMode run passed. This demonstrates recovery and repeatability in this session, not permanent elimination of Unity service failures.

## Implementation

- `tools/unity_execution.py`: per-user `flock` shared by worktrees; owner metadata and PID/project/timing; safe abandoned metadata recovery without unlinking; pinned bundle version and Hub license preflight; local Unix/TCP socket probe; process inspection; uncoordinated batch Editor rejection; log capture; one bounded licensing-only retry; process termination limited to the Editor child owned by the current coordinator.
- `tools/playtest_ui.py`: all batch Editor/test and interactive build launches use the coordinator.
- `tests/test_unity_execution.py`: mocked IPC health/failure, lock contention/recovery, restricted process inspection, one retry, and no shared-client termination.
- `docs/unity-editor-troubleshooting.md`: evidence-based diagnosis, safe recovery, and host permission boundary.

No Licensing Client process was terminated by the coordinator. One old client was stopped manually in the preceding investigation only after its failed Editor exited and no other Editor job remained; Hub license status then confirmed an active entitlement. This was not incorporated as automated recovery.

## Permissions required

The Python/generator/unit suite runs in the workspace sandbox. Unity validation was run with the narrow host boundary for `python3 tools/playtest_ui.py`, because preflight needs host `ps` process visibility and Unity/UPM require local Unix socket and loopback TCP bind permissions. The coordinator itself reports a permission-specific block if these are unavailable. It does not request broad system access.

## Results

| Run | Result |
|---|---|
| Python suite after coordinator changes | 18/18, exit 0 (`20261104-164003-python.log`) |
| Deterministic generator precheck | PASS (`20261104-164003-generation.log`) |
| Real Unity EditMode, first coordinator validation | Attempt 1 had licensing IPC failure; bounded retry reached compilation and exposed a pre-existing reference setup compile error (`DestroyImmediate` unresolved). The calls were qualified as `UnityEngine.Object.DestroyImmediate`; no HUD behavior changed. Logs: `20261104-163853-reference-editmode.log` and `...-attempt-1-licensing-diagnostics/`. |
| Real Unity EditMode, after compile fix | 4/4, exit 0 (`20261104-163933-reference-editmode.xml` / `.log`) |
| Repeated full reference Unity run | EditMode 4/4 and PlayMode 25/25, both exit 0 (`20261104-164003-reference-{editmode,playmode}.xml` / `.log`) |
| Final coordinator code verification | EditMode 4/4, exit 0 after log preservation and stricter licensing-error classification (`20261104-164327-reference-editmode.xml` / `.log`) |
| Final runner summary | `20261104-164003-summary.json` |

The real Unity tests completed on the first attempt of each successful run. The earlier failed attempt was handled by exactly one coordinator retry; the retry was not followed by destructive service cleanup.

## Limit

Success criteria ask for repeated validation without IPC failures. This session proves a safe recovery and multiple successful runs after host IPC permission was granted, but an IPC failure still occurred in the initial coordinator attempt. The shared Licensing Client behavior remains partly controlled by Unity Hub/host services. If the failure recurs after the bounded retry, preserve the captured logs and escalate; the coordinator intentionally will not kill or restart the shared client.
