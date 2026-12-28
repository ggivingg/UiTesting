# uiNity 0.8.0 human release approval

**Decision: APPROVED**

**Date:** 2026-11-06

**Release:** `com.uinity` 0.8.0 UI Art Manifest & Placeholder Generation

The user reviewed the generated placeholders and reference app, approved both, and confirmed: “i ran those checks and they work.” This confirms the physical keyboard/pointer loop, Audio and Display Settings, Save/Load, and sample art replacement checks described in the playtest checklist.

## Evidence reviewed

- Unity Editor: 6000.6.5f1.
- Python generator and package tests: 28/28.
- Reference EditMode: 32/32; PlayMode: 33/33.
- Isolated clean-consumer EditMode: 32/32; PlayMode: 33/33.
- Manifest validation: 30 assets; deterministic placeholder generation and offline contact sheet.
- Unity-rendered screenshots: 46 images at 1280×800 and 1920×1080; image validation passed.
- Reference application: `evidence/playtest/interactive/20261106-105405/uiNity Playtest.app` (local build; excluded from Git).
- Full test summary: `evidence/playtest/20261106-111917-summary.json`.
- Screenshot set: `evidence/art/screenshots/20261106-104746/`.
- Contact sheet and inventory: `evidence/art/contact-sheet.html`, `evidence/art/asset-inventory.json`.
- Package archive SHA-256: `e65e733439818d92ff57f57c834ad9ff97c86ffd98cdb420ec0cb024ea75bce1`.

The user approved the release. The 0.8.0 source commit and immutable `v0.8.0` tag are authorized. Do not include the compiled application bundle in Git. External publication is a separate action.
