# uiNity 0.6.0

Generate Unity UI Toolkit UXML and USS from a checked-in JSON menu configuration. The generated assets define presentation; `MainMenuController` binds screens to `IMenuActions`, optional Gameplay/Pause/Save-Load/Settings screens, and typed game-owned adapters. The game owns gameplay and committed settings effects; uiNity provides reusable settings editing, validation, and persistence contracts.

## Generate

From the repository root:

```sh
python3 tools/uinity_generate.py --config examples/main-menu/ui.json --output examples/main-menu/Assets/Uinity/Generated
```

Only files under the specified output directory are written. Generated outputs include Main Menu assets and manifest; an enabled `pause_menu` adds Pause Menu assets, and `save_load: {"enabled": true, "slots": 3}` adds Save Game, Load Game, SaveSlot, OverwriteConfirmation, and `save-load.uss`. Three slots are required. Generation updates only files whose contents differ. Keep generated files under a generated directory and put customized assets elsewhere; assign customized assets to the controller to preserve edits. Manifest hashes and provenance include generator version and configuration.

When `gameplay_hud.enabled` is true, generation also emits `GameplayHud.uxml`, `gameplay-hud.uss`, and `gameplay-hud-config.json`. Each component has an independent `enabled`, `label`, `value`, and optional USS class hook. When `settings_foundation` is `{ "enabled": true, "schema_version": 1 }`, generation emits `Settings.uxml` and `settings.uss`. The generated screen supplies stable hosts/actions; setting rows are built from registered game definitions at runtime. Repeated runs update only changed files and preserve files outside the generated directory.

When `audio_settings` is enabled alongside `settings_foundation`, generation also emits versioned `audio-settings-config.json`. `AudioSettingsModule.TryRegister` adds Master Volume and Master Mute plus Music and SFX sliders supported by the registered `IAudioSettingsBackend`. It uses the existing Settings category, session, presenter, and persistence store; it does not add a second screen or save system.

When `display_settings` is enabled, generation emits `display-settings-config.json`. Register the existing Settings Foundation with an `IDisplayTransactionAdapter` and call `DisplaySettingsModule.TryRegister` before creating its `SettingsSession`. The adapter supplies supported `DisplayResolution` values, supported `UiNityDisplayMode` values, current effective settings, safe defaults, and typed apply/confirm/revert operations. `UnityDisplaySettingsAdapter` uses `Screen.resolutions`, `Screen.SetResolution`, `QualitySettings.vSyncCount`, and `Application.targetFrameRate`; games can provide a different implementation behind the same contract. The Settings presenter shows Resolution, Display Mode, VSync, and Frame Rate Limit under Display, with per-category Restore Display Defaults.

Resolution entries retain aspect ratio and rational refresh-rate distinctions. Enumeration falls back to the active resolution; unavailable settings are rejected or fall back to a safe supported value. Unity Exclusive Fullscreen is exposed only in Windows Standalone builds. Windowed and borderless fullscreen are exposed by the reference implementation where Unity supports changing display mode. The Unity display adapter requests the 30/60/120 FPS cap or unlimited (`Application.targetFrameRate = -1`). VSync sets `QualitySettings.vSyncCount` and suppresses the explicit cap request; actual presentation rate remains subject to platform, display, and hardware limits.

Resolution or mode changes write a recovery record before calling Unity, then wait for the effective state and require a 15-second Keep Changes decision. Revert, timeout, focus loss, Escape, or an interrupted launch restores the previous configuration. Only Keep Changes commits settings through the existing versioned settings store. Keep settings storage separate from gameplay slots. The reference adapter runs recovery during `Awake`, before the Settings session loads. Last-known-good display values are stored separately from an in-flight change.

Minimal reference integration:

```csharp
var adapter = GetComponent<UnityDisplaySettingsAdapter>();
var registry = new SettingsRegistry();
if (!DisplaySettingsModule.TryRegister(registry, adapter, out var diagnostic))
    throw new InvalidOperationException(diagnostic);
var session = new SettingsSession(registry,
    new PlayerPrefsSettingsStore("my-game.settings"));
```

Steam Deck and macOS must not assume Exclusive Fullscreen. This implementation omits Exclusive Fullscreen outside Windows Standalone, does not guarantee FPS throughput, and does not switch displays. `Screen.resolutions` enumerates supported full-screen resolutions and Unity may apply the nearest effective configuration; the adapter verifies the effective result before confirmation.

The Unity batch entry point is `UiNity.Editor.UinityGenerate.GenerateFromCommandLine` with `-uinityConfig <path> -uinityOutput <directory>`. It requires the Python 3 interpreter on PATH.

## Runtime setup

Add a `UIDocument` with `PanelSettings`, assign generated screen assets, `MainMenuController`, and an `IMenuActions` provider. Implement `ISettingsAdapter` with a `SettingsRegistry`, an `ISettingsStore`, `ApplicationVersion`, and `ApplyCommittedValues`. Register `SettingDefinition.Boolean`, `.Number`, `.Choice`, or `.ReadOnly` definitions. `SettingsSession` separates defaults, committed values, and staged edits; Apply validates and persists, Cancel discards, and Restore Defaults stages defaults without writing until Apply. `PlayerPrefsSettingsStore` uses a namespaced versioned JSON document, independent of gameplay save slots. Add a game-owned `MonoBehaviour` implementing `IGameplayPauseAdapter`; for the HUD and Save/Load setup, see the `IGameplayHudAdapter` and `IGameSaveAdapter` sections below. `IGameSaveAdapter` does not prescribe save serialization or storage.

For Audio, implement `IAudioSettingsBackend.ValidateConfiguration` and `TryApply`, register the definitions with `AudioSettingsModule.TryRegister`, and have the settings adapter implement `ISettingsPreviewAdapter.TryPreviewValues` to preview staged levels. Apply persists through the same `ISettingsStore`; Cancel re-previews committed values. `AudioMixerSettingsBackend` is a configurable AudioMixer implementation. Expose volume parameters on a Master group and separate Music/SFX child groups; assign each `AudioSource.outputAudioMixerGroup` to its bus. The reference parameter names are examples and can be changed in the inspector. Percentages map to linear amplitude, then `20 * log10(linear)`, clamped at -80 dB; 0% is safe silence, 50% is approximately -6.02 dB, and 100% is 0 dB. Master mute silences Master while retaining all slider values. The reference implementation ramps live changes over 0.12 seconds.

`Restore Audio Defaults` stages defaults for the Audio category only. The global `Restore Defaults` action stages defaults for every registered setting. Both actions preview their staged values and persist only after Apply; Cancel restores committed values.

Enable Input System in Project Settings and add an `EventSystem` with `InputSystemUIInputModule` plus a `PanelInputConfiguration` set to `PanelInputRedirection.Always`. The module's UI actions provide keyboard and controller navigation, Submit/Confirm, and Cancel/Back; Escape and the mapped controller Menu/Start button open Pause during gameplay. Settings and Save/Load opened from Pause return to Pause when backed out. Returning to Main Menu calls the gameplay adapter reset contract. Continue selects the available slot with the newest timestamp.

## Limits

The reference arena and JSON save adapter demonstrate integration only; games own production gameplay state and serialization. The sample writes gameplay saves under `Application.persistentDataPath/uiNityReference/saves`; audio and other settings remain in the versioned settings store. Install the package from Git with `https://github.com/groundplayGG/uinity.git#v0.6.0` after release approval.
