#!/usr/bin/env python3
"""Ownership-aware serialization and preflight for Unity Editor jobs.

The lock is a per-user advisory flock in the system temp directory, shared by
all uiNity worktrees. It is never unlinked: the kernel releases ownership when
a process exits, including a crashed/abandoned coordinator.
"""
from __future__ import annotations

import argparse
import contextlib
import fcntl
import json
import os
import plistlib
import platform
import re
import shutil
import socket
import subprocess
import sys
import tempfile
import time
import uuid
from pathlib import Path
from typing import Callable, Iterator, Sequence

PINNED_EDITOR = "6000.6.5f1"
DEFAULT_EDITOR = Path(f"/Applications/Unity/Hub/Editor/{PINNED_EDITOR}/Unity.app/Contents/MacOS/Unity")
_CACHE_ROOT = (Path.home() / "Library/Caches/uiNity" if platform.system() == "Darwin"
               else Path.home() / ".cache/uinity")
LOCK_PATH = _CACHE_ROOT / "unity-execution.lock"
LICENSING_LOGS = (
    Path.home() / "Library/Logs/Unity/Unity.Licensing.Client.log",
    Path.home() / "Library/Logs/Unity/Editor.log",
)
LICENSING_MARKERS = (
    "Licensing initialization failed", "Timed-out after 60.00s, waiting for channel: \"LicenseClient-",
    "Timed-out after 60.00s, waiting for Licensing to initialize",
    "connection with the Unity Licensing Client has been lost", "Error: Licensing is not yet initialized",
)


class CoordinatorError(RuntimeError):
    pass


def utc_now() -> str:
    return time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())


def process_snapshot() -> tuple[int, str]:
    """Return current process start identity and command line for PID reuse checks."""
    try:
        result = subprocess.run(["ps", "-p", str(os.getpid()), "-o", "lstart=", "-o", "command="],
                                check=True, capture_output=True, text=True, timeout=5)
        return os.getpid(), result.stdout.strip()
    except (OSError, subprocess.SubprocessError) as exc:
        raise CoordinatorError(f"Cannot inspect process identity ({exc}); run the Unity coordinator with host process-inspection permission.") from exc


def inspect_processes() -> str:
    try:
        result = subprocess.run(["ps", "-Ao", "pid=,comm=,args="], check=True,
                                capture_output=True, text=True, timeout=10)
        return result.stdout
    except (OSError, subprocess.SubprocessError) as exc:
        raise CoordinatorError(f"Unity process inspection is unavailable ({exc}); host-level process inspection is required for preflight.") from exc


def check_local_ipc() -> tuple[bool, str]:
    """Prove this execution context can bind both local Unix and loopback sockets."""
    socket_path = None
    try:
        with tempfile.TemporaryDirectory(prefix="uinity-ipc-") as temp:
            socket_path = str(Path(temp) / "probe.sock")
            with socket.socket(socket.AF_UNIX, socket.SOCK_STREAM) as probe:
                probe.bind(socket_path)
                probe.listen(1)
            with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as probe:
                probe.bind(("127.0.0.1", 0))
        return True, "local Unix socket and loopback TCP bind succeeded"
    except OSError as exc:
        return False, f"local IPC probe failed ({exc}); Unity Package Manager and Editor IPC require host-level local socket/port permission"


def unity_license_status(unity_cli: str = "unity", timeout: float = 15) -> tuple[bool, str]:
    executable = shutil.which(unity_cli) if os.path.sep not in unity_cli else unity_cli
    if not executable:
        return False, f"Unity Hub CLI '{unity_cli}' is unavailable; license responsiveness cannot be verified"
    try:
        result = subprocess.run([executable, "license", "status"], check=False,
                                capture_output=True, text=True, timeout=timeout)
    except subprocess.TimeoutExpired:
        return False, f"'{executable} license status' timed out after {timeout}s; Licensing Client responsiveness is unverified"
    except OSError as exc:
        return False, f"Could not run Unity Hub license status: {exc}"
    output = (result.stdout + "\n" + result.stderr).strip()
    healthy = result.returncode == 0 and "License: active" in output
    return healthy, output or f"license status exit={result.returncode} with no diagnostic output"


def executable_preflight(editor: Path, expected: str = PINNED_EDITOR) -> tuple[bool, str]:
    if not editor.is_file() or not os.access(editor, os.X_OK):
        return False, f"Pinned Unity Editor executable missing or not executable: {editor}"
    if expected not in str(editor):
        return False, f"Editor path does not identify pinned Unity {expected}: {editor}"
    app = next((parent for parent in editor.parents if parent.suffix == ".app"), None)
    if app is None:
        return False, f"Cannot locate Unity.app bundle for version verification: {editor}"
    info = app / "Contents/Info.plist"
    try:
        with info.open("rb") as stream:
            metadata = plistlib.load(stream)
        version = str(metadata.get("CFBundleVersion", ""))
    except (OSError, plistlib.InvalidFileException, ValueError) as exc:
        return False, f"Cannot read Unity Editor bundle version from {info}: {exc}"
    if version != expected:
        return False, f"Unity Editor bundle version {version!r} does not match pinned {expected}"
    return True, f"pinned Unity {expected} executable and bundle verified: {editor}"


def unity_process_lines(processes: str) -> list[str]:
    return [line.strip() for line in processes.splitlines()
            if re.search(r"Unity(?:\.app|\.[A-Za-z]+|[ /])|UnityLicensingClient|UnityPackageManager", line, re.I)]


def conflicting_batch_editors(processes: str) -> list[str]:
    """Identify uncoordinated batch Editors; shared license clients are not conflicts."""
    conflicts = []
    for line in unity_process_lines(processes):
        lower = line.lower()
        is_licensing = "licensingclient" in lower or "licensing.client" in lower
        is_package_manager = "unitypackagemanager" in lower or "package manager/server" in lower
        is_unity_import_worker = "assetimportworker" in lower or "-adb2" in lower
        is_batch_editor = "-batchmode" in lower and "unity" in lower and not is_unity_import_worker
        if is_batch_editor and not is_licensing and not is_package_manager:
            conflicts.append(line)
    return conflicts


class UnityCoordinator:
    def __init__(self, lock_path: Path = LOCK_PATH, wait_timeout: float = 900,
                 poll_interval: float = 0.2, recovery_wait: float = 3,
                 editor_timeout: float = 1800,
                 worker_shutdown_timeout: float = 60,
                 license_check: Callable[[], tuple[bool, str]] = unity_license_status,
                 process_check: Callable[[], str] = inspect_processes,
                 ipc_check: Callable[[], tuple[bool, str]] = check_local_ipc,
                 sleep: Callable[[float], None] = time.sleep):
        self.lock_path = Path(lock_path)
        self.wait_timeout = wait_timeout
        self.poll_interval = poll_interval
        self.recovery_wait = recovery_wait
        self.editor_timeout = editor_timeout
        self.worker_shutdown_timeout = worker_shutdown_timeout
        self.license_check = license_check
        self.process_check = process_check
        self.ipc_check = ipc_check
        self.sleep = sleep
        self.job_id = str(uuid.uuid4())
        self._lock_file = None
        self._owner: dict[str, object] | None = None

    def _persist_owner(self) -> None:
        if self._lock_file is None or self._owner is None:
            return
        self._lock_file.seek(0)
        self._lock_file.truncate()
        json.dump(self._owner, self._lock_file, sort_keys=True)
        self._lock_file.write("\n")
        self._lock_file.flush()
        os.fsync(self._lock_file.fileno())

    @contextlib.contextmanager
    def acquire(self, project: Path, job_name: str = "unity-job") -> Iterator[dict[str, object]]:
        self.lock_path.parent.mkdir(parents=True, exist_ok=True, mode=0o700)
        directory_stat = self.lock_path.parent.stat()
        if hasattr(os, "getuid") and directory_stat.st_uid != os.getuid():
            raise CoordinatorError(f"Unity coordinator directory is owned by another user: {self.lock_path.parent}")
        try:
            os.chmod(self.lock_path.parent, 0o700)
            handle = self.lock_path.open("a+", encoding="utf-8")
        except OSError as exc:
            raise CoordinatorError(f"Cannot open per-user Unity coordinator lock {self.lock_path}: {exc}") from exc
        deadline = time.monotonic() + self.wait_timeout
        while True:
            try:
                fcntl.flock(handle.fileno(), fcntl.LOCK_EX | fcntl.LOCK_NB)
                break
            except BlockingIOError:
                if time.monotonic() >= deadline:
                    handle.seek(0)
                    previous = handle.read().strip() or "owner metadata unavailable"
                    handle.close()
                    raise CoordinatorError(f"Timed out waiting for Unity coordinator lock {self.lock_path}; active owner: {previous}")
                self.sleep(self.poll_interval)
        try:
            handle.seek(0)
            previous_text = handle.read().strip()
            try:
                previous = json.loads(previous_text) if previous_text else None
            except json.JSONDecodeError:
                previous = {"unparsed_metadata": previous_text}
            if isinstance(previous, dict):
                previous = {key: previous.get(key) for key in (
                    "job_id", "job_name", "pid", "editor_pid", "project_path",
                    "acquired_at", "finished_at", "editor_exit_code", "host")}
            pid, process_identity = process_snapshot()
            owner = {
                "job_id": self.job_id,
                "job_name": job_name,
                "pid": pid,
                "process_identity": process_identity,
                "host": socket.gethostname(),
                "project_path": str(Path(project).resolve()),
                "acquired_at": utc_now(),
                "previous_owner_metadata": previous or None,
            }
            handle.seek(0)
            handle.truncate()
            json.dump(owner, handle, sort_keys=True)
            handle.write("\n")
            handle.flush()
            os.fsync(handle.fileno())
            self._lock_file, self._owner = handle, owner
            yield owner
        finally:
            self._owner = None
            self._lock_file = None
            fcntl.flock(handle.fileno(), fcntl.LOCK_UN)
            handle.close()

    def preflight(self, editor: Path, project: Path) -> dict[str, object]:
        checks: dict[str, object] = {}
        checks["editor"] = executable_preflight(editor)
        checks["ipc"] = self.ipc_check()
        checks["license"] = self.license_check()
        processes = self.process_check()
        observed = unity_process_lines(processes)
        checks["unity_processes"] = observed
        conflicts = conflicting_batch_editors(processes)
        checks["conflicting_batch_editors"] = conflicts
        checks["project"] = str(Path(project).resolve())
        errors = []
        if not checks["editor"][0]: errors.append(checks["editor"][1])
        if not checks["ipc"][0]: errors.append(checks["ipc"][1])
        if not checks["license"][0]: errors.append(checks["license"][1])
        if conflicts:
            errors.append("Uncoordinated Unity batch Editor process(es) are running; wait for them to finish or launch all automated jobs through this coordinator: " + "; ".join(conflicts))
        if errors:
            raise CoordinatorError("Unity preflight blocked:\n- " + "\n- ".join(errors)
                                   + ("\nObserved Unity-related processes (presence alone is not an error):\n- " + "\n- ".join(observed) if observed else "\nNo Unity-related processes observed."))
        return checks

    @staticmethod
    def is_licensing_failure(log: Path) -> bool:
        try:
            content = log.read_text(encoding="utf-8", errors="replace")
        except OSError:
            return False
        return any(marker in content for marker in LICENSING_MARKERS)

    def capture_diagnostics(self, destination: Path) -> list[str]:
        copied = []
        destination.mkdir(parents=True, exist_ok=True)
        for source in LICENSING_LOGS:
            try:
                if source.is_file():
                    target = destination / source.name
                    shutil.copy2(source, target)
                    copied.append(str(target))
            except OSError as exc:
                copied.append(f"unavailable {source}: {exc}")
        return copied

    def wait_for_import_workers(self, project: Path, timeout: float | None = None) -> None:
        """Let Unity-owned asset workers finish before releasing the project lock."""
        project_path = str(Path(project).resolve())
        deadline = time.monotonic() + (self.worker_shutdown_timeout if timeout is None else timeout)
        while True:
            workers = [line for line in self.process_check().splitlines()
                       if "assetimportworker" in line.lower() and project_path in line]
            if not workers:
                return
            if time.monotonic() >= deadline:
                raise CoordinatorError("Unity Editor exited but its asset import worker(s) are still active; keeping the job blocked rather than starting another Editor or deleting the project:\n- " + "\n- ".join(line.strip() for line in workers))
            self.sleep(min(self.poll_interval, max(0, deadline - time.monotonic())))

    def run(self, command: Sequence[str], log: Path, project: Path, *,
            retries: int = 1, job_name: str = "unity-editor") -> subprocess.CompletedProcess:
        if retries < 0 or retries > 1:
            raise ValueError("Unity licensing recovery permits at most one retry")
        with self.acquire(project, job_name):
            editor = Path(command[0])
            self.preflight(editor, project)
            for attempt in range(retries + 1):
                log.parent.mkdir(parents=True, exist_ok=True)
                attempt_command = list(command)
                if "-logFile" in attempt_command:
                    attempt_command[attempt_command.index("-logFile") + 1] = str(log)
                print(f"[unity-coordinator] job={self.job_id} attempt={attempt + 1}/{retries + 1} pid-owner={os.getpid()} project={Path(project).resolve()}", flush=True)
                with log.open("w", encoding="utf-8") as stream:
                    process = subprocess.Popen(attempt_command, stdout=subprocess.DEVNULL,
                                               stderr=subprocess.STDOUT, start_new_session=True)
                    self._owner["editor_pid"] = process.pid
                    self._owner["editor_started_at"] = utc_now()
                    assert self._lock_file is not None
                    self._persist_owner()
                    try:
                        try:
                            return_code = process.wait(timeout=self.editor_timeout)
                        except subprocess.TimeoutExpired:
                            print(f"[unity-coordinator] editor pid={process.pid} exceeded {self.editor_timeout}s; stopping only this owned Editor process", flush=True)
                            process.terminate()
                            try:
                                return_code = process.wait(timeout=5)
                            except subprocess.TimeoutExpired:
                                process.kill()
                                return_code = process.wait()
                    except BaseException:
                        # This Popen is the only Editor process this job owns.
                        # Do not signal any Licensing Client or sibling process.
                        if process.poll() is None:
                            process.terminate()
                            try:
                                process.wait(timeout=5)
                            except subprocess.TimeoutExpired:
                                process.kill()
                                process.wait()
                        raise
                    self._owner["editor_exit_code"] = return_code
                    self._owner["finished_at"] = utc_now()
                    self._persist_owner()
                    stream.flush()
                self.wait_for_import_workers(project)
                if return_code == 0:
                    return subprocess.CompletedProcess(list(command), return_code)
                licensing_failure = self.is_licensing_failure(log)
                if not licensing_failure or attempt >= retries:
                    if licensing_failure:
                        self.capture_diagnostics(log.parent / f"{log.stem}-licensing-diagnostics")
                    return subprocess.CompletedProcess(list(command), return_code)
                # Only the Editor Popen created above is ours. Never terminate the
                # shared Licensing Client, even if it appears in the failure log.
                self.capture_diagnostics(log.parent / f"{log.stem}-attempt-{attempt + 1}-licensing-diagnostics")
                preserved_log = log.with_name(f"{log.stem}-attempt-{attempt + 1}{log.suffix}")
                log.replace(preserved_log)
                self.sleep(self.recovery_wait)
                healthy, status = self.license_check()
                print(f"[unity-coordinator] licensing retry preflight healthy={healthy}: {status}", flush=True)
                self.preflight(editor, project)
        raise AssertionError("unreachable")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--editor", type=Path, default=DEFAULT_EDITOR)
    parser.add_argument("--project", type=Path, required=True)
    parser.add_argument("--lock-path", type=Path, default=LOCK_PATH)
    parser.add_argument("--wait-timeout", type=float, default=900)
    parser.add_argument("--license-cli", default="unity")
    args = parser.parse_args()
    coordinator = UnityCoordinator(lock_path=args.lock_path, wait_timeout=args.wait_timeout,
                                   license_check=lambda: unity_license_status(args.license_cli))
    try:
        with coordinator.acquire(args.project, "preflight"):
            checks = coordinator.preflight(args.editor, args.project)
        print(json.dumps(checks, indent=2))
        return 0
    except CoordinatorError as exc:
        print(str(exc), file=sys.stderr)
        return 2


if __name__ == "__main__":
    raise SystemExit(main())
