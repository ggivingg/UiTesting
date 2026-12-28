# uiNity UI Art Manifest

The package includes `Editor/art/ui-art-manifest.json`, using `uinity-art-manifest@1.0.0`. Stable IDs (`UI-001`…`UI-030`) and semantic keys are the integration contract. Multi-state variants also have their own IDs and semantic keys (for example, `UI-013-ON`, `toggle.on`). Change descriptions and dimensions freely; keep IDs and keys stable after consumers depend on them.

## New game workflow

1. Copy the manifest into the project (for example `art/ui-art-manifest.json`).
2. Run `python3 Packages/com.uinity/Editor/uinity_art.py --manifest art/ui-art-manifest.json --assets Assets/UiNityArt --generate --reports` from the project root. It creates deterministic PNG placeholders, `art/asset-inventory.json`, and a local `art/contact-sheet.html`.
3. Open the contact sheet directly in a browser. Select assets by ID/key, then replace the matching filename in `Assets/UiNityArt`.
4. To preserve replacements during generation, put a sibling `<filename>.uinity-art.json` marker with `{"status":"replaced","source":"game asset"}`. The generator never overwrites a file with an ownership marker. Placeholder ownership sidecars are generated automatically.
5. Re-run with `--reports --validate`. Diagnostics identify the ID, current dimensions/format and corrective action. A replacement with wrong dimensions is reported `invalid`.
6. In Unity, create an Art Catalog (`Assets > Create > uiNity > Art Catalog`). Add semantic keys and assign game-specific, shared, and default textures. `UiArtCatalog.Resolve` applies game-specific, shared, then placeholder priority; `Bind` assigns a resolved texture to any UI Toolkit `VisualElement` background. Call `ValidateRequired` during project validation for required keys.

The Python utility uses only the standard library. Placeholders are reproducible with generator version `0.8.0-candidate.3`; each PNG includes its stable asset or variant ID. Unchanged owned output is left byte-identical. Generated PNGs use the declared source dimensions. Optional aliases resolve to the referenced key in the manifest and do not create duplicate image files. Source size is a recommendation for final artwork. The reference profiles are Steam Deck 1280×800 and desktop 1920×1080; `cover` preserves aspect ratio and crops, while `contain` preserves aspect ratio and letterboxes. Do not stretch a 16:10 illustration into 16:9.

## Artwork settings

`filtering` is `bilinear` for illustrated assets and `point` for pixel art. Set `art_mode` to `pixel` per asset or `default_art_mode` for the game. Point filtering is applied by the consuming game's texture importer; the manifest tool does not modify unrelated textures. `nine_slice` lists explicit left, right, top, bottom border pixels in source coordinates. All insets must be non-negative and smaller than the image bounds. `variants` lists each state and its filename explicitly.

## CLI

```sh
python3 Packages/com.uinity/Editor/uinity_art.py --generate --reports
python3 Packages/com.uinity/Editor/uinity_art.py --validate
```

The defaults write artwork to `Assets/UiNityArt`, inventory to `art/asset-inventory.json`, and the offline contact sheet to `art/contact-sheet.html`. Pass `--manifest`, `--assets`, `--report`, or `--contact-sheet` to override those paths. No runtime network service is used.

The Unity Editor `GenerateFromCommandLine` workflow generates both the configured screens and the art inventory/placeholders. The reference controller binds manifest keys to its existing menu, pause, settings, save/load, confirmation, and HUD elements at runtime, so game artwork replacement does not require changes to generated UXML/USS. The included cube reference project exposes a `Sample Art` toggle to compare placeholder and replacement backgrounds.
