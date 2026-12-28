import importlib.util
import json
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MODULE = ROOT / "Packages/com.uinity/Editor/uinity_art.py"
spec = importlib.util.spec_from_file_location("uinity_art", MODULE)
art = importlib.util.module_from_spec(spec)
spec.loader.exec_module(art)


class UiArtTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.manifest = art.read_manifest(ROOT / "Packages/com.uinity/Editor/art/ui-art-manifest.json")

    def test_registry_has_30_unique_stable_ids_and_keys(self):
        assets = self.manifest["assets"]
        self.assertEqual(30, len(assets))
        self.assertEqual(30, len({a["id"] for a in assets}))
        self.assertEqual(30, len({a["key"] for a in assets}))
        self.assertEqual([f"UI-{i:03d}" for i in range(1, 31)], [a["id"] for a in assets])
        variants = [v for a in assets for v in a.get("variants", [])]
        self.assertTrue(variants)
        self.assertEqual(len(variants), len({v["id"] for v in variants}))
        self.assertEqual(len(variants), len({v["key"] for v in variants}))

    def test_manifest_rules_and_aliases_validate(self):
        with tempfile.TemporaryDirectory() as directory:
            errors = art.diagnostics(self.manifest, Path(directory))
            self.assertEqual(sum(a["required"] == "required" for a in self.manifest["assets"]), len(errors))
            self.assertTrue(all("missing required file" in error for error in errors))
        self.assertEqual([1280, 800], [self.manifest["profile"]["width"], self.manifest["profile"]["height"]])
        self.assertEqual([1920, 1080], [self.manifest["profile"]["desktop_width"], self.manifest["profile"]["desktop_height"]])

    def test_placeholder_png_is_deterministic_and_preserves_alpha(self):
        with tempfile.TemporaryDirectory() as directory:
            first, second = Path(directory) / "one.png", Path(directory) / "two.png"
            art.make_png(first, 64, 32, True, 2, "UI-001")
            art.make_png(second, 64, 32, True, 2, "UI-001")
            self.assertEqual(first.read_bytes(), second.read_bytes())
            self.assertEqual((64, 32, "png", True), art.inspect_png(first))

    def test_generation_is_idempotent_and_does_not_overwrite_replacement(self):
        manifest = json.loads(json.dumps(self.manifest))
        manifest["assets"] = [dict(manifest["assets"][1], source_size=[48, 32])]
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            art.generate(manifest, root)
            image = root / manifest["assets"][0]["filename"]
            before = image.read_bytes()
            art.generate(manifest, root)
            self.assertEqual(before, image.read_bytes())
            image.write_bytes(b"replacement bytes")
            image.with_name(image.name + ".uinity-art.json").write_text('{"status":"replaced"}')
            art.generate(manifest, root)
            self.assertEqual(b"replacement bytes", image.read_bytes())

    def test_report_and_offline_contact_sheet_include_all_assets(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            manifest = json.loads(json.dumps(self.manifest))
            manifest["assets"] = [dict(a, source_size=[24, 24]) for a in manifest["assets"]]
            art.generate(manifest, root / "images")
            art.build_reports(manifest, root / "images", root / "inventory.json", root / "sheet.html")
            report = json.loads((root / "inventory.json").read_text())
            sheet = (root / "sheet.html").read_text()
            self.assertEqual(30, len(report["assets"]))
            self.assertTrue(all(asset["status"] == "placeholder" for asset in report["assets"]))
            self.assertEqual("UI-025-A", next(a for a in report["assets"] if a["id"] == "UI-025")["variants"][0]["id"])
            self.assertIn("UI-030", sheet)
            self.assertIn("<select", sheet)

    def test_invalid_dimensions_format_and_alias_cycle_are_diagnosed(self):
        manifest = json.loads(json.dumps(self.manifest))
        manifest["assets"] = [dict(manifest["assets"][0])]
        manifest["assets"][0]["source_size"] = [0, 800]
        manifest["assets"][0]["scaling"] = "mystery"
        manifest["assets"][0]["alias"] = "main_menu.background"
        with tempfile.TemporaryDirectory() as directory:
            errors = art.diagnostics(manifest, Path(directory))
        self.assertTrue(any("positive integers" in error for error in errors))
        self.assertTrue(any("unsupported scaling" in error for error in errors))
        self.assertTrue(any("cyclic alias" in error for error in errors))

    def test_replacement_provenance_is_reflected_in_inventory(self):
        manifest = json.loads(json.dumps(self.manifest))
        manifest["assets"] = [dict(manifest["assets"][1], source_size=[24, 24])]
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            art.generate(manifest, root)
            image = root / manifest["assets"][0]["filename"]
            image.with_name(image.name + ".uinity-art.json").write_text('{"status":"replaced","source":"sample artwork"}')
            art.build_reports(manifest, root, root / "inventory.json", root / "sheet.html")
            inventory = json.loads((root / "inventory.json").read_text())
            self.assertEqual("replaced", inventory["assets"][0]["status"])


if __name__ == "__main__":
    unittest.main()
