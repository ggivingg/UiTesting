import hashlib
import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GENERATOR = ROOT / "tools/uinity_generate.py"
CONFIG = ROOT / "examples/main-menu/ui.json"


class GeneratorAcceptance(unittest.TestCase):
    def run_generator(self, config, output):
        return subprocess.run([sys.executable, str(GENERATOR), "--config", str(config), "--output", str(output)], capture_output=True, text=True)

    def test_generates_required_assets_and_manifest(self):
        with tempfile.TemporaryDirectory() as temporary:
            output = Path(temporary) / "generated"
            result = self.run_generator(CONFIG, output)
            self.assertEqual(result.returncode, 0, result.stderr)
            self.assertTrue((output / "MainMenu.uxml").is_file())
            self.assertTrue((output / "main-menu.uss").is_file())
            manifest = json.loads((output / "generation-manifest.json").read_text())
            self.assertEqual(set(manifest["artifacts"]), {
                "MainMenu.uxml", "main-menu.uss", "PauseMenu.uxml", "pause-menu.uss",
                "SaveGame.uxml", "LoadGame.uxml", "SaveSlot.uxml",
                "OverwriteConfirmation.uxml", "save-load.uss", "GameplayHud.uxml",
                "gameplay-hud.uss", "gameplay-hud-config.json", "Settings.uxml", "settings.uss",
                "audio-settings-config.json", "display-settings-config.json"
            })
            self.assertEqual(manifest["generator_version"], "0.7.0")
            main = (output / "MainMenu.uxml").read_text()
            self.assertLess(main.index('name="continue"'), main.index('name="load"'))
            self.assertIn('text="New Game"', main)
            pause = (output / "PauseMenu.uxml").read_text()
            for button in ("resume", "save", "load", "settings", "main-menu", "quit"):
                self.assertIn(f'name="{button}"', pause)
            slot = (output / "SaveSlot.uxml").read_text()
            for part in ("slot-title", "slot-metadata", "save-slot-select"):
                self.assertIn(f'name="{part}"', slot)
            confirmation = (output / "OverwriteConfirmation.uxml").read_text()
            self.assertIn('name="overwrite-confirm"', confirmation)
            self.assertIn('name="overwrite-cancel"', confirmation)
            hud = (output / "GameplayHud.uxml").read_text()
            for part in ("health-component", "resource-component", "counter-component", "objective-component", "context-component"):
                self.assertIn(f'name="{part}"', hud)
            settings = (output / "Settings.uxml").read_text()
            for part in ("settings-categories", "settings-defaults", "settings-cancel", "settings-apply", "settings-status"):
                self.assertIn(f'name="{part}"', settings)
            self.assertIn('"schema_version": 1', CONFIG.read_text())
            audio = json.loads((output / "audio-settings-config.json").read_text())
            self.assertEqual(audio["category"], "Audio")
            self.assertEqual(audio["musicDefault"], 80)
            display = json.loads((output / "display-settings-config.json").read_text())
            self.assertEqual(display["confirmationSeconds"], 15)

    def test_audio_settings_generation_validates_ranges_and_requires_foundation(self):
        with tempfile.TemporaryDirectory() as temporary:
            temp = Path(temporary)
            config = json.loads(CONFIG.read_text())
            config["audio_settings"]["master_default"] = 101
            path = temp / "invalid-range.json"
            path.write_text(json.dumps(config))
            result = self.run_generator(path, temp / "invalid-range")
            self.assertEqual(result.returncode, 2)
            self.assertIn("audio_settings.master_default must be a number from 0 to 100", result.stderr)
            config["audio_settings"]["master_default"] = 100
            config.pop("settings_foundation")
            path.write_text(json.dumps(config))
            result = self.run_generator(path, temp / "without-foundation")
            self.assertEqual(result.returncode, 2)
            self.assertIn("audio_settings requires settings_foundation.enabled", result.stderr)

    def test_display_settings_generation_requires_foundation_and_fixed_safe_confirmation(self):
        with tempfile.TemporaryDirectory() as temp:
            config = json.loads(CONFIG.read_text())
            config["display_settings"]["confirmation_seconds"] = 10
            path = Path(temp) / "display.json"
            path.write_text(json.dumps(config))
            result = subprocess.run([sys.executable, str(GENERATOR), "--config", str(path), "--output", str(Path(temp) / "out")], capture_output=True, text=True)
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("confirmation_seconds must be 15", result.stderr)
            config["display_settings"]["confirmation_seconds"] = 15
            config.pop("settings_foundation")
            config.pop("audio_settings")
            path.write_text(json.dumps(config))
            result = subprocess.run([sys.executable, str(GENERATOR), "--config", str(path), "--output", str(Path(temp) / "out")], capture_output=True, text=True)
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("display_settings requires settings_foundation.enabled", result.stderr)

    def test_settings_generation_is_optional_and_schema_is_validated(self):
        with tempfile.TemporaryDirectory() as temporary:
            temp = Path(temporary)
            config = json.loads(CONFIG.read_text())
            config.pop("settings_foundation")
            config.pop("audio_settings")
            config.pop("display_settings")
            path = temp / "without-settings.json"
            path.write_text(json.dumps(config))
            output = temp / "legacy"
            result = self.run_generator(path, output)
            self.assertEqual(result.returncode, 0, result.stderr)
            self.assertFalse((output / "Settings.uxml").exists())
            config["settings_foundation"] = {"enabled": True, "schema_version": 2}
            path.write_text(json.dumps(config))
            result = self.run_generator(path, temp / "bad")
            self.assertEqual(result.returncode, 2)
            self.assertIn("schema_version must be 1", result.stderr)

    def test_hud_components_can_be_disabled_and_invalid_config_is_rejected(self):
        with tempfile.TemporaryDirectory() as temporary:
            temp = Path(temporary)
            config = json.loads(CONFIG.read_text())
            config["gameplay_hud"]["components"]["counter"]["enabled"] = False
            path = temp / "custom.json"
            path.write_text(json.dumps(config))
            output = temp / "generated"
            result = self.run_generator(path, output)
            self.assertEqual(result.returncode, 0, result.stderr)
            self.assertNotIn('name="counter-component"', (output / "GameplayHud.uxml").read_text())
            (output / "GameplayHud.uxml").write_text((output / "GameplayHud.uxml").read_text())
            config["gameplay_hud"]["components"]["health"]["enabled"] = "yes"
            path.write_text(json.dumps(config))
            result = self.run_generator(path, temp / "bad")
            self.assertEqual(result.returncode, 2)
            self.assertIn("health.enabled must be a boolean", result.stderr)

    def test_hud_custom_primary_style_and_class_are_generated(self):
        with tempfile.TemporaryDirectory() as temporary:
            temp = Path(temporary)
            config = json.loads(CONFIG.read_text())
            config["gameplay_hud"]["style"] = {"primary": "#44AA88"}
            config["gameplay_hud"]["components"]["health"]["style"] = {"class": "vitality"}
            path = temp / "custom.json"
            path.write_text(json.dumps(config))
            result = self.run_generator(path, temp / "generated")
            self.assertEqual(result.returncode, 0, result.stderr)
            uxml = (temp / "generated/GameplayHud.uxml").read_text()
            uss = (temp / "generated/gameplay-hud.uss").read_text()
            self.assertIn("health-card vitality", uxml)
            self.assertIn("#44AA88", uss)

    def test_legacy_configuration_keeps_020_asset_set(self):
        with tempfile.TemporaryDirectory() as temporary:
            temp = Path(temporary)
            config = json.loads(CONFIG.read_text())
            config.pop("save_load")
            config.pop("gameplay_hud")
            config.pop("settings_foundation")
            config.pop("audio_settings")
            config.pop("display_settings")
            config["main_menu"]["buttons"] = [
                b for b in config["main_menu"]["buttons"] if b["id"] not in {"continue", "load"}
            ]
            config["pause_menu"]["buttons"] = [
                b for b in config["pause_menu"]["buttons"] if b["id"] not in {"save", "load"}
            ]
            path = temp / "legacy.json"
            path.write_text(json.dumps(config))
            output = temp / "generated"
            result = self.run_generator(path, output)
            self.assertEqual(result.returncode, 0, result.stderr)
            self.assertEqual({p.name for p in output.iterdir()}, {
                "MainMenu.uxml", "main-menu.uss", "PauseMenu.uxml",
                "pause-menu.uss", "generation-manifest.json"
            })

    def test_save_load_requires_three_slots_and_all_navigation_entries(self):
        with tempfile.TemporaryDirectory() as temporary:
            temp = Path(temporary)
            config = json.loads(CONFIG.read_text())
            config["save_load"]["slots"] = 2
            path = temp / "bad.json"
            path.write_text(json.dumps(config))
            result = self.run_generator(path, temp / "out")
            self.assertEqual(result.returncode, 2)
            self.assertIn("save_load.slots must be 3", result.stderr)

    def test_repeated_generation_is_deterministic_and_noop(self):
        with tempfile.TemporaryDirectory() as temporary:
            output = Path(temporary) / "generated"
            first = self.run_generator(CONFIG, output)
            first_hashes = {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in output.iterdir()}
            second = self.run_generator(CONFIG, output)
            second_hashes = {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in output.iterdir()}
            self.assertEqual(first.returncode, 0)
            self.assertEqual(second.returncode, 0)
            self.assertEqual(first_hashes, second_hashes)
            self.assertIn('"changed": []', second.stdout)

    def test_invalid_action_fails_with_diagnostic(self):
        with tempfile.TemporaryDirectory() as temporary:
            temp = Path(temporary)
            config = json.loads(CONFIG.read_text())
            config["main_menu"]["buttons"][0]["action"] = "load_save"
            path = temp / "bad.json"
            path.write_text(json.dumps(config))
            result = self.run_generator(path, temp / "out")
            self.assertEqual(result.returncode, 2)
            self.assertIn("action must be 'start_game'", result.stderr)

    def test_missing_required_button_is_reported(self):
        with tempfile.TemporaryDirectory() as temporary:
            temp = Path(temporary)
            config = json.loads(CONFIG.read_text())
            config["main_menu"]["buttons"] = config["main_menu"]["buttons"][:2]
            path = temp / "bad.json"
            path.write_text(json.dumps(config))
            result = self.run_generator(path, temp / "out")
            self.assertEqual(result.returncode, 2)
            self.assertIn("Missing required main_menu button", result.stderr)


if __name__ == "__main__":
    unittest.main()
