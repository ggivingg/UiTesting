# uiNity 0.2.0 human playtest record

## uiNity 0.4.0 Gameplay HUD — Human approval

- Reviewer: User (account identity; name not provided)
- Date: 2026-11-04
- Scope: Gameplay HUD candidate baseline
- Result: **APPROVED — works as a baseline.** User reported: “it all works as a baseline” and explicitly approved 0.4.0.
- Automated evidence: Unity 6000.6.5f1 reference EditMode 4/4 and PlayMode 26/26; isolated clean-consumer EditMode 4/4 and PlayMode 26/26; Python 18/18; desktop build succeeded with 0 errors / 0 warnings.
- Screenshots: Unity-rendered HUD screenshots at 1280×800 and 1920×1080 are in `evidence/screenshots/040-*gameplay-hud.png`.
- Known limits: The user approved baseline behavior. Physical controller and Steam Deck verification remain deferred until 1.0. No separate detailed physical-input or save-across-relaunch report was provided.
- Decision: Approved for the 0.4.0 release candidate and `v0.4.0` tag. This approval does not authorize package publication.

## HUMAN APPROVAL RECORDED — KEYBOARD FLOW

The user reports that the slice works with keyboard and approves the keyboard-tested experience. Physical controller and Steam Deck checks are deferred until 1.0 by user decision. No 0.2.0 tag or publication was created.

## uiNity 0.3.0 — Save/Load Keyboard Navigation Accepted

### Reviewer result

- Reviewer: User (name not provided)
- Date: 2026-11-04
- Device / input: Desktop playtest app; keyboard
- Scope: Save Game and Load Game focus order
- Result: **APPROVED — PASS**. User reports the keyboard navigation now works as expected.
- Expected sequence verified by automated tests: Down: Slot 1 → Slot 2 → Slot 3 → Back → Slot 1. Up at Slot 1 does not wrap; Up from any later item moves back one.

The 0.2.0 keyboard approval does not substitute for this 0.3.0 review; this entry records the user's explicit 0.3.0 keyboard-navigation approval. Broader Save/Load review for pointer slot selection and persistence across application relaunch has not been separately recorded. Controller and Steam Deck testing remain deferred until 1.0 at the user's request.

- Candidate app: `evidence/playtest/interactive/20261104-143815/uiNity Playtest.app`
- Package archive: `/private/tmp/uinity-030-package/com.uinity-0.3.0.tgz`
- Play guide: [`examples/main-menu/PLAYTEST.md`](../../examples/main-menu/PLAYTEST.md)
- Unity screenshots: [`evidence/screenshots/capture-manifest-0.3.0.json`](../screenshots/capture-manifest-0.3.0.json)
- Candidate status: **PARTIAL** pending the broader Save/Load review items above; no 0.3.0 tag or publication.

## uiNity 0.3.0 — Pointer Save/Load review

- Status: **NOT VERIFIED**
- Scope: Pointer selection of save slots; confirmation display and confirm action; cancellation preserving the existing save; Back from Save and Load to Pause.
- App: `/Users/air/Documents/code/groundplay/uinity/evidence/playtest/interactive/20261104-143815/uiNity Playtest.app`
- Steps and expected results: [`examples/main-menu/PLAYTEST.md`](../../examples/main-menu/PLAYTEST.md), “Focused pointer interaction check”.
- Result: Awaiting user playtest.
- Notes: None recorded yet.

## uiNity 0.3.0 — Persistence across application relaunch

- Status: **NOT VERIFIED**
- Scope: Save a distinctive reference-cube position to Slot 3, fully quit the player, relaunch the same app, load Slot 3 and confirm the cube returns to its saved position.
- App and exact relaunch command: [`examples/main-menu/PLAYTEST.md`](../../examples/main-menu/PLAYTEST.md), “Manual persistence across application relaunch”.
- Save path on macOS: `~/Library/Application Support/DefaultCompany/main-menu/uiNityReference/saves/slot-3.json`.
- Result: Awaiting user playtest.
- Notes: None recorded yet. The user should record whether Slot 3 required overwrite confirmation.

## uiNity 0.3.0 — Overwrite dialog keyboard focus containment

- Status: **NOT VERIFIED**
- Scope: While overwrite confirmation is open, Up/Down/Tab must keep focus between Overwrite Save and Cancel; the background Save screen must not receive focus. Cancel restores focus to the selected slot without changing saved data. Confirm completes the overwrite and closes the dialog.
- App: `/Users/air/Documents/code/groundplay/uinity/evidence/playtest/interactive/20261104-143815/uiNity Playtest.app`
- Steps and expected results: [`examples/main-menu/PLAYTEST.md`](../../examples/main-menu/PLAYTEST.md), “Overwrite dialog keyboard focus check”.
- Automated result: **PASS** — focused PlayMode test and full reference/consumer suites pass.
- Manual result: Awaiting user playtest.
- Notes: None recorded yet.

- Application: `/private/tmp/uinity-020-playtest/uiNity-0.2.0.app`
- Package candidate: `/private/tmp/uinity-020-playtest/com.uinity-0.2.0-candidate.tgz`
- Unity: `6000.6.5f1`
- Automated input coverage: virtual keyboard, virtual gamepad and virtual mouse in PlayMode tests (14/14 pass in reference and consumer), including gameplay movement stopping during pause and resuming with prior time scale restored.
- Hardware review: user has no controller. Physical controller and Steam Deck playtests are deferred until 1.0. Physical pointer behavior was not specifically reported as tested.
- Screenshots: see [0.2.0 capture manifest](../screenshots/capture-manifest-0.2.0.json). Captures are Unity UI Toolkit panel RenderTexture readbacks; gameplay screenshots show the gameplay UI surface/instructions, not the 3D cube behind the UI panel.

Automated virtual keyboard, gamepad and mouse tests passed. The user manually confirmed keyboard behavior; other physical-device behavior remains unverified as noted above.

### Reviewer result

- Reviewer: User (name not provided)
- Date: 2026-11-04
- Device / OS: Desktop; details not provided
- Pointer and controller used: Keyboard tested; no controller available; physical pointer result not reported
- Resolutions tested: Not specified
- Issues or notes: User reports all keyboard interactions work
- Decision: APPROVED for keyboard-tested flow; physical controller and Steam Deck checks deferred to 1.0

## uiNity 0.2.0 — Human Approval

Date: 2026-11-04
Version: 0.2.0
Decision: APPROVED

The interactive Pause/Resume vertical slice has been reviewed
and accepted for release.

Automated Unity validation, clean-consumer installation,
generator determinism, and desktop build verification passed.

Known limitations:
- Physical Steam Deck testing remains unverified.
- Physical controller testing remains unverified.

Release authorization:
- Approved for Git commit, GitHub publication, and v0.2.0 tagging.

## uiNity 0.3.0 — Final Release Approval

Date: 2026-11-04
Version: 0.3.0
Decision: APPROVED

Human verification:
- Save/Load keyboard navigation: PASS
- Physical mouse/pointer interaction: PASS
- Save persistence across application relaunch: PASS

Known limitations:
- Physical controller verification deferred until 1.0.
- Physical Steam Deck verification deferred until 1.0.

Final decision:
Approved for release as com.uinity 0.3.0.
Authorized for Git commit, GitHub publication, and v0.3.0 tagging.

## uiNity 0.4.0 — Final Release Approval

Date: 2026-11-04
Version: 0.4.0
Decision: APPROVED

Human verification:
- Gameplay HUD interaction: PASS
- Health, energy, counters and objectives: PASS
- Pause/Resume: PASS
- Save/Load persistence: PASS
- Visual review: PASS

Known limitations:
- Physical controller verification deferred until 1.0.
- Physical Steam Deck verification deferred until 1.0.

Release authorization:
Approved for Git commit, GitHub publication and v0.4.0 tagging.
