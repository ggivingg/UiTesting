# Main Menu, Settings, Pause, Save/Load, and Gameplay HUD sample

`ui.json` is the source configuration. Generate Main Menu, Pause Menu, Save/Load, the Settings Foundation screen (when `settings_foundation.enabled` is true), Audio settings configuration (when `audio_settings.enabled` is true), and (when `gameplay_hud.enabled` is true) Gameplay HUD UXML/USS and component config with `Editor/uinity_generate.py`. HUD components are independently enabled; Audio definitions are registered through `AudioSettingsModule` and rendered in the existing generated Settings screen. Generated files show hierarchy in UI Builder and should be treated as generated content.

Use a UIDocument with `MainMenuController` and assign the generated screen trees, a MonoBehaviour implementing `IMenuActions`, a game-owned `IGameplayPauseAdapter`, and a `MonoBehaviour` implementing `IGameSaveAdapter`. uiNity owns screen navigation and save-slot presentation; the consuming game owns serialization and gameplay state. The reference `ReferenceSaveAdapter` stores the movable cube's position and playtime as JSON under `Application.persistentDataPath/uiNityReference/saves`, for demonstration only.

The `IGameplayHudAdapter` contract exposes a typed snapshot and change event; game code owns the values and serialization. The sample arena demonstrates collection, hazard damage, recovery, spending/refilling energy, a beacon objective, and a proximity prompt. Controls: WASD/arrows move, Space spends resource, R replenishes resource, E interacts, Escape pauses. New Game resets all HUD data. Save/Load restores position, health, energy, collectibles, objective, and playtime. The arena and save adapter are reference mock gameplay, not production integrations. Missing and malformed save files are surfaced as empty/corrupt slots.

## Settings Foundation

Set `settings_foundation` to `{ "enabled": true, "schema_version": 1 }` in `ui.json`; the generator creates `Generated/Settings.uxml` and `Generated/settings.uss`. Assign that tree to `MainMenuController.settingsScreen` and a game-owned `MonoBehaviour` implementing `ISettingsAdapter` to `settingsProvider`. Register typed definitions through `SettingsRegistry`:

```csharp
var registry = new SettingsRegistry();
registry.Register(SettingDefinition.Boolean("audio.music-enabled", "Music", true, "Audio", "Enable music playback."));
registry.Register(SettingDefinition.Number("game.camera-speed", "Camera Speed", 4f, 1f, 8f, 0.5f, "Gameplay"));
registry.Register(SettingDefinition.Choice("game.quality", "Quality", "Balanced", new[] { "Low", "Balanced", "High" }, "Display"));
registry.Register(SettingDefinition.ReadOnly("app.version", "Application Version", Application.version, "Information"));
```

The adapter exposes the registry, an `ISettingsStore`, the displayed application version, and `ApplyCommittedValues`. The framework loads known persisted values over defaults, stages edits, validates them, and persists only on Apply. Cancel discards staged edits; Restore Defaults stages defaults and waits for Apply. `PlayerPrefsSettingsStore` stores versioned JSON under a game-chosen namespace, independent of gameplay save slots. Unknown keys are ignored; malformed or unsupported schema data falls back to registered defaults with a diagnostic. Games own the effects of committed settings.

## Audio Settings integration

Set `audio_settings.enabled` to true in `ui.json`; generation adds `Generated/audio-settings-config.json`, which contains the versioned defaults and whether Music and Sound Effects controls should be registered. Pass that configuration to `AudioSettingsModule.TryRegister(registry, backend, configuration, out diagnostic)`. The module registers Master Volume, Master Mute, and only the Music/SFX channels supported by the backend. It reuses the `SettingsSession`, Settings UI, and `ISettingsStore` above.

Implement `IAudioSettingsBackend` for the game’s own mixer or audio engine. `ValidateConfiguration` should diagnose missing routes; `TryApply` receives `AudioSettingsValues` on preview, Apply, Cancel rollback, and startup restore. The adapter hosting it should implement `ISettingsPreviewAdapter.TryPreviewValues` and call `AudioSettingsModule.TryApply` so slider changes are audible before Apply. Keep the backend’s last committed settings separate from preview values if the game needs additional rollback behavior.

The package `AudioMixerSettingsBackend` is a configurable reference implementation. Assign an AudioMixer and the exposed parameter names for Master, Music, and SFX; route music sources through the Music group and effect sources through SFX, both under Master. The reference mixer asset uses `MasterVolume`, `MusicVolume`, and `SfxVolume`. Do not reuse those names or the included mixer when a game has its own routing.

The UI stores percentages from 0 to 100. `AudioSettingsModule.PercentToDecibels` maps linear amplitude with `20 * log10(percent / 100)`, clamped to -80 dB; 0% maps safely to -80 dB, 50% is about -6.02 dB, and 100% is 0 dB. Master mute sets only the master bus to silence; it preserves the master, music, and SFX slider values. The reference backend ramps mixer parameters over 0.12 seconds. Apply persists via the existing versioned Settings store; Cancel previews the previously committed values; Restore Defaults stages defaults until Apply.

The Audio category also provides `Restore Audio Defaults`, which stages only registered audio values. The global `Restore Defaults` button stages every setting. Neither writes to persistence until Apply.

Games without music or SFX can set the corresponding `audio_settings` channel flag false or provide a backend that reports the channel as unsupported. The control is omitted and the registration diagnostic names the omitted channel. No extra persistence file or audio package is used.

## Display Settings integration

Set `display_settings.enabled` to true in `ui.json`; generation adds `Generated/display-settings-config.json`. Add `UnityDisplaySettingsAdapter` to the game object hosting the settings provider (or implement `IDisplayTransactionAdapter` for a platform-specific backend), then register Display definitions before creating the `SettingsSession`:

```csharp
var display = GetComponent<UnityDisplaySettingsAdapter>();
var registry = new SettingsRegistry();
if (!DisplaySettingsModule.TryRegister(registry, display, out var diagnostic))
    throw new InvalidOperationException(diagnostic);
var session = new SettingsSession(registry,
    new PlayerPrefsSettingsStore("my-game.settings"));
```

`MainMenuController` binds the adapter through the same `ISettingsAdapter` instance used for the Settings Foundation. The presenter stages resolution, mode, VSync, and requested frame-rate preferences in that same session. Resolution and mode changes use the 15-second Keep/Revert flow; pending changes are written to a separate namespaced recovery marker, while the versioned settings store is updated only after Keep. `UnityDisplaySettingsAdapter.Awake` recovers an interrupted transaction before settings are loaded. The reference exposes Exclusive Fullscreen only in Windows Standalone; macOS and Steam Deck must use the modes reported by their adapter. A frame-rate limit is a request, and VSync may override it.
