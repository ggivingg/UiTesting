# uiNity 0.1.0 review evidence

**Status: PASS for the current 0.1.0 candidate validation.** Human visual approval: APPROVED by the user on 2026-11-04. No `v0.1.0` tag or package publication was created. Actual Steam Deck hardware was not tested and is not claimed.

## Unity Editor

- Version: `6000.6.5f1`, revision `3ff58d469c8a`, branch `6000.6/staging`.
- Executable: `/Applications/Unity/Hub/Editor/6000.6.5f1/Unity.app/Contents/MacOS/Unity`.
- Integrity: `unity editors verify 6000.6.5f1` reports Editor, WebGL support, and documentation present. `unity license status` reports Unity Personal active.
- Batch mode: the Editor initialized, resolved UPM dependencies, compiled both package assemblies, generated the reference scene, and ran EditMode/PlayMode tests. The installed Editor is suitable for this project and is pinned consistently in both Unity projects.

## Validation results

| Gate | Result | Evidence |
|---|---|---|
| Python generator | PASS, 4/4 | Latest isolated run: [Test log](playtest/20261104-004703-python.log) |
| Reference EditMode | PASS, 4/4 | Latest isolated run: [NUnit XML](playtest/20261104-004703-reference-editmode.xml), [Editor log](playtest/20261104-004703-reference-editmode.log) |
| Reference PlayMode | PASS, 10/10 | Latest isolated run: [NUnit XML](playtest/20261104-004703-reference-playmode.xml), [Editor log](playtest/20261104-004703-reference-playmode.log) |
| Clean consumer EditMode | PASS, 4/4 | Latest isolated run: [NUnit XML](playtest/20261104-004703-consumer-editmode.xml), [Editor log](playtest/20261104-004703-consumer-editmode.log) |
| Clean consumer PlayMode | PASS, 10/10 | Latest isolated run: [NUnit XML](playtest/20261104-004703-consumer-playmode.xml), [Editor log](playtest/20261104-004703-consumer-playmode.log) |
| Package local install | PASS | `clean-consumer/Packages/manifest.json` uses `file:../CandidatePackage`; `packages-lock.json` records `source: local`. |
| Generator in isolated package | PASS | Generated `Assets/Uinity/Generated` using only `CandidatePackage/Editor/uinity_generate.py` and its included sample config. |
| Reference scene wiring | PASS | EditMode test opens the saved scene and checks controller, generated UXML, package screens, adapter and PanelSettings references. |
| Input System virtual controller path | PASS | 2 added tests cover virtual Gamepad D-pad up/down, left analog, South/Submit, East/Cancel, keyboard submit, focus initialization/restoration, EventSystem panel selection and one navigation/submit event per press. [Reference](../examples/main-menu/evidence/controller-playmode-results.xml), [clean consumer](clean-consumer/evidence/clean-controller-playmode.xml). |
| Pointer input path | PASS, virtual device | PlayMode test routes a virtual Mouse through `InputSystemUIInputModule`, observes UI Toolkit hover enter/leave, invokes Settings, and clicks Back. Physical mouse hardware was not tested. |
| Manual player button flow | PASS, user reported | Start Game, Settings, Back and Quit all worked in the interactive standalone player; input methods were not specified. [Session record](playtest/interactive/20261104-064503/session.json). |
| Target resolution matrix | PASS | Seven Unity RenderTexture captures; exact PNG dimensions, panel bounds, expected screen content, and non-overlap checks pass. [Capture manifest](screenshots/capture-manifest.json), [image validation log](screenshots/image-validation.log). |
| Unity screenshot workflow | PASS | Standalone Unity player rendered UI Toolkit panels to `PanelSettings.targetTexture` on Metal and encoded render pixels as PNG. [Player log](screenshots/unity-player.log), [build log](screenshots/unity-build.log). |

## Controller event-path diagnosis and fix

The reference project was locked by interactive Unity PID `76119`; it was left running. Tests ran in isolated copy `/private/tmp/uinity-controller-test`, using Unity Input System `1.20.0`, uGUI `2.6.0`, and Unity Test Framework virtual devices. The clean consumer used its physically copied candidate at `evidence/clean-consumer/CandidatePackage`. No files in the active Editor process were used to run automated tests.

The original scene had no `EventSystem`, `InputSystemUIInputModule`, or `PanelInputConfiguration`, and Project Settings selected the legacy Input Manager. In the first isolated diagnostic with the Input System module installed, `UI/Navigate` was enabled and read the virtual D-pad vector, and the panel had a `PanelEventHandler`; the first failed propagation point was `EventSystem.currentSelectedGameObject == null` while the panel's Start button already had focus. Unity's input module forwards navigation to the EventSystem-selected GameObject, so it had no selected panel handler to receive the event.

The runtime controller now synchronizes the focused panel's `PanelEventHandler` GameObject with EventSystem selection after the bridge is created, and after focusing a screen control. The Settings screen also handles UI Toolkit's Cancel event as Back. The reference scene includes `PanelInputConfiguration` (`Always`), `EventSystem`, and `InputSystemUIInputModule`; both projects enable the Input System. Package metadata pins Input System `1.20.0` and uGUI `2.6.0`.

An initial full-suite apparent duplicate came from a test counter that was not reset between methods. After resetting per-test counters, the test observes exactly one `NavigationMoveEvent`, one `NavigationSubmitEvent`, and one Settings action per press. The earlier controller-only reports passed 9/9; the latest complete reports include virtual mouse interaction and pass 10/10.

## Clean consumer installation

`clean-consumer` is a separate Unity project. Its candidate package is a physical copy at `CandidatePackage`; no path points back to the generator repository. The manifest installs it as a local UPM package. UPM resolves the package's declared Input System `1.20.0`, uGUI `2.6.0`, and UIElements dependencies. The consumer passed 4 EditMode and 10 PlayMode tests, including virtual controller and mouse input through the installed package.

## Identity migration and one-command playtest

The unreleased package candidate now uses `com.uinity`, C# namespaces `UiNity` / `UiNity.Editor`, and assemblies `UiNity.Runtime` / `UiNity.Editor`. The reference and isolated consumer manifests, lock files, scene class identifiers, tests and generated package copy use the new identity. A case-insensitive source scan found no remaining old package, namespace, assembly or source-file identifiers; project instructions and the license retain their organization and pipeline context.

The repository and package-local generators are aligned. The repeated generation check confirms both are no-ops on their second run and generate identical UXML/USS outputs. The clean consumer's generated USS was regenerated to match the package generator. Existing Unity screenshot PNGs were preserved without recapture; capture hashes remain in the manifest. Run `python3 tools/playtest_ui.py` from the repository root to repeat the Python, determinism, reference and clean-consumer suites in temporary project copies. See the [latest summary](playtest/20261104-004703-summary.json) and [generation log](playtest/20261104-004703-generation.log).

## Manual interactive playtest

The standalone reference player was built from an isolated project copy with Unity `6000.6.5f1` and opened successfully. The user reported that Start Game, Settings, Back and Quit all worked. The input methods used were not specified, so this records the action flow only; virtual-device input is separately covered by PlayMode tests. The user approved the visuals on 2026-11-04. Run `python3 tools/playtest_ui.py --interactive` to build and open the player again. [Session record](playtest/interactive/20261104-064503/session.json), [Unity build log](playtest/interactive/20261104-064503/unity-build.log).

## Unity screenshots and responsive layout

Unity `6000.6.5f1` built and ran a standalone macOS reference player on the Apple M5 Metal backend. The player rendered each UI Toolkit panel into a `PanelSettings.targetTexture` RenderTexture at the requested size, then used `Texture2D.ReadPixels` and `EncodeToPNG`. No desktop or synthetic image content was used. Capture details are in [unity-player.log](screenshots/unity-player.log) and [capture-manifest.json](screenshots/capture-manifest.json).

The first rendered captures exposed a layout defect: each cloned screen wrapper was only as tall as its content, leaving the lower part of the panel empty. The runtime screen container now grows to fill the UIDocument root. Unity then asserted expected panel dimensions at each aspect ratio, checked expected screen text and button count, verified labels/buttons remain inside the panel, and checked buttons for overlap. The PNG validator confirmed exact dimensions, consistent background corners, and nonblank image content. The user reviewed and approved the visuals.

Steam Deck captures appear first:

| Capture | Resolution | Unity-rendered screenshot |
|---|---:|---|
| Main menu | 1280 × 800 | ![Steam Deck main menu](screenshots/steam-deck-main-menu.png) |
| Start focused | 1280 × 800 | ![Steam Deck menu with Start focused](screenshots/steam-deck-focused-start.png) |
| Settings | 1280 × 800 | ![Steam Deck Settings screen](screenshots/steam-deck-settings.png) |
| Simulated gameplay | 1280 × 800 | ![Steam Deck simulated gameplay](screenshots/steam-deck-gameplay.png) |

Desktop comparison captures:

| Capture | Resolution | Unity-rendered screenshot |
|---|---:|---|
| Desktop Full HD | 1920 × 1080 | ![Desktop 1080p main menu](screenshots/desktop-1080p-main-menu.png) |
| Desktop QHD | 2560 × 1440 | ![Desktop QHD main menu](screenshots/desktop-1440p-main-menu.png) |
| Desktop 16:10 | 1920 × 1200 | ![Desktop 16:10 main menu](screenshots/desktop-16x10-main-menu.png) |

Virtual pointer hover/click is now verified in PlayMode through Unity's input and UI Toolkit event path. Physical mouse hardware and physical Steam Deck hardware were not tested.

## Capture and regression commands

The capture player was built from isolated project copy `/private/tmp/uinity-render-capture2` because the reference project had an interactive Editor open. That Editor was left running. Logs and test results are preserved in `evidence/screenshots/`.

```sh
# Build capture player (Succeeded, 0 errors, 0 warnings; exit 0)
/Applications/Unity/Hub/Editor/6000.6.5f1/Unity.app/Contents/MacOS/Unity -batchmode -nographics -quit -projectPath /private/tmp/uinity-render-capture2 -executeMethod UiNityScreenshotBuild.Build -logFile /Users/air/Documents/code/groundplay/uinity/evidence/screenshots/unity-build.log
# Launch/activate player; it writes seven captures and exits after count=7
open -a /private/tmp/uinity-render-player/uiNity.app --args --uinity-capture-dir /Users/air/Documents/code/groundplay/uinity/evidence/screenshots
# Validate dimensions, decode PNG pixels, check nonblank content/corners, and write hashes
python3 tools/validate_unity_screenshots.py
# Final reference EditMode (4/4, exit 0)
/Applications/Unity/Hub/Editor/6000.6.5f1/Unity.app/Contents/MacOS/Unity -batchmode -nographics -projectPath /private/tmp/uinity-controller-test -runTests -testPlatform EditMode -testResults evidence/final-editmode-results.xml -logFile /private/tmp/uinity-controller-test/final-editmode.log
# Earlier reference PlayMode run, including virtual controller tests (9/9, exit 0)
/Applications/Unity/Hub/Editor/6000.6.5f1/Unity.app/Contents/MacOS/Unity -batchmode -nographics -projectPath /private/tmp/uinity-controller-test -runTests -testPlatform PlayMode -testResults evidence/final-playmode-results.xml -logFile /private/tmp/uinity-controller-test/final-playmode.log
# Python generator tests (4/4, exit 0)
python3 -m unittest discover -s tests -v
# Clean consumer EditMode (4/4) and earlier PlayMode (9/9)
/Applications/Unity/Hub/Editor/6000.6.5f1/Unity.app/Contents/MacOS/Unity -batchmode -nographics -projectPath /Users/air/Documents/code/groundplay/uinity/evidence/clean-consumer -runTests -testPlatform EditMode -testResults evidence/layout-editmode-results.xml -logFile /Users/air/Documents/code/groundplay/uinity/evidence/layout-consumer-editmode.log
/Applications/Unity/Hub/Editor/6000.6.5f1/Unity.app/Contents/MacOS/Unity -batchmode -nographics -projectPath /Users/air/Documents/code/groundplay/uinity/evidence/clean-consumer -runTests -testPlatform PlayMode -testResults evidence/layout-playmode-results.xml -logFile /Users/air/Documents/code/groundplay/uinity/evidence/layout-consumer-playmode.log
```

## Remaining release gates

1. Obtain explicit human visual approval. Keep the package untagged and unpublished until every mandatory release gate passes and release authorization is given.
