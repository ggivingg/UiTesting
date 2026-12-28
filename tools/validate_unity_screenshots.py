#!/usr/bin/env python3
"""Validate the seven Unity UI Toolkit screenshot artifacts and write capture metadata."""

import hashlib
import json
import struct
import sys
import zlib
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
EVIDENCE = Path(sys.argv[1]).resolve() if len(sys.argv) > 1 else ROOT / "evidence" / "screenshots"
EXPECTED = {
    "steam-deck-main-menu.png": (1280, 800, "main menu"),
    "desktop-1080p-main-menu.png": (1920, 1080, "main menu"),
    "desktop-1440p-main-menu.png": (2560, 1440, "main menu"),
    "desktop-16x10-main-menu.png": (1920, 1200, "main menu"),
    "steam-deck-focused-start.png": (1280, 800, "main menu, Start focused"),
    "steam-deck-settings.png": (1280, 800, "Settings"),
    "steam-deck-gameplay.png": (1280, 800, "simulated gameplay"),
    "040-1280x800-gameplay-hud.png": (1280, 800, "live Gameplay HUD"),
    "040-1920x1080-gameplay-hud.png": (1920, 1080, "live Gameplay HUD"),
    "050-1280x800-settings-main.png": (1280, 800, "Settings from Main Menu"),
    "050-1920x1080-settings-main.png": (1920, 1080, "Settings from Main Menu"),
    "050-1280x800-settings-pause.png": (1280, 800, "Settings from Pause"),
    "050-1920x1080-settings-pause.png": (1920, 1080, "Settings from Pause"),
    "050-1280x800-settings-pending.png": (1280, 800, "staged unsaved settings"),
    "050-1920x1080-settings-pending.png": (1920, 1080, "staged unsaved settings"),
    "050-1280x800-settings-defaults.png": (1280, 800, "staged default values"),
    "050-1920x1080-settings-defaults.png": (1920, 1080, "staged default values"),
    "050-1280x800-settings-applied.png": (1280, 800, "applied settings"),
    "050-1920x1080-settings-applied.png": (1920, 1080, "applied settings"),
    "050-1280x800-gameplay-settings.png": (1280, 800, "gameplay settings demonstration"),
    "050-1920x1080-gameplay-settings.png": (1920, 1080, "gameplay settings demonstration"),
    "060-1280x800-audio-settings.png": (1280, 800, "Audio Settings"),
    "060-1920x1080-audio-settings.png": (1920, 1080, "Audio Settings"),
    "060-1280x800-audio-pending.png": (1280, 800, "pending Audio Settings changes"),
    "060-1920x1080-audio-pending.png": (1920, 1080, "pending Audio Settings changes"),
    "060-1280x800-audio-muted.png": (1280, 800, "Master Mute enabled with pending changes"),
    "060-1920x1080-audio-muted.png": (1920, 1080, "Master Mute enabled with pending changes"),
    "070-1280x800-display-settings.png": (1280, 800, "Display Settings controls"),
    "070-1920x1080-display-settings.png": (1920, 1080, "Display Settings controls"),
    "070-1280x800-display-resolution.png": (1280, 800, "focused Resolution dropdown"),
    "070-1920x1080-display-resolution.png": (1920, 1080, "focused Resolution dropdown"),
    "070-1280x800-display-mode.png": (1280, 800, "focused Display Mode dropdown"),
    "070-1920x1080-display-mode.png": (1920, 1080, "focused Display Mode dropdown"),
    "070-1280x800-display-pending.png": (1280, 800, "staged Display changes"),
    "070-1920x1080-display-pending.png": (1920, 1080, "staged Display changes"),
    "070-1280x800-display-confirmation.png": (1280, 800, "fake-adapter 15-second confirmation dialog"),
    "070-1920x1080-display-confirmation.png": (1920, 1080, "fake-adapter 15-second confirmation dialog"),
    "070-1280x800-gameplay-hud.png": (1280, 800, "HUD after a non-disruptive display preference apply"),
    "070-1920x1080-gameplay-hud.png": (1920, 1080, "HUD after a non-disruptive display preference apply"),
}


def read_rgb_png(path):
    data = path.read_bytes()
    if not data.startswith(b"\x89PNG\r\n\x1a\n"):
        raise ValueError(f"{path.name}: bad PNG signature")
    offset = 8
    chunks = []
    width = height = bit_depth = color_type = interlace = None
    while offset < len(data):
        length = struct.unpack_from(">I", data, offset)[0]
        kind = data[offset + 4 : offset + 8]
        block = data[offset + 8 : offset + 8 + length]
        if kind == b"IHDR":
            width, height, bit_depth, color_type, _, _, interlace = struct.unpack(">IIBBBBB", block)
        elif kind == b"IDAT":
            chunks.append(block)
        elif kind == b"IEND":
            break
        offset += 12 + length
    if bit_depth != 8 or color_type != 2 or interlace != 0:
        raise ValueError(f"{path.name}: expected non-interlaced 8-bit RGB PNG")
    raw = zlib.decompress(b"".join(chunks))
    stride = width * 3
    prior = bytearray(stride)
    corners = []
    center = None
    sampled_colors = set()
    for y in range(height):
        start = y * (stride + 1)
        filter_type = raw[start]
        row = bytearray(raw[start + 1 : start + 1 + stride])
        for i in range(stride):
            left = row[i - 3] if i >= 3 else 0
            above = prior[i]
            upper_left = prior[i - 3] if i >= 3 else 0
            if filter_type == 1:
                row[i] = (row[i] + left) & 255
            elif filter_type == 2:
                row[i] = (row[i] + above) & 255
            elif filter_type == 3:
                row[i] = (row[i] + ((left + above) // 2)) & 255
            elif filter_type == 4:
                p = left + above - upper_left
                pa, pb, pc = abs(p - left), abs(p - above), abs(p - upper_left)
                predictor = left if pa <= pb and pa <= pc else above if pb <= pc else upper_left
                row[i] = (row[i] + predictor) & 255
            elif filter_type != 0:
                raise ValueError(f"{path.name}: unsupported PNG filter {filter_type}")
        if y in (0, height - 1):
            corners.extend((tuple(row[:3]), tuple(row[-3:])))
        if y == height // 2:
            x = width // 2 * 3
            center = tuple(row[x : x + 3])
        for x in range(0, width, max(1, width // 256)):
            i = x * 3
            sampled_colors.add(tuple(row[i : i + 3]))
        prior = row
    return data, width, height, corners, center, len(sampled_colors)


def main():
    results = []
    for filename, (expected_width, expected_height, state) in EXPECTED.items():
        path = EVIDENCE / filename
        if not path.is_file():
            raise ValueError(f"Missing screenshot: {path}")
        data, width, height, corners, center, color_count = read_rgb_png(path)
        if (width, height) != (expected_width, expected_height):
            raise ValueError(f"{filename}: got {width}x{height}, expected {expected_width}x{expected_height}")
        hud_capture = state in {"live Gameplay HUD", "gameplay settings demonstration"} or state.startswith("HUD after a ")
        if (len(data) < 10_000
                or (center == corners[0] and not hud_capture) or color_count < 20):
            raise ValueError(f"{filename}: image is blank or lacks visible content")
        results.append({
            "file": filename,
            "state": state,
            "width": width,
            "height": height,
            "aspect_ratio": f"{width}:{height}",
            "bytes": len(data),
            "sha256": hashlib.sha256(data).hexdigest(),
            "sampled_colors": color_count,
            "nonblank": True,
            "corner_background_consistent": len(set(corners)) == 1,
        })
    manifest = {
        "unity_version": "6000.6.5f1",
        "capture_method": "Unity standalone player; UI Toolkit PanelSettings.targetTexture RenderTexture; Texture2D.ReadPixels/EncodeToPNG",
        "graphics_backend": "Metal",
        "human_visual_approval": "PENDING",
        "result": "PASS",
        "captures": results,
    }
    output = EVIDENCE / "capture-manifest.json"
    output.write_text(json.dumps(manifest, indent=2) + "\n")
    print(f"Validated {len(results)}/{len(EXPECTED)} Unity-rendered PNGs; manifest: {output}")
    for item in results:
        print(f"PASS {item['file']} {item['width']}x{item['height']} state={item['state']} colors={item['sampled_colors']} sha256={item['sha256']}")


if __name__ == "__main__":
    try:
        main()
    except Exception as error:
        print(f"FAIL: {error}", file=sys.stderr)
        raise SystemExit(1)
