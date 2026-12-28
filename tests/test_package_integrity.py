import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
PACKAGE = ROOT / "Packages" / "com.uinity"
SAMPLE = PACKAGE / "Samples~" / "MainMenu"


class PackageIntegrity(unittest.TestCase):
    def test_versioned_package_and_demonstration_sample_are_self_contained(self):
        metadata = json.loads((PACKAGE / "package.json").read_text())
        self.assertEqual(metadata["name"], "com.uinity")
        self.assertEqual(metadata["version"], "0.8.0")
        self.assertEqual(metadata["unity"], "6000.6")

        config = json.loads((SAMPLE / "ui.json").read_text())
        self.assertEqual(config["save_load"], {"enabled": True, "slots": 3})
        required = {
            "README.md", "ui.json", "MainMenu.uxml", "PauseMenu.uxml",
            "SaveGame.uxml", "LoadGame.uxml", "SaveSlot.uxml",
            "OverwriteConfirmation.uxml", "main-menu.uss", "pause-menu.uss",
            "save-load.uss", "generation-manifest.json", "ReferenceActions.cs",
            "ReferenceGameplay.cs", "ReferenceSaveAdapter.cs", "GameplayHud.uxml",
            "gameplay-hud.uss", "gameplay-hud-config.json", "ReferenceSettingsAdapter.cs",
        }
        self.assertTrue(required.issubset({path.name for path in SAMPLE.iterdir()}))
        self.assertTrue((SAMPLE / "Generated/Settings.uxml").is_file())
        self.assertTrue((SAMPLE / "Generated/settings.uss").is_file())
        self.assertTrue((SAMPLE / "Generated/audio-settings-config.json").is_file())
        self.assertTrue((SAMPLE / "Generated/display-settings-config.json").is_file())
        self.assertTrue((PACKAGE / "Runtime/DisplaySettings.cs").is_file())
        self.assertTrue((SAMPLE / "ui.json").read_text().find('"display_settings"') >= 0)
        for asset in ("ReferenceAudio.mixer", "ReferenceLoop.wav", "Interaction.wav", "Collectible.wav"):
            self.assertTrue((SAMPLE / "Audio" / asset).is_file(), f"Reference audio asset is missing: {asset}")
        self.assertTrue((PACKAGE / "Runtime/AudioSettings.cs").is_file())
        self.assertTrue((PACKAGE / "Runtime" / "IGameSaveAdapter.cs").is_file())
        self.assertTrue((PACKAGE / "Runtime" / "GameplayHudState.cs").is_file())
        self.assertTrue((PACKAGE / "Runtime" / "SettingsFoundation.cs").is_file())
        self.assertTrue((PACKAGE / "Runtime" / "SettingsScreenPresenter.cs").is_file())
        self.assertTrue((PACKAGE / "Runtime" / "UiArtCatalog.cs").is_file())
        self.assertTrue((PACKAGE / "Editor/art/ui-art-manifest.json").is_file())
        self.assertTrue((SAMPLE / "Art/main-menu-background.png").is_file())

        package_text = "\n".join(
            path.read_text(errors="ignore")
            for path in PACKAGE.rglob("*")
            if path.is_file() and path.suffix in {".json", ".md", ".cs", ".uxml", ".uss"}
        )
        self.assertNotIn("/Users/", package_text)
        self.assertNotIn("/private/tmp/", package_text)
        self.assertNotIn("file:../", package_text)


if __name__ == "__main__":
    unittest.main()
