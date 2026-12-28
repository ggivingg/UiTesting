# uiNity — Agent Instructions

## Mission
uiNity is a standalone, Unity-specific system that automatically generates complete, working game user interfaces from declarative configuration. It uses Unity UI Toolkit (UXML, USS, C#) and publishes reusable, versioned Unity Package Manager (UPM) packages.

The project is independent of Groundplay's game production pipeline and its DSL Registry. Do not introduce dependencies on that pipeline or abstractions for Unreal, Godot, web rendering, or other engines.

## Non-negotiable development rule: working vertical slices
Every development stage MUST end in an installable, versioned UPM package demonstrating a working, cumulative slice of the final product. A stage is not complete if it produces only architecture, schemas, tests, mockups, or screenshots.

Each slice MUST:
1. Accept a checked-in declarative UI configuration.
2. Generate or configure actual Unity UI Toolkit artifacts without manual UI assembly.
3. Demonstrate functioning behavior in a Unity reference project.
4. Preserve previously released functionality and compatibility, or document and version intentional breaking changes.
5. Pass editor, runtime, and clean-install acceptance tests.
6. Produce reviewable screenshots, logs, and reproducible evidence.
7. Publish an immutable, correctly versioned UPM package only after all release gates pass.

Keep unfinished work on development branches or unreleased commits. Never label an unverified slice complete.

## Technical direction
- Unity only; UI Toolkit is the primary runtime UI system.
- UXML defines structure; USS defines visual styling; C# implements behavior.
- Use Unity UI Builder for human editing and inspection; do not build a competing visual editor without an explicit decision.
- Prefer tested, reusable runtime implementations and screen templates over generating fresh C# for every game.
- Generate screens, styles, configuration assets, bindings, and adapters as needed.
- Support direct UXML/USS customization; regeneration must not silently overwrite user-authored changes.
- Prefer the smallest implementation that delivers the next working slice. Avoid speculative frameworks.
- Pin and document the supported Unity Editor version and package dependencies; do not assume an unverified Unity API exists.

## Product boundaries
uiNity owns UI generation, presentation, navigation, reusable widgets, themes, settings UI, input focus, UI-specific persistence, validation, preview, and package distribution.

Games own gameplay state and logic, inventory contents, save data, audio playback, progression, and other domain behavior. Expose typed C# interfaces/events for integration. The reference application may use mock adapters, but the generated UI must clearly distinguish mock behavior from production game integration.

The shipped UI must run locally and offline. No network service may be required at game runtime.

## Deployment and packaging
The first implementation is a native Unity Editor automation workflow and CLI. Design clear boundaries so an optional future containerized orchestration service can submit jobs to a native Unity worker. Do not require containers or a running service for early slices, and do not assume Unity Editor graphics workflows run reliably inside containers.

Deliver the runtime/editor tooling as a valid UPM package with the stable package identifier `com.uinity`, correct `package.json` metadata, assembly definitions where appropriate, samples, tests, and dependency declarations. Version the package with SemVer and Git tags. Verify installation in a fresh Unity project, not just the development reference project.

## Initial release roadmap (proposed, not completed)
- **0.1.0 — Main menu:** config-driven generation of a styled main menu with Start, Settings, and Quit; actual functioning actions or explicit demo adapters; mouse and keyboard navigation; clean-project package installation.
- **0.2.0 — Pause/navigation:** pause/resume, screen stack, back navigation, transitions.
- **0.3.0 — Settings:** music/SFX controls, volume sliders, persistence, reset defaults; real integration contract for audio.
- **0.4.0 — Input:** gamepad navigation, focus behavior, input prompts, rebinding using Unity Input System where supported.
- **0.5.0 — Design system:** reusable themes, typography, palettes, spacing, and components; demonstrate two distinct generated styles.
- **0.6.0 — Lifecycle:** splash, credits, save/load presentation, game over, victory; adapters for game-owned actions.
- **0.7.0 — Gameplay UI:** HUD, dialogue, notifications, inventory, data binding against mock gameplay models.
- **0.8.0 — Visual validation:** screenshot automation, layout/resolution checks, navigation tests, reproducible review reports.
- **0.9.0 — Integration:** robust regeneration, installation, upgrades, and two-project verification.
- **1.0.0 — Complete generator:** cohesive end-to-end game UI from one configuration, validated and packaged.

Roadmap numbering is a plan, not evidence of completion. Add necessary validation incrementally from 0.1.0 rather than deferring testing until 0.8.0.

## Agent workflow
1. Read this file, the current release plan, open GitHub Issue, relevant code, and prior release evidence before changing anything.
2. Identify the smallest user-visible, runnable slice that advances the current milestone.
3. State scope, acceptance criteria, dependencies, and expected package artifact before implementation.
4. Implement end-to-end: configuration -> generation -> Unity compilation -> runtime interaction -> validation -> package.
5. Run focused tests first, then the release acceptance suite. Capture exact commands, Unity version, exit codes, and evidence locations.
6. Verify the generated package in a clean consumer project.
7. Report PASS, PARTIAL, or FAIL. Never infer PASS from a screenshot or successful compilation alone.
8. Release/tag only after the required gates pass and the authorized release action is approved.

Do not silently change the active release scope, supported Unity version, package identifier, public contracts, or architecture. Propose changes with rationale and migration impact.

## Quality and safety gates
- Generated UXML/USS must parse and render in the pinned Unity version.
- C# must compile without errors; tests must execute against the generated output.
- Standard screens must have working navigation, visible focus, appropriate keyboard/mouse support, and no dead-end flows.
- Verify settings persistence across restart when applicable.
- Check representative resolutions and aspect ratios; report clipping, overflow, or missing assets.
- Use deterministic generation where practical; record inputs, tool versions, seeds if applicable, and output hashes.
- Re-running generation on unchanged inputs should not cause needless rewrites or duplicate artifacts.
- Never delete or overwrite manually edited assets without explicit authorization or a documented merge strategy.
- Do not claim game-owned behavior is implemented merely because a mock adapter simulates it.
- Do not publish packages with failing mandatory tests or missing evidence.

## Git and GitHub conventions
Use GitHub Issues for scoped work and milestones for planned package releases. Keep commits focused and descriptive; link issue numbers. Maintain changelogs and release notes. Use immutable version tags and preserve historical packages and acceptance evidence. Do not force-push shared branches, delete evidence, or publish a release without authorization.

## Definition of done for every stage
A stage is DONE only when a user can take its versioned UPM package, install it in a clean supported Unity project, run the generated example, interact with its advertised features, and reproduce the acceptance tests from documented commands. Otherwise state what is missing and leave the stage unreleased.

## Reporting format
For each completed work session, report:
- **Status:** PASS / PARTIAL / FAIL
- **Milestone and package version**
- **Working example:** what the user can actually do
- **Changes:** key files/contracts
- **Validation:** commands, counts, exit codes, Unity version
- **Package:** path, version, installation result
- **Evidence:** screenshots/logs/reports
- **Limitations and next action**

Prefer executable proof over architectural claims. uiNity succeeds by shipping one complete, working piece of the final puzzle at a time.
