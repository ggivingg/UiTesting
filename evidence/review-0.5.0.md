# uiNity 0.5.0 human release approval

**Decision: APPROVED**  
**Date:** 2026-11-04  
**Release:** `com.uinity` 0.5.0 Settings Foundation

The user confirmed: “point works keyboard works - all is approved”. This records successful physical pointer and keyboard playtesting and explicit approval of the 0.5.0 release.

## Release evidence reviewed

- Unity Editor: `6000.6.5f1`.
- Reference tests: EditMode 13/13; PlayMode 28/28.
- Isolated clean-consumer tests: EditMode 13/13; PlayMode 28/28.
- Python, generator, package integrity: 19/19; deterministic generation verified.
- Unity UI Toolkit screenshots: 21/21 validated at 1280×800 and 1920×1080.
- macOS player built and opened: `evidence/playtest/interactive/20261104-220638/uiNity Playtest.app`.
- Final validation summary: `evidence/playtest/20261104-220259-summary.json`.
- Screenshot manifest: `evidence/screenshots/capture-manifest.json`.
- Candidate report: `evidence/playtest/20261104-0.5.0-candidate.md`.
- Reproducible package archive: `/private/tmp/com.uinity-0.5.0.tgz`; SHA-256 is recorded in `evidence/playtest/20261104-0.5.0-package.sha256`.

The screenshot harness captures Unity UI Toolkit panels; the gameplay panel uses a fixture status label. The standalone application and runtime tests provide the gameplay behavior evidence. Physical Steam Deck and controller testing were not claimed.

## Release action

The user authorized release after reviewing the desktop application and confirming physical pointer and keyboard operation. The release commit, `v0.5.0` tag, and package publication are authorized.
