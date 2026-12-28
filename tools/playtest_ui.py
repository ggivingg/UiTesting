#!/usr/bin/env python3
"""Run uiNity input and regression tests in isolated Unity project copies."""
from __future__ import annotations

import argparse
import hashlib
import json
import re
import shutil
import subprocess
import sys
import tempfile
import time
import xml.etree.ElementTree as ET
from pathlib import Path
from unity_execution import UnityCoordinator

ROOT = Path(__file__).resolve().parents[1]
DEFAULT_UNITY = Path("/Applications/Unity/Hub/Editor/6000.6.5f1/Unity.app/Contents/MacOS/Unity")
OMIT = shutil.ignore_patterns("Library", "Temp", "Logs", "obj", "UserSettings", ".git")


def run(label: str, command: list[str], log: Path, project: Path | None = None) -> tuple[int, int | None, int | None]:
    print(f"\n[{label}] {' '.join(command)}", flush=True)
    unity_log = "-logFile" in command
    is_unity = Path(command[0]).name == "Unity"
    if is_unity:
        if project is None:
            project = Path(command[command.index("-projectPath") + 1])
        process = UnityCoordinator().run(command, log, project, job_name=label)
    elif unity_log:
        log.parent.mkdir(parents=True, exist_ok=True)
        process = subprocess.run(command, stdout=subprocess.DEVNULL, stderr=subprocess.STDOUT, check=False)
    else:
        with log.open("w", encoding="utf-8") as output:
            process = subprocess.run(command, stdout=output, stderr=subprocess.STDOUT, check=False)
    passed = failed = None
    result = log.with_suffix(".xml")
    if "-testResults" in command:
        index = command.index("-testResults")
        result = Path(command[index + 1])
        if result.exists():
            suite = ET.parse(result).getroot()
            passed = int(suite.attrib.get("passed", 0))
            failed = int(suite.attrib.get("failed", 0))
    else:
        match = re.search(r"Ran (\d+) tests?", log.read_text(encoding="utf-8"))
        if match:
            passed = int(match.group(1)) if process.returncode == 0 else None
            failed = 0 if process.returncode == 0 else 1
    summary = f"exit={process.returncode}"
    if passed is not None:
        summary += f", passed={passed}, failed={failed}"
    print(f"[{label}] {summary}; log={log}", flush=True)
    return process.returncode, passed, failed


def copy_project(source: Path, destination: Path) -> None:
    shutil.copytree(source, destination, ignore=OMIT)


def setup_reference(unity: Path, project: Path, log: Path) -> int:
    command = [str(unity), "-batchmode", "-quit", "-projectPath", str(project),
               "-executeMethod", "UinityReferenceProjectSetup.CreateReferenceScene",
               "-logFile", str(log)]
    print(f"[reference-setup] {' '.join(command)}", flush=True)
    result = UnityCoordinator().run(command, log, project, job_name="reference-scene-setup")
    setup_output = log.read_text(encoding="utf-8", errors="replace")
    markers = (
        "uiNity reference scene created at Assets/Scenes/MainMenu.unity",
        "uiNity reference scene updated in place at Assets/Scenes/MainMenu.unity",
    )
    if result.returncode != 0 or not any(marker in setup_output for marker in markers):
        print(f"[reference-setup] FAIL exit={result.returncode}; inspect {log}", flush=True)
        return result.returncode or 1
    print(f"[reference-setup] exit=0; log={log}", flush=True)
    return 0


def launch_interactive(unity: Path, evidence: Path, open_player: bool = True, diagnostic_disable_audio: bool = False) -> int:
    stamp = time.strftime("%Y%m%d-%H%M%S")
    session = evidence / "interactive" / stamp
    player = session / "uiNity Playtest.app"
    log = session / "unity-build.log"
    session.mkdir(parents=True, exist_ok=True)

    with tempfile.TemporaryDirectory(prefix="uinity-interactive-") as temporary:
        project = Path(temporary) / "reference"
        copy_project(ROOT / "examples" / "main-menu", project)
        candidate = project / "CandidatePackage"
        shutil.copytree(ROOT / "Packages" / "com.uinity", candidate, ignore=OMIT)
        manifest_path = project / "Packages" / "manifest.json"
        manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
        manifest["dependencies"]["com.uinity"] = "file:../CandidatePackage"
        manifest_path.write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")

        setup_log = session / "reference-scene-setup.log"
        if setup_reference(unity, project, setup_log) != 0:
            return 1

        command = [str(unity), "-batchmode", "-nographics", "-quit", "-projectPath", str(project),
                   "-executeMethod", "UiNityInteractivePlaytestBuild.Build", "-logFile", str(log),
                   "--uinity-player-path", str(player)]
        if diagnostic_disable_audio:
            command.append("--uinity-disable-audio-diagnostic")
        print(f"[interactive build] {' '.join(command)}", flush=True)
        build = UnityCoordinator().run(command, log, project, job_name="interactive-player-build")

    build_log = log.read_text(encoding="utf-8", errors="replace") if log.exists() else ""
    succeeded = build.returncode == 0 and "UINITY_INTERACTIVE_BUILD_RESULT=Succeeded" in build_log and player.is_dir()
    if not succeeded:
        print(f"[interactive build] FAIL exit={build.returncode}; inspect {log}", flush=True)
        return build.returncode or 1

    launch = subprocess.run(["open", "-n", str(player)], check=False) if open_player else None
    manifest = {
        "status": "launched; manual interaction pending" if open_player else "built; launch intentionally skipped",
        "unity_version": "6000.6.5f1",
        "unity_executable": str(unity),
        "build_exit_code": build.returncode,
        "build_log": str(log),
        "player": str(player),
        "open_exit_code": launch.returncode if launch is not None else None,
        "manual_checks": [
            "Start Game and verify reference music plays; collect an object and confirm its SFX plays",
            "Open Pause then Settings; set Music Volume to 0 and trigger SFX: music should be silent while SFX remains audible",
            "Restore Music Volume and set Sound Effects Volume to 0: music remains audible and SFX is silent",
            "Change Master Volume and verify both channels change; toggle Master Mute and verify silence, then unmute and verify selected levels return",
            "Modify Audio values and Cancel; verify the previous committed audio levels return",
            "Modify Audio values and Apply; quit completely, relaunch, and verify the committed preferences persist independently of gameplay saves",
            "Display: inspect dynamically enumerated resolutions and supported modes; stage VSync/frame caps and cancel",
            "Display: use a supported alternate resolution/mode, Apply, verify the 15-second dialog, Keep; repeat and Revert; let the timer expire once",
            "Display: toggle VSync, try 30/60/120/Unlimited and record the requested/effective values; restore defaults and cancel/apply",
            "Display: quit/relaunch to confirm settings persist and an interrupted transaction recovers; verify HUD and Settings remain usable from Pause",
            "Restore Audio Defaults, Apply, and verify defaults; also verify Main Menu, Pause, Save/Load, and HUD continue working",
            "Use physical keyboard and mouse for the complete loop; record audible listening review",
            "Quit closes the player",
        ],
    }
    manifest_path = session / "session.json"
    manifest_path.write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    if launch is not None and launch.returncode != 0:
        print(f"[interactive launch] FAIL exit={launch.returncode}; player={player}", flush=True)
        return launch.returncode

    print(f"\nPlayer opened: {player}", flush=True)
    if open_player:
        print("Try Start Game, then run this command again to return to the menu; try Settings → Back; Quit closes the player.", flush=True)
    else:
        print("Player built without opening. Use its executable for one-shot headless startup validation.", flush=True)
    print(f"Build log: {log}\nSession record: {manifest_path}", flush=True)
    return 0


def capture_screenshots(unity: Path, evidence: Path) -> int:
    stamp = time.strftime("%Y%m%d-%H%M%S")
    published_capture_dir = ROOT / "evidence" / "screenshots"
    capture_dir = Path(tempfile.mkdtemp(prefix=f"uinity-080-screenshots-{stamp}-"))
    shutil.copytree(published_capture_dir, capture_dir, dirs_exist_ok=True)
    candidate_capture_dir = ROOT / "evidence" / "art" / "screenshots" / stamp
    candidate_capture_dir.mkdir(parents=True, exist_ok=True)
    capture_dir.mkdir(parents=True, exist_ok=True)
    build_root = Path(tempfile.gettempdir()) / f"uinity-040-capture-{stamp}"
    player = build_root / "uiNity-Capture.app"
    build_root.mkdir(parents=True, exist_ok=True)
    build_log = evidence / f"{stamp}-screenshot-build.log"

    with tempfile.TemporaryDirectory(prefix="uinity-capture-project-") as temporary:
        project = Path(temporary) / "reference"
        copy_project(ROOT / "examples" / "main-menu", project)
        candidate = project / "CandidatePackage"
        shutil.copytree(ROOT / "Packages" / "com.uinity", candidate, ignore=OMIT)
        manifest_path = project / "Packages" / "manifest.json"
        manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
        manifest["dependencies"]["com.uinity"] = "file:../CandidatePackage"
        manifest_path.write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
        setup_log = evidence / f"{stamp}-screenshot-scene-setup.log"
        if setup_reference(unity, project, setup_log) != 0:
            return 1
        command = [str(unity), "-batchmode", "-nographics", "-quit", "-projectPath", str(project),
                   "-executeMethod", "UiNityScreenshotBuild.Build", "-logFile", str(build_log),
                   "--uinity-player-path", str(player)]
        result = UnityCoordinator().run(command, build_log, project, job_name="screenshot-player-build")
    build_text = build_log.read_text(encoding="utf-8", errors="replace") if build_log.exists() else ""
    if result.returncode != 0 or "UINITY_BUILD_RESULT=Succeeded" not in build_text or not player.is_dir():
        print(f"[screenshots] player build failed exit={result.returncode}; log={build_log}", flush=True)
        return result.returncode or 1

    expected = [
        "030-1280x800-main-menu.png", "030-1920x1080-main-menu.png",
        "030-1280x800-gameplay.png", "030-1920x1080-gameplay.png",
        "040-1280x800-gameplay-hud.png", "040-1920x1080-gameplay-hud.png",
        "030-1280x800-save.png", "030-1920x1080-save.png",
        "030-1280x800-load.png", "030-1920x1080-load.png",
        "030-1280x800-overwrite-confirmation.png", "030-1920x1080-overwrite-confirmation.png",
        "050-1280x800-settings-main.png", "050-1920x1080-settings-main.png",
        "050-1280x800-settings-pause.png", "050-1920x1080-settings-pause.png",
        "050-1280x800-settings-pending.png", "050-1920x1080-settings-pending.png",
        "050-1280x800-settings-defaults.png", "050-1920x1080-settings-defaults.png",
        "050-1280x800-settings-applied.png", "050-1920x1080-settings-applied.png",
        "050-1280x800-gameplay-settings.png", "050-1920x1080-gameplay-settings.png",
        "060-1280x800-audio-settings.png", "060-1920x1080-audio-settings.png",
        "060-1280x800-audio-pending.png", "060-1920x1080-audio-pending.png",
        "060-1280x800-audio-muted.png", "060-1920x1080-audio-muted.png",
        "070-1280x800-display-settings.png", "070-1920x1080-display-settings.png",
        "070-1280x800-display-resolution.png", "070-1920x1080-display-resolution.png",
        "070-1280x800-display-mode.png", "070-1920x1080-display-mode.png",
        "070-1280x800-display-pending.png", "070-1920x1080-display-pending.png",
        "070-1280x800-display-confirmation.png", "070-1920x1080-display-confirmation.png",
        "070-1280x800-gameplay-hud.png", "070-1920x1080-gameplay-hud.png",
        "080-1280x800-pause.png", "080-1920x1080-pause.png",
        "080-1280x800-main-menu-replacement.png", "080-1920x1080-main-menu-replacement.png",
    ]
    for name in expected:
        (capture_dir / name).unlink(missing_ok=True)
    player_log = Path.home() / "Library/Logs/DefaultCompany/main-menu/Player.log"
    previous_log_state = (player_log.stat().st_mtime_ns, player_log.stat().st_size) if player_log.is_file() else None
    launch_started_ns = time.time_ns()
    launch = subprocess.run(["open", "-n", str(player), "--args", "--uinity-capture-dir", str(capture_dir)], check=False)
    if launch.returncode != 0:
        print(f"[screenshots] open failed exit={launch.returncode}; player={player}", flush=True)
        return launch.returncode
    deadline = time.monotonic() + 240
    missing = expected
    completed_capture = False
    while time.monotonic() < deadline:
        missing = [name for name in expected if not (capture_dir / name).is_file()]
        player_log_text = player_log.read_text(encoding="utf-8", errors="replace") if player_log.is_file() else ""
        log_state = (player_log.stat().st_mtime_ns, player_log.stat().st_size) if player_log.is_file() else None
        fresh_log = (log_state is not None and log_state != previous_log_state
                     and log_state[0] >= launch_started_ns - 1_000_000_000)
        if fresh_log and "Unhandled Exception" in player_log_text or fresh_log and "Exception: UI element" in player_log_text:
            print(f"[screenshots] capture player reported an exception; see {player_log}", flush=True)
            return 1
        if fresh_log and f"UINITY_CAPTURE_COMPLETE count={len(expected)}" in player_log_text and not missing:
            completed_capture = True
            break
        time.sleep(1)
    if missing or not completed_capture:
        print("[screenshots] timed out waiting for captures: " + ", ".join(missing), flush=True)
        return 1
    validation_log = evidence / f"{stamp}-screenshot-validation.log"
    validation = subprocess.run([sys.executable, str(ROOT / "tools/validate_unity_screenshots.py"), str(capture_dir)],
                                 capture_output=True, text=True, check=False)
    validation_log.write_text(validation.stdout + validation.stderr, encoding="utf-8")
    record = {
        "status": "PASS" if validation.returncode == 0 else "FAIL",
        "unity_version": "6000.6.5f1",
        "player": str(player),
        "build_log": str(build_log),
        "capture_directory": str(candidate_capture_dir),
        "capture_count": len(expected),
        "validation_log": str(validation_log),
    }
    record_path = evidence / f"{stamp}-screenshot-session.json"
    record_path.write_text(json.dumps(record, indent=2) + "\n", encoding="utf-8")
    if validation.returncode == 0:
        for name in expected + ["capture-manifest.json"]:
            shutil.copy2(capture_dir / name, candidate_capture_dir / name)
    print(validation.stdout, end="", flush=True)
    print(f"[screenshots] session={record_path}; build={player}", flush=True)
    return validation.returncode


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--unity-executable", type=Path, default=DEFAULT_UNITY)
    parser.add_argument("--test-filter", help="Optional Unity Test Runner filter, such as VirtualMouseHoverAndClick")
    parser.add_argument("--scope", choices=("all", "reference", "consumer"), default="all")
    parser.add_argument("--platform", choices=("all", "EditMode", "PlayMode"), default="all")
    parser.add_argument("--interactive", action="store_true",
                        help="Build and open the reference UI as a player for manual mouse/keyboard/controller testing")
    parser.add_argument("--build-only", action="store_true",
                        help="With --interactive, build and record the player without opening it")
    parser.add_argument("--diagnostic-disable-audio", action="store_true",
                        help="With --interactive, build a temporary diagnostic player after removing AudioMixer/audio asset references")
    parser.add_argument("--screenshots", action="store_true",
                        help="Build a temporary Unity capture player and capture Settings/HUD states at target resolutions")
    parser.add_argument("--setup-reference", action="store_true",
                        help="Regenerate and serialize the checked-in reference scene and adapter wiring")
    parser.add_argument("--setup-project", type=Path,
                        help="Regenerate and serialize the reference scene in a specified isolated consumer project")
    args = parser.parse_args()
    unity = args.unity_executable.expanduser().resolve()
    if not unity.is_file():
        parser.error(f"Unity executable not found: {unity}")

    evidence = ROOT / "evidence" / "playtest"
    evidence.mkdir(parents=True, exist_ok=True)
    if args.interactive:
        return launch_interactive(unity, evidence, open_player=not args.build_only,
                                  diagnostic_disable_audio=args.diagnostic_disable_audio)
    if args.screenshots:
        return capture_screenshots(unity, evidence)
    if args.setup_reference:
        generation = subprocess.run([sys.executable, str(ROOT / "tools/uinity_generate.py"), "--config",
            str(ROOT / "examples/main-menu/ui.json"), "--output", str(ROOT / "examples/main-menu/Assets/Uinity/Generated")],
            capture_output=True, text=True, check=False)
        (evidence / "settings-reference-generation.log").write_text(generation.stdout + generation.stderr, encoding="utf-8")
        if generation.returncode != 0: return generation.returncode
        log = evidence / "settings-reference-setup.log"
        result = setup_reference(unity, ROOT / "examples/main-menu", log)
        return result
    if args.setup_project:
        project = args.setup_project.expanduser().resolve()
        candidate = project / "CandidatePackage"
        generator = candidate / "Editor/uinity_generate.py"
        config = candidate / "Samples~/MainMenu/ui.json"
        generation = subprocess.run([sys.executable, str(generator), "--config", str(config),
                                     "--output", str(project / "Assets/Uinity/Generated")],
                                    capture_output=True, text=True, check=False)
        generation_log = evidence / "clean-consumer-generation.log"
        generation_log.write_text(generation.stdout + generation.stderr, encoding="utf-8")
        if generation.returncode != 0:
            return generation.returncode
        return setup_reference(unity, project, evidence / "clean-consumer-reference-setup.log")

    stamp = time.strftime("%Y%m%d-%H%M%S")
    records = []
    with tempfile.TemporaryDirectory(prefix="uinity-playtest-") as temporary:
        work = Path(temporary)
        reference = work / "reference"
        consumer = work / "consumer"
        candidate = reference / "CandidatePackage"
        copy_project(ROOT / "examples" / "main-menu", reference)
        shutil.copytree(ROOT / "Packages" / "com.uinity", candidate, ignore=OMIT)
        ref_manifest_path = reference / "Packages" / "manifest.json"
        ref_manifest = json.loads(ref_manifest_path.read_text(encoding="utf-8"))
        ref_manifest["dependencies"]["com.uinity"] = "file:../CandidatePackage"
        ref_manifest_path.write_text(json.dumps(ref_manifest, indent=2) + "\n", encoding="utf-8")
        copy_project(ROOT / "evidence" / "clean-consumer", consumer)
        consumer_candidate = consumer / "CandidatePackage"
        if consumer_candidate.exists():
            shutil.rmtree(consumer_candidate)
        shutil.copytree(ROOT / "Packages" / "com.uinity", consumer_candidate, ignore=OMIT)
        consumer_tests = consumer / "Assets/Tests"
        if consumer_tests.exists():
            shutil.rmtree(consumer_tests)
        shutil.copytree(ROOT / "examples" / "main-menu" / "Assets" / "Tests", consumer_tests, ignore=OMIT)
        for relative in (
            "Assets/Editor/UinityReferenceProjectSetup.cs",
            "Assets/Editor/UinityReferenceProjectSetup.cs.meta",
            "Assets/Editor/ReferenceAudioMixerSetup.cs",
            "Assets/Editor/ReferenceAudioMixerSetup.cs.meta",
            "Assets/Uinity/ReferenceActions.cs",
            "Assets/Uinity/ReferenceActions.cs.meta",
            "Assets/Uinity/ReferenceGameplay.cs",
            "Assets/Uinity/ReferenceGameplay.cs.meta",
            "Assets/Uinity/ReferenceSaveAdapter.cs",
            "Assets/Uinity/ReferenceSaveAdapter.cs.meta",
            "Assets/Uinity/ReferenceSettingsAdapter.cs",
            "Assets/Uinity/ReferenceSettingsAdapter.cs.meta",
        ):
            source = ROOT / "examples" / "main-menu" / relative
            destination = consumer / relative
            destination.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(source, destination)
        consumer_generated = consumer / "Assets/Uinity/Generated"
        consumer_generated.mkdir(parents=True, exist_ok=True)
        consumer_generator = consumer_candidate / "Editor/uinity_generate.py"
        consumer_config = consumer_candidate / "Samples~/MainMenu/ui.json"
        consumer_gen = subprocess.run([sys.executable, str(consumer_generator), "--config", str(consumer_config),
                                       "--output", str(consumer_generated)], capture_output=True, text=True, check=False)
        consumer_gen_log = evidence / f"{stamp}-consumer-generation.log"
        consumer_gen_log.write_text(consumer_gen.stdout + consumer_gen.stderr, encoding="utf-8")
        records.append(("consumer-generation", consumer_gen.returncode, None,
                        0 if consumer_gen.returncode == 0 else 1))
        reference_audio_assets = ROOT / "examples" / "main-menu" / "Assets" / "Audio"
        consumer_audio_assets = consumer / "Assets" / "Audio"
        if consumer_audio_assets.exists():
            shutil.rmtree(consumer_audio_assets)
        shutil.copytree(reference_audio_assets, consumer_audio_assets)
        for relative in (
            "Assets/Uinity/ReferencePanelSettings.asset",
            "Assets/Uinity/ReferencePanelSettings.asset.meta",
            "Assets/Uinity/Generated/audio-settings-config.json",
            "Assets/Uinity/Generated/audio-settings-config.json.meta",
        ):
            source = ROOT / "examples" / "main-menu" / relative
            destination = consumer / relative
            destination.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(source, destination)

        python_command = [sys.executable, "-m", "unittest", "discover", "-s", str(ROOT / "tests"), "-v"]
        records.append(("python", *run("python", python_command, evidence / f"{stamp}-python.log")))

        with tempfile.TemporaryDirectory(prefix="uinity-generation-") as generated:
            generated_root = Path(generated)
            generator_inputs = (
                ("repository", ROOT / "tools" / "uinity_generate.py", ROOT / "examples" / "main-menu" / "ui.json"),
                ("package", ROOT / "Packages" / "com.uinity" / "Editor" / "uinity_generate.py",
                 ROOT / "Packages" / "com.uinity" / "Samples~" / "MainMenu" / "ui.json"),
            )
            transcripts = []
            output_hashes = []
            okay = True
            for name, generator, config in generator_inputs:
                output = generated_root / name
                command = [sys.executable, str(generator), "--config", str(config), "--output", str(output)]
                first = subprocess.run(command, capture_output=True, text=True, check=False)
                second = subprocess.run(command, capture_output=True, text=True, check=False)
                transcripts.extend((f"[{name} first] {first.stdout}{first.stderr}",
                                    f"[{name} second] {second.stdout}{second.stderr}"))
                okay &= first.returncode == second.returncode == 0 and '"changed": []' in second.stdout
                output_hashes.append({filename: hashlib.sha256((output / filename).read_bytes()).hexdigest()
                                      for filename in ("MainMenu.uxml", "main-menu.uss", "Settings.uxml", "settings.uss", "audio-settings-config.json", "display-settings-config.json")})
            okay &= output_hashes[0] == output_hashes[1]
            transcripts.append(f"artifact_hashes_equal={output_hashes[0] == output_hashes[1]}")
            log = evidence / f"{stamp}-generation.log"
            log.write_text("\n".join(transcripts) + "\n", encoding="utf-8")
            code = 0 if okay else 1
            print(f"[generation] exit={code}; both generators deterministic and outputs equal={'PASS' if okay else 'FAIL'}; log={log}", flush=True)
            records.append(("generation", code, None, None))

        reference_setup_ok = True
        if args.scope in ("all", "reference"):
            setup_log = evidence / f"{stamp}-reference-setup.log"
            setup_code = setup_reference(unity, reference, setup_log)
            reference_setup_ok = setup_code == 0
            records.append(("reference-setup", setup_code, None, 0 if setup_code == 0 else 1))

        consumer_setup_ok = True
        if args.scope in ("all", "consumer") and consumer_gen.returncode == 0:
            setup_log = evidence / f"{stamp}-consumer-setup.log"
            setup_code = setup_reference(unity, consumer, setup_log)
            consumer_setup_ok = setup_code == 0
            records.append(("consumer-setup", setup_code, None, 0 if setup_code == 0 else 1))
        elif args.scope in ("all", "consumer"):
            consumer_setup_ok = False

        projects = (("reference", reference), ("consumer", consumer))
        if not reference_setup_ok:
            projects = tuple(pair for pair in projects if pair[0] != "reference")
        if not consumer_setup_ok:
            projects = tuple(pair for pair in projects if pair[0] != "consumer")
        if args.scope != "all":
            projects = tuple(pair for pair in projects if pair[0] == args.scope)
        platforms = ("EditMode", "PlayMode") if args.platform == "all" else (args.platform,)
        for project_name, project in projects:
            for platform in platforms:
                label = f"{project_name}-{platform.lower()}"
                result = evidence / f"{stamp}-{label}.xml"
                log = evidence / f"{stamp}-{label}.log"
                command = [str(unity), "-batchmode", "-projectPath", str(project), "-runTests",
                           "-testPlatform", platform, "-testResults", str(result), "-logFile", str(log)]
                if args.test_filter:
                    command.extend(["-testFilter", args.test_filter])
                records.append((label, *run(label, command, log, project)))

    summary_path = evidence / f"{stamp}-summary.json"
    summary = {
        "unity_executable": str(unity),
        "unity_version": "6000.6.5f1",
        "source_projects": {"reference": "examples/main-menu", "consumer": "evidence/clean-consumer"},
        "isolation": "temporary copies without Library, Temp, Logs, obj, UserSettings or .git; the reference copy uses a copied candidate package",
        "results": [
            {"suite": name, "exit_code": code, "passed": passed, "failed": failed}
            for name, code, passed, failed in records
        ],
    }
    summary_path.write_text(json.dumps(summary, indent=2) + "\n", encoding="utf-8")
    print(f"\nSummary: {summary_path}", flush=True)
    return 0 if all(code == 0 and failed in (None, 0) for _, code, _, failed in records) else 1


if __name__ == "__main__":
    raise SystemExit(main())
