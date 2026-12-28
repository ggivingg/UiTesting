# uiNity clean consumer validation project

This is a separate Unity project. `CandidatePackage` is a physical copy of the unreleased `com.uinity` 0.6.0 candidate, installed through the Package Manager manifest as a local package. Its generated assets are refreshed from the copied package sample configuration. The reference mixer and original audio clips live under `Assets/Audio`. No manifest path points to the uiNity repository, generator source tree, or external production tooling.

Editor: Unity 6000.6.5f1. The 0.6.0 candidate validation used an isolated copy of this project with reference test fixtures and setup code: EditMode 20/20 and PlayMode 30/30. `Assets/Uinity/Generated` contains the current Settings, HUD, and versioned Audio settings config. `Assets/Scenes/MainMenu.unity` is the runnable reference scene populated by `UinityReferenceProjectSetup.CreateReferenceScene`.
