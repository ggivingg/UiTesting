# Release plan

## 0.7.0 — Reusable Display Settings (proposed candidate scope)

Per the 0.7.0 feature proposal, this candidate scope advances reusable Display Settings on top of the approved 0.5.0 foundation and 0.6.0 audio preferences. The historical roadmap below listed Gameplay UI for 0.7.0; this scope change is explicit and remains proposed until the release is reviewed. Do not tag or publish until Unity reference and isolated consumer EditMode/PlayMode/generator checks pass, the desktop player is built, screenshots and physical keyboard/mouse review are recorded, and the user approves.

## 0.1.0 — Main Menu (released)

Deliver a deterministic config-to-UXML/USS generator, a reusable UI Toolkit runtime, and a reference Unity application with working Start, Settings/Back, and Quit interactions. Package identifier: `com.uinity`. Unity Editor pin: `6000.6.5f1` (installed executable integrity checked; package compilation and batch tests pass).

### Acceptance gates

1. Config parser validates supported fields/actions and reports actionable errors.
2. Generation is deterministic/idempotent and creates a manifest with input/output hashes and tool/editor versions.
3. Unity Editor compilation and EditMode/PlayMode interaction validation pass on 6000.6.5f1.
4. Screenshots from Unity are captured at 1280x800 and 1920x1080 and reviewed by a human.
5. A clean consumer Unity project installs the package and runs its sample without repository access.
6. Package metadata, documentation, changelog, license and release evidence are complete.

The 0.1.0 package is tagged as `v0.1.0`; see [review evidence](../evidence/review.md).

### Current review state (2026-11-03)

The generator, reference scene wiring, EditMode/PlayMode suite, isolated local-package consumer and human visual review passed for 0.1.0. See [review evidence](../evidence/review.md).

## 0.2.0 — Pause/Navigation (candidate)

Extend the generator with Pause Menu UXML/USS, reusable pause/resume routing through a typed game-owned adapter, Settings return-to-pause, and an interactive reference placeholder. Do not tag or publish until automated reference and clean-consumer tests, desktop player startup, screenshots at 1280 × 800 and 1920 × 1080, and human approval are recorded.

The GitHub CLI is unavailable in this environment, so no issue status could be checked. This local scope follows the user-provided 0.2.0 request. Unity validation and a macOS player build now pass; the candidate report records the licensing root cause, clean-consumer tests, screenshots, and remaining human input review. The candidate remains unreleased pending approval.

## 0.3.0 — Save/Load (candidate)

Extend the generated Main Menu and Pause Menu with Continue, Load Game, and Save Game. `IGameSaveAdapter` owns only the UI-facing enumeration/save/load contract; games retain serialization and storage ownership. The reference cube adapter demonstrates three persistent slots under `Application.persistentDataPath`. Do not tag or publish until required physical input review, clean cold-consumer verification, restart playtest, and human approval are recorded.

### Candidate verification (2026-11-04)

Reference EditMode passed 4/4 and PlayMode passed 20/20; the isolated local-package consumer passed EditMode 4/4 and PlayMode 20/20. Seven Python tests pass, generation is deterministic, and ten Unity panel captures validate at 1280×800 and 1920×1080. The macOS player builds with zero errors/warnings and initializes successfully. See [candidate report](../evidence/playtest/20261104-0.3.0-candidate.md).

Status remains **PARTIAL**: dynamic save-slot pointer selection and physical controller input are not verified, the cold consumer import stalled at Unity's initial disk-cache trim, and real application-restart persistence and human review remain pending. The candidate is not tagged or published.

## 0.4.0 — Gameplay HUD (baseline included in 0.5.0)

Adds the optional config-driven Gameplay HUD, typed change-driven adapter, and a reference arena loop extending the movable cube. Reference save data includes the HUD state. The Gameplay HUD functionality is present in the 0.5.0 release and its Unity suites pass. The existing immutable `v0.4.0` tag points to a commit whose `package.json` still identifies version 0.3.0. It was not retargeted; install `v0.5.0` for the validated HUD and Settings Foundation.

## 0.5.0 — Settings Foundation (released)

Build game-agnostic typed settings definitions and registration, generated Settings UXML/USS, staged edit sessions, validation, explicit Apply/Cancel/Restore Defaults, and independent versioned persistence. Demonstrate boolean, numeric, choice, and read-only values in the reference cube application. Preserve the shared Settings route from Main Menu and Pause. Full Audio, Display, Controls, Accessibility, and rebinding systems remain out of scope.

Unity 6000.6.5f1 reference and isolated clean-consumer validation passed: Python/generator/package checks 19/19, reference EditMode 13/13 and PlayMode 28/28, clean-consumer EditMode 13/13 and PlayMode 28/28. Deterministic generation, the standalone desktop build, and 21 Unity-rendered screenshots at 1280×800 and 1920×1080 passed. The user confirmed physical pointer and keyboard functionality and approved the release on 2026-11-04. See [review record](../evidence/review-0.5.0.md) and [release report](../evidence/playtest/20261104-0.5.0-candidate.md). Install with `https://github.com/groundplayGG/uinity.git#v0.5.0`.

## 0.6.0 — Audio Preferences (approved)

Extend the 0.5.0 Settings Foundation with reusable Master, Music, and SFX percentage controls plus Master Mute. Staged audio settings preview through a typed game-owned backend, Apply persists using the existing versioned Settings store, and Cancel restores committed audible values. The reference uses a configurable AudioMixer backend with separate Master/Music/SFX buses and original local audio assets. Other settings systems remain out of scope.

Reference and isolated clean-consumer validation pass under Unity 6000.6.5f1: EditMode 20/20 and PlayMode 30/30 in each; Python/generator/package tests pass 20/20. The AudioMixer integration tests cover independent channels, dB conversion, mute/unmute, and retained levels. The macOS player was manually reviewed; the user confirmed music and SFX work and approved the release on 2026-11-05. Unity-rendered screenshots cover Audio Settings at 1280×800 and 1920×1080, along with pending and muted states. The deterministic source archive and checksum are recorded in `evidence/playtest/20261105-0.6.0-candidate-review.md` and `.sha256`. Status: **APPROVED**. Release record: [review-0.6.0](../evidence/review-0.6.0.md).

## 0.8.0 — UI Art Manifest & Placeholder Generation (approved)

Adds the versioned 30-asset UI art manifest, deterministic placeholder generation, provenance-based replacement status, semantic-key lookup/binding and overrides, scoped Unity import settings, offline contact sheet, and reference cube replacement demonstration. Unity 6000.6.5f1 reference and isolated clean-consumer suites pass: EditMode 32/32 and PlayMode 33/33 in each; Python/generator/package tests 28/28. Forty-six actual Unity UI Toolkit screenshots passed image validation at 1280×800 and 1920×1080. The user confirmed manual keyboard/pointer, Audio/Display Settings, Save/Load, and Sample Art checks pass and approved release on 2026-11-06. See [review record](../evidence/review-0.8.0.md) and [candidate report](../evidence/art/20261106-0.8.0-candidate.md).
