# Changelog

## [0.6.0] - Unreleased candidate

- Added reusable Audio setting definitions for Master, Music, SFX, and Master Mute on top of the 0.5.0 Settings Foundation.
- Added an optional staged preview adapter hook so volume changes can be auditioned immediately and Cancel can restore committed audio values without persisting previews.
- Added a typed `IAudioSettingsBackend`, safe percentage-to-decibel conversion, channel capability diagnostics, and a configurable AudioMixer backend with short ramps.
- Extended deterministic generation with versioned audio settings configuration and added original reference music and sound effects routed through a three-bus AudioMixer.
- Unity 6000.6.5f1 validation passes on the reference and isolated consumer: EditMode 20/20 and PlayMode 30/30 in each; Python/package/generator tests pass 20/20.
- The AudioMixer PlayMode fixture verifies independent music/SFX levels, master mute, zero-volume silence, and restoration. Settings session recreation verifies persisted values.
- The macOS standalone player builds but crashes during scene deserialization with a corrupted `level0` error; the failed bundle is quarantined outside the launch path. Unity-rendered screenshots and physical audio/keyboard/mouse playtest remain pending. Candidate is not tagged or published.

## [0.5.0] - 2026-11-04

- Added game-agnostic typed setting definitions for booleans, ranged numbers, choices, and read-only values, with stable ids, categories, defaults, descriptions, validation, and persistence flags.
- Added registry/session/store contracts with staged, committed, and default values; Apply, Cancel, staged Restore Defaults, deterministic versioned JSON, malformed-data recovery, and schema-version diagnostics.
- Added generated Settings UXML/USS and a reusable runtime presenter that renders registered game definitions without game-specific UI code.
- Extended Main Menu and Pause Settings flows to bind an `ISettingsAdapter` and return to the originating screen.
- Added reference settings for a debug grid, cube speed, cube color, and read-only application version.
- Unity 6000.6.5f1 reference and isolated clean-consumer validation passed: EditMode 13/13 and PlayMode 28/28 in each project; Python/generator/package checks passed 19/19.
- Captured and validated 21 Unity-rendered UI Toolkit screenshots across 1280×800 and 1920×1080. Built and opened the macOS reference player for manual review.
- Candidate report, playtest checklist, logs, screenshot manifest, package archive, and SHA-256 are recorded under `evidence/playtest/`.
- User completed physical pointer and keyboard review and approved 0.5.0 on 2026-11-04. See `evidence/review-0.5.0.md`.

## [0.4.0] - Unreleased candidate

- Added reusable generated Gameplay HUD components and typed `IGameplayHudAdapter` change notifications.
- Added a compact reference arena demonstrating collection, health damage/recovery, resource spend/refill, objective completion, and contextual prompts.
- Extended reference save data to restore health, resources, counter, and objective with the cube position.
- Added deterministic optional `gameplay_hud` configuration and generated UXML, USS, component configuration, and manifest hashes.
- Final Unity 6000.6.5f1 run: reference EditMode 4/4 and PlayMode 26/26; isolated clean consumer EditMode 4/4 and PlayMode 26/26. The shared execution coordinator serialized all Editor jobs successfully.
- Python tests passed 18/18; generator repeatability passed with no output changes. Standalone macOS candidate player built successfully (0 errors, 0 warnings).
- Captured Unity-rendered HUD screenshots at 1280×800 and 1920×1080. User approved the baseline on 2026-11-04; physical controller and Steam Deck checks remain deferred until 1.0. Package publication has not been authorized.

## [0.3.0] - Unreleased candidate

- Added the typed `IGameSaveAdapter` contract and three-slot Save/Load UI with timestamps, playtime metadata, empty/corrupt states, overwrite confirmation, status feedback, and origin-aware Back navigation.
- Added Continue from the latest valid slot and New Game session reset behavior.
- Extended deterministic generation for Save Game, Load Game, slot template, overwrite dialog, and supporting USS while retaining legacy configuration output.
- Added a persistent reference adapter storing demonstration cube position and playtime under `Application.persistentDataPath`.
- Added save/load runtime and persistence tests. Candidate remains unreleased pending complete input verification, clean-consumer validation, desktop build evidence, and human approval.

## [0.2.0] - Unreleased

- Added reusable pause/resume presentation with a typed `IGameplayPauseAdapter` contract for game-owned pause state and session reset.
- Extended deterministic JSON generation to optionally produce Pause Menu UXML/USS; existing 0.1.0 configurations remain valid.
- Added Escape/Cancel and controller UI input pause flow, Settings return-to-pause, and Main Menu return behavior.
- Added an interactive reference gameplay placeholder and pause menu sample.
- Preserved the `com.uinity` package ID and existing `IMenuActions` main menu contract.

## [0.1.0] - 2026-11-04

- Initial config-driven UI Toolkit main menu generator and reusable runtime controller.
- Reference actions intentionally simulate game start/settings/quit integration.

### Migration note for 0.1.0 candidate

The unreleased 0.1.0 candidate now uses package ID `com.uinity`, namespaces `UiNity` and `UiNity.Editor`, and assemblies `UiNity.Runtime` and `UiNity.Editor`. This replaces the former organization-scoped package/API identity; projects must update their package manifest entries and assembly references before installing this candidate. The package remains version 0.1.0 and is not tagged or published.
