# uiNity

Unity UI Toolkit generation from declarative configuration. `com.uinity` 0.6.0 adds reusable audio preferences on the 0.5.0 Settings Foundation: Master, Music, and SFX volume, Master Mute, preview, Apply/Cancel, defaults, and persistence. The reference application routes actual music and effects through a configurable Unity AudioMixer.

## Repository status

This repository is the standalone uiNity project. The reference project is `examples/main-menu`; the reusable UPM package is `Packages/com.uinity`. See [the release plan](docs/release-plan.md) for current scope and verification requirements.

## Playtest the generated UI

Run `python3 -m unittest discover -s tests` for generator and package-integrity checks. Unity EditMode/PlayMode suites and logs are recorded under `evidence/playtest/`.

To build and open the reference application, run `python3 tools/playtest_ui.py --interactive`. The 0.6.0 playtest checklist, candidate application, test logs, and screenshots are recorded under `evidence/playtest/` and `evidence/screenshots/`. See [`evidence/review-0.6.0.md`](evidence/review-0.6.0.md) for human approval and [`docs/release-plan.md`](docs/release-plan.md) for release status.

Install the UPM package with `https://github.com/groundplayGG/uinity.git#v0.6.0`. See [`docs/release-plan.md`](docs/release-plan.md) for milestone history and [`docs/unity-editor-troubleshooting.md`](docs/unity-editor-troubleshooting.md) for Unity licensing diagnostics.
