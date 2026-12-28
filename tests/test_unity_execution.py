import json
import os
import subprocess
import tempfile
import threading
import time
import unittest
from pathlib import Path
from unittest import mock

import sys
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
import unity_execution as ux


class UnityCoordinatorTests(unittest.TestCase):
    def coordinator(self, lock, *, license=(True, "License: active"), processes="", ipc=(True, "ok"), **kwargs):
        return ux.UnityCoordinator(lock_path=lock, wait_timeout=kwargs.pop("wait_timeout", 0.2),
                                   poll_interval=0.01, recovery_wait=kwargs.pop("recovery_wait", 0.01),
                                   license_check=kwargs.pop("license_check", lambda: license),
                                   process_check=kwargs.pop("process_check", lambda: processes),
                                   ipc_check=kwargs.pop("ipc_check", lambda: ipc),
                                   sleep=kwargs.pop("sleep", lambda _: None), **kwargs)

    def test_healthy_shared_licensing_client_is_informational(self):
        with tempfile.TemporaryDirectory() as tmp:
            coordinator = self.coordinator(Path(tmp) / "lock", processes="42 Unity.Licensing.Client --namedPipe Unity-LicenseClient-air")
            with mock.patch.object(ux, "process_snapshot", return_value=(os.getpid(), "test process")):
                checks = coordinator.preflight(ux.DEFAULT_EDITOR, Path(tmp))
            self.assertTrue(checks["license"][0])
            self.assertEqual(len(checks["unity_processes"]), 1)

    def test_unresponsive_licensing_client_blocks_preflight(self):
        with tempfile.TemporaryDirectory() as tmp:
            coordinator = self.coordinator(Path(tmp) / "lock", license=(False, "license status timed out"),
                                           processes="42 Unity.Licensing.Client")
            with mock.patch.object(ux, "process_snapshot", return_value=(os.getpid(), "test process")):
                with self.assertRaisesRegex(ux.CoordinatorError, "license status timed out"):
                    coordinator.preflight(ux.DEFAULT_EDITOR, Path(tmp))

    def test_uncoordinated_batch_editor_is_blocked_but_client_is_not(self):
        with tempfile.TemporaryDirectory() as tmp:
            processes = "10 Unity.Licensing.Client --namedPipe Unity-LicenseClient-air\n11 /Applications/Unity/6000.6.5f1/Unity -batchmode -projectPath /other"
            coordinator = self.coordinator(Path(tmp) / "lock", processes=processes)
            with mock.patch.object(ux, "process_snapshot", return_value=(os.getpid(), "test process")):
                with self.assertRaisesRegex(ux.CoordinatorError, "Uncoordinated Unity batch Editor"):
                    coordinator.preflight(ux.DEFAULT_EDITOR, Path(tmp))
            self.assertEqual(len(ux.conflicting_batch_editors(processes)), 1)

    def test_abandoned_metadata_is_recovered_without_deleting_lock(self):
        with tempfile.TemporaryDirectory() as tmp:
            lock = Path(tmp) / "lock"
            lock.write_text(json.dumps({"job_id": "old", "pid": 99999999, "project_path": "/old"}))
            coordinator = self.coordinator(lock)
            with mock.patch.object(ux, "process_snapshot", return_value=(os.getpid(), "current process")):
                with coordinator.acquire(Path(tmp), "test") as owner:
                    self.assertEqual(owner["previous_owner_metadata"]["job_id"], "old")
                    self.assertNotIn("previous_owner_metadata", owner["previous_owner_metadata"])
                    self.assertEqual(json.loads(lock.read_text())["job_id"], coordinator.job_id)
            self.assertTrue(lock.exists())

    def test_active_job_owner_serializes_second_request(self):
        with tempfile.TemporaryDirectory() as tmp:
            lock = Path(tmp) / "lock"
            entered = threading.Event()
            release = threading.Event()
            coordinator1 = self.coordinator(lock, wait_timeout=1)
            def hold():
                with mock.patch.object(ux, "process_snapshot", return_value=(os.getpid(), "first job")):
                    with coordinator1.acquire(Path(tmp), "first"):
                        entered.set()
                        release.wait(2)
            thread = threading.Thread(target=hold)
            thread.start()
            self.assertTrue(entered.wait(1))
            coordinator2 = self.coordinator(lock, wait_timeout=0.05)
            with mock.patch.object(ux, "process_snapshot", return_value=(os.getpid(), "second job")):
                with self.assertRaisesRegex(ux.CoordinatorError, "active owner"):
                    with coordinator2.acquire(Path(tmp), "second"):
                        self.fail("second job must wait for the active owner")
            release.set()
            thread.join(1)
            self.assertFalse(thread.is_alive())

    def test_sandbox_process_inspection_restriction_is_actionable(self):
        with tempfile.TemporaryDirectory() as tmp:
            def denied(): raise ux.CoordinatorError("host process-inspection permission required")
            coordinator = self.coordinator(Path(tmp) / "lock", process_check=denied)
            with self.assertRaisesRegex(ux.CoordinatorError, "host process-inspection permission"):
                coordinator.preflight(ux.DEFAULT_EDITOR, Path(tmp))

    def test_recovery_retries_once_and_never_terminates_shared_client(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            editor = root / "Unity-6000.6.5f1"
            editor.write_text("mock editor")
            editor.chmod(0o755)
            runs = []
            sleeps = []
            class FakeProcess:
                pid = 98765
                returncode = 1
                def wait(self, **kwargs): return self.returncode
                def poll(self): return self.returncode
                def terminate(self): self.fail("do not terminate a completed editor or shared client")
                def kill(self): self.fail("do not kill a shared client")
            def popen(*args, **kwargs):
                runs.append(args[0])
                Path(args[0][args[0].index("-logFile") + 1]).write_text("Licensing initialization failed")
                return FakeProcess()
            coordinator = self.coordinator(root / "lock", processes="123 Unity.Licensing.Client --namedPipe Unity-LicenseClient-air",
                                           sleep=sleeps.append)
            with mock.patch.object(ux, "executable_preflight", return_value=(True, "pinned mock")), \
                 mock.patch.object(ux, "process_snapshot", return_value=(os.getpid(), "coordinator")), \
                 mock.patch.object(ux.subprocess, "Popen", side_effect=popen):
                result = coordinator.run([str(editor), "-logFile", str(root / "editor.log")],
                                         root / "editor.log", root, retries=1)
            self.assertEqual(result.returncode, 1)
            self.assertEqual(len(runs), 2)
            self.assertEqual(len(sleeps), 1)
            self.assertTrue((root / "editor-attempt-1.log").is_file())
            self.assertTrue((root / "editor.log").is_file())

    def test_retry_bound_cannot_be_disabled_or_expanded(self):
        with tempfile.TemporaryDirectory() as tmp:
            coordinator = self.coordinator(Path(tmp) / "lock")
            with self.assertRaises(ValueError):
                coordinator.run(["Unity"], Path(tmp) / "log", Path(tmp), retries=2)

    def test_failed_preflight_does_not_launch_or_terminate_any_process(self):
        with tempfile.TemporaryDirectory() as tmp:
            coordinator = self.coordinator(Path(tmp) / "lock", license=(False, "unresponsive"),
                                           processes="123 Unity.Licensing.Client")
            with mock.patch.object(ux, "executable_preflight", return_value=(True, "pinned")), \
                 mock.patch.object(ux, "process_snapshot", return_value=(os.getpid(), "coordinator")), \
                 mock.patch.object(ux.subprocess, "Popen") as popen:
                with self.assertRaisesRegex(ux.CoordinatorError, "unresponsive"):
                    coordinator.run(["Unity"], Path(tmp) / "log", Path(tmp))
                popen.assert_not_called()


if __name__ == "__main__":
    unittest.main()
