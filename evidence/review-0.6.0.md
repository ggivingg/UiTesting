# uiNity 0.6.0 human release approval

**Decision: APPROVED**  
**Date:** 2026-11-05  
**Release:** `com.uinity` 0.6.0 Audio Preferences

The user confirmed that the game loads, the audio sliders and settings work, music and sound effects are audible, and approved the release: “it all works - all approved”.

## Evidence reviewed

- Unity Editor: 6000.6.5f1.
- Reference tests: EditMode 20/20; PlayMode 30/30.
- Isolated clean-consumer tests: EditMode 20/20; PlayMode 30/30.
- Python/generator/package tests: 20/20.
- Unity-rendered screenshots validated at 1280×800 and 1920×1080, including Audio Settings, pending values, and Master Mute.
- macOS playtest application: `evidence/playtest/interactive/20261105-123128/uiNity Playtest.app`.
- Full test summary: `evidence/playtest/20261105-135057-summary.json`.
- Screenshot manifest: `evidence/screenshots/capture-manifest.json`.
- Candidate and test evidence: `evidence/playtest/20261105-0.6.0-candidate-review.md`.
- Candidate package SHA-256: `e3f19879bacc9b44748fc689e9a4aae5acaee9f3568e3ff39a63579cb1aec7b6`.

Steam Deck hardware and physical controller testing were not performed and remain deferred.

The user authorized release after manual audio review. The release commit and `v0.6.0` tag are approved.
