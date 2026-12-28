# Unity execution coordination and licensing IPC

uiNity automated Unity jobs use `tools/unity_execution.py`, imported by `tools/playtest_ui.py`. The supported Editor remains Unity `6000.6.5f1`.

## Evidence and root-cause assessment

The 2026-11-04 retries showed an active Unity Personal entitlement (`unity license status`: exit 0, `License: active`) while Editor `6000.6.5f1` could not connect to `LicenseClient-air`. Editor logs report `Channel LicenseClient-air doesn't exist`, licensing initialization timeouts at 60–75 seconds, and later reconnect attempts. The Licensing Client log at `~/Library/Logs/Unity/Unity.Licensing.Client.log` contains repeated `Failed to acquire global mutex Unity-LicenseClient-air` entries, including during both retries. The Editor log also shows that UPM connected successfully to `Upm-17308` and then licensing failed. This distinguishes the observed Editor licensing failure from a general inability to create all local IPC sockets.

Process inspection during the retry found one batch Editor (the current job), one old Editor-bundled Licensing Client, and a Hub licensing process at different points. No second Editor job was observed at the time of the controlled retry. The old client did hold the shared named pipe/mutex, but its mere presence did not establish that it was stale or unresponsive. It was stopped only after the failed Editor had exited and inspection showed no other Editor depended on it. A later Hub restart did not fix the Editor connection. Therefore the logs support **licensing IPC/client ownership contention or client unresponsiveness**, but do not prove a single root cause or establish that sandbox restrictions caused the named-pipe failure. Earlier sandbox runs separately showed `listen EPERM` for UPM sockets; that is a distinct execution-permission failure.

Evidence files include `evidence/playtest/20261104-162739-reference-editmode.log`, `evidence/playtest/20261104-162506-reference-editmode.log`, and `~/Library/Logs/Unity/Unity.Licensing.Client.log` (host log, not copied into the repository). The latter logged mutex acquisition failures at 21:25–21:30 UTC. The active entitlement and the broken Editor IPC channel are separate health signals.

## Coordinator behavior

- A per-user lock in `~/Library/Caches/uiNity/unity-execution.lock` serializes automated jobs across uiNity worktrees and agents.
- Lock ownership uses kernel `flock`; the lock file is never deleted. A crashed process releases the OS lock automatically. The next owner records previous metadata as abandoned only after acquiring the lock.
- Metadata records coordinator job ID/PID/identity, project, start time, Editor PID/command, exit code, and completion time.
- The Hub license check and local IPC probes are separate from process presence. An active Licensing Client process is reported but is not itself treated as unhealthy.
- An uncoordinated `-batchmode` Editor blocks a new job. A GUI Editor and a shared Licensing Client are reported without being killed.
- Unity jobs have a 30-minute execution bound. Licensing-marked Editor failures capture the Editor log and best-effort copies of Editor/Licensing Client host logs, wait a bounded interval, rerun preflight, and retry once. A timed-out/interrupted job terminates only the Editor child launched by this coordinator. Shared clients are never signaled.
- No lock is broken based on age. If the lock wait expires, diagnostics name the current owner metadata.

## Sandbox and host permissions

Safe inside the workspace sandbox: generator and Python unit tests; source inspection; lock behavior in temporary directories; deterministic report processing.

Unity Editor jobs require a narrowly scoped host execution of the runner because the Editor/UPM need local Unix socket and loopback port creation, host process inspection is required to identify competing batch jobs, and Unity Hub licensing status reads host-managed service state. Run only the pinned validation command with host permission, for example:

```sh
python3 tools/playtest_ui.py --scope reference --platform EditMode
```

The same approved prefix can be used for the reference/consumer runner. Do not grant unrestricted system access. If `ps` or the IPC probe is denied, the coordinator stops with a diagnostic identifying the missing host capability; do not bypass the sandbox or launch Unity outside the coordinator.

## Diagnosing a blocked preflight

1. Run `unity license status` and confirm an active entitlement. An inactive license requires Unity Hub sign-in/activation; do not alter license files.
2. Review the coordinator’s observed process list. A Licensing Client’s presence is normal. A second batch Editor is a conflict; wait for it or ensure it is launched through the coordinator.
3. Check the IPC probe message. `EPERM` on Unix socket or loopback bind means the command needs the narrow host execution permission above.
4. On a licensing IPC failure, inspect the captured Editor and Licensing Client logs. The coordinator performs at most one retry and never kills a shared client. If it repeats, stop and escalate the logs to the host/Unity support owner rather than manually deleting mutex/socket files or terminating an unverified process.

Tests use mock child processes for licensing failures and assert that shared clients are never terminated. Real Unity success remains dependent on the host licensing service responding through the Editor IPC path; a successful Hub CLI status alone does not prove that path is healthy.
