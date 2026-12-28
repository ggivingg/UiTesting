#!/usr/bin/env python3
"""Standard-library uiNity art inventory, placeholder and contact sheet tool."""
import argparse
import hashlib
import html
import json
import os
import struct
import zlib
from pathlib import Path

VERSION = "0.8.0-candidate.3"
SUPPORTED_SCALING = {"cover", "contain", "stretch", "tile", "nine-slice"}
PALETTE = [(38, 54, 76), (92, 52, 63), (44, 91, 86), (99, 75, 42), (65, 59, 104), (34, 91, 113)]
FONT = {
    "U": (5, "10001/10001/10001/10001/01110"), "I": (3, "111/010/010/010/111"), "-": (3, "000/000/111/000/000"),
    "0": (5, "01110/10001/10011/10101/11001/10001/01110"), "1": (5, "00100/01100/00100/00100/00100/00100/01110"),
    "2": (5, "01110/10001/00001/00010/00100/01000/11111"), "3": (5, "11110/00001/00001/01110/00001/00001/11110"),
    "4": (5, "00010/00110/01010/10010/11111/00010/00010"), "5": (5, "11111/10000/10000/11110/00001/00001/11110"),
    "6": (5, "01110/10000/10000/11110/10001/10001/01110"), "7": (5, "11111/00001/00010/00100/01000/01000/01000"),
    "8": (5, "01110/10001/10001/01110/10001/10001/01110"), "9": (5, "01110/10001/10001/01111/00001/00001/01110"),
    "A": (5, "01110/10001/10001/11111/10001/10001/10001"), "B": (5, "11110/10001/10001/11110/10001/10001/11110"),
    "C": (5, "01111/10000/10000/10000/10000/10000/01111"), "D": (5, "11110/10001/10001/10001/10001/10001/11110"),
    "E": (5, "11111/10000/10000/11110/10000/10000/11111"), "F": (5, "11111/10000/10000/11110/10000/10000/10000"),
    "G": (5, "01111/10000/10000/10111/10001/10001/01111"), "H": (5, "10001/10001/10001/11111/10001/10001/10001"),
    "J": (5, "00111/00010/00010/00010/10010/10010/01100"), "K": (5, "10001/10010/10100/11000/10100/10010/10001"),
    "L": (5, "10000/10000/10000/10000/10000/10000/11111"), "M": (5, "10001/11011/10101/10101/10001/10001/10001"),
    "N": (5, "10001/11001/10101/10011/10001/10001/10001"), "O": (5, "01110/10001/10001/10001/10001/10001/01110"),
    "P": (5, "11110/10001/10001/11110/10000/10000/10000"), "Q": (5, "01110/10001/10001/10001/10101/10010/01101"),
    "R": (5, "11110/10001/10001/11110/10100/10010/10001"), "S": (5, "01111/10000/10000/01110/00001/00001/11110"),
    "T": (5, "11111/00100/00100/00100/00100/00100/00100"), "V": (5, "10001/10001/10001/10001/10001/01010/00100"),
    "W": (5, "10001/10001/10001/10101/10101/10101/01010"), "X": (5, "10001/10001/01010/00100/01010/10001/10001"),
    "Y": (5, "10001/10001/01010/00100/00100/00100/00100"), "Z": (5, "11111/00001/00010/00100/01000/10000/11111")
}


def read_manifest(path):
    data = json.loads(Path(path).read_text(encoding="utf-8"))
    if data.get("$schema") != "uinity-art-manifest@1.0.0":
        raise ValueError("Expected $schema uinity-art-manifest@1.0.0")
    return data


def diagnostics(manifest, root):
    errors, ids, keys = [], set(), set()
    for a in manifest.get("assets", []):
        label = a.get("id", "<missing id>")
        if label in ids: errors.append(f"{label}: duplicate asset ID; assign a unique stable ID.")
        ids.add(label)
        if a.get("key") in keys: errors.append(f"{label}: duplicate semantic key '{a.get('key')}'.")
        keys.add(a.get("key"))
        for variant in a.get("variants", []):
            variant_id, variant_key = variant.get("id"), variant.get("key")
            if not variant_id or variant_id in ids: errors.append(f"{label}: variant ID '{variant_id}' is missing or duplicated; assign a unique stable variant ID.")
            if not variant_key or variant_key in keys: errors.append(f"{label}: variant key '{variant_key}' is missing or duplicated; assign a unique semantic key.")
            ids.add(variant_id)
            keys.add(variant_key)
        size = a.get("source_size", [])
        if len(size) != 2 or any(not isinstance(v, int) or v <= 0 for v in size): errors.append(f"{label}: source_size must contain two positive integers.")
        if a.get("scaling") not in SUPPORTED_SCALING: errors.append(f"{label}: unsupported scaling '{a.get('scaling')}'.")
        if a.get("scaling") == "nine-slice":
            inset = a.get("nine_slice", [])
            if len(inset) != 4 or any(not isinstance(v, int) or v < 0 for v in inset) or len(size) == 2 and (inset[0] + inset[1] >= size[0] or inset[2] + inset[3] >= size[1]):
                errors.append(f"{label}: invalid nine_slice insets; set left, right, top and bottom smaller than the source image.")
        for filename in filenames(a):
            target = root / filename
            if not target.exists() and a.get("required") == "required": errors.append(f"{label}: missing required file {filename}; run generate or provide a replacement.")
            elif target.exists():
                try:
                    w, h, fmt, alpha = inspect_png(target)
                    if fmt != a.get("format", "png").lower(): errors.append(f"{label}: expected {a.get('format')} format at {filename}.")
                    if size and (w, h) != tuple(size): errors.append(f"{label}: {filename} is {w}x{h}; expected {size[0]}x{size[1]}.")
                    if a.get("alpha") == "required" and not alpha: errors.append(f"{label}: {filename} has no alpha channel; export transparency.")
                    if a.get("alpha") == "opaque" and alpha: errors.append(f"{label}: {filename} has an alpha channel; export an opaque image.")
                except (ValueError, OSError) as exc: errors.append(f"{label}: invalid image {filename}: {exc}")
    for a in manifest.get("assets", []):
        seen, cur = set(), a
        while cur.get("alias"):
            if cur["key"] in seen:
                errors.append(f"{a['id']}: cyclic alias reference; remove one alias edge.")
                break
            seen.add(cur["key"])
            nxt = next((x for x in manifest["assets"] if x.get("key") == cur["alias"]), None)
            if nxt is None:
                errors.append(f"{a['id']}: broken alias '{cur['alias']}'; point to a registered semantic key.")
                break
            cur = nxt
    return errors


def filenames(asset):
    if asset.get("variants"):
        return [v["filename"] for v in asset["variants"]]
    return asset.get("filenames", [asset["filename"]])


def variant_for(asset, filename):
    return next((v for v in asset.get("variants", []) if v.get("filename") == filename), None)


def inspect_png(path):
    raw = Path(path).read_bytes()
    if raw[:8] != b"\x89PNG\r\n\x1a\n": raise ValueError("not a PNG")
    pos, alpha, width, height, color = 8, False, 0, 0, 2
    while pos < len(raw):
        length = struct.unpack(">I", raw[pos:pos+4])[0]
        kind = raw[pos+4:pos+8]
        body = raw[pos+8:pos+8+length]
        if kind == b"IHDR":
            width, height, depth, color, comp, filt, interlace = struct.unpack(">IIBBBBB", body)
            if depth != 8 or interlace != 0: raise ValueError("only 8-bit non-interlaced PNG is supported")
        if kind == b"tRNS" or kind == b"IHDR" and color in (4, 6): alpha = True
        pos += length + 12
        if kind == b"IEND": break
    return width, height, "png", alpha


def chunk(kind, body):
    return struct.pack(">I", len(body)) + kind + body + struct.pack(">I", zlib.crc32(kind + body) & 0xffffffff)


def make_png(path, w, h, transparent, seed, label):
    base = PALETTE[seed % len(PALETTE)]
    # A compact 2-color checkerboard makes the generated placeholder visibly
    # distinct while allowing large recommended source dimensions to compress.
    alt = tuple(min(255, c + 24) for c in base)
    alpha = 0 if transparent else 255
    channels = 4 if transparent else 3
    scale = max(1, min(w, h) // 160)
    rows = [FONT.get(char, FONT["-"])[1].split("/") for char in label.upper()]
    widths = [FONT.get(char, FONT["-"])[0] for char in label.upper()]
    text_width = (sum(widths) + len(widths) - 1) * scale
    left, top = (w - text_width) // 2, (h - 7 * scale) // 2
    compressor = zlib.compressobj(9)
    compressed = bytearray()
    for y in range(h):
        row = bytearray([0])
        for x in range(w):
            color = alt if ((x // 32 + y // 32 + seed) % 2) else base
            a = 255 if not transparent else (0 if x < 8 or x >= w-8 else 235)
            tx, ty = x - left, y - top
            cursor = 0
            ink = False
            if 0 <= ty < 7 * scale and 0 <= tx < text_width:
                for glyph, glyph_width in zip(rows, widths):
                    glyph_area = (glyph_width + 1) * scale
                    if tx < glyph_area:
                        gx, gy = tx // scale, ty // scale
                        ink = gy < len(glyph) and gx < glyph_width and glyph[gy][gx] == "1"
                        break
                    tx -= glyph_area
            # dark backing keeps the asset ID readable over every checker color
            if left - 3 * scale <= x < left + text_width + 3 * scale and top - 2 * scale <= y < top + 7 * scale + 2 * scale:
                color, a = (8, 12, 18), 255
            if ink: color, a = (255, 224, 132), 255
            row.extend(color)
            if transparent: row.append(a)
        compressed.extend(compressor.compress(row))
    compressed.extend(compressor.flush())
    color_type = 6 if transparent else 2
    data = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, color_type, 0, 0, 0)) + chunk(b"IDAT", bytes(compressed)) + chunk(b"IEND", b"")
    Path(path).parent.mkdir(parents=True, exist_ok=True)
    Path(path).write_bytes(data)


def generate(manifest, root):
    for index, asset in enumerate(manifest["assets"]):
        # Alias artwork resolves to its source; it does not duplicate image files.
        if asset.get("alias"): continue
        w, h = asset["source_size"]
        transparent = asset.get("alpha") != "opaque"
        for filename in filenames(asset):
            target = root / filename
            variant = variant_for(asset, filename)
            identity = {"id": variant.get("id"), "key": variant.get("key")} if variant else {"id": asset["id"], "key": asset["key"]}
            expected_hash = hashlib.sha256((json.dumps(asset, sort_keys=True) + VERSION + filename).encode()).hexdigest()
            marker = target.parent / (target.name + ".uinity-art.json")
            if target.exists() and marker.exists():
                try:
                    ownership = json.loads(marker.read_text())
                    if ownership.get("status") == "replaced": continue
                    current_hash = hashlib.sha256(target.read_bytes()).hexdigest()
                    if ownership.get("status") == "placeholder" and ownership.get("input_hash") == expected_hash and ownership.get("output_hash") == current_hash: continue
                    # A changed image without matching ownership metadata may be a user edit.
                    if ownership.get("output_hash") != current_hash: continue
                except (ValueError, OSError):
                    continue
            make_png(target, w, h, transparent, index + len(filename), identity["id"])
            output_hash = hashlib.sha256(target.read_bytes()).hexdigest()
            (target.parent / (target.name + ".uinity-art.sha256")).write_text(output_hash + "\n")
            metadata = {"generator": VERSION, "asset_id": identity["id"], "semantic_key": identity["key"], "input_hash": expected_hash, "output_hash": output_hash, "status": "placeholder", "art_mode": asset.get("art_mode", manifest.get("default_art_mode", "illustrated")), "filtering": asset.get("filtering", "bilinear"), "alpha": asset.get("alpha", "optional"), "nine_slice": asset.get("nine_slice", [])}
            (target.parent / (target.name + ".uinity-art.json")).write_text(json.dumps(metadata, indent=2) + "\n")


def resolved_path(asset, manifest, root):
    current, visited = asset, set()
    while current.get("alias") and current["key"] not in visited:
        visited.add(current["key"])
        current = next((a for a in manifest["assets"] if a.get("key") == current["alias"]), current)
        if current is asset: break
    return root / filenames(current)[0]


def build_reports(manifest, root, report, sheet):
    cards, inventory = [], []
    for asset in manifest["assets"]:
        f = filenames(asset)[0]
        p = resolved_path(asset, manifest, root)
        status = "missing" if not p.exists() else "placeholder"
        # Marker JSON explicitly records provenance; never infer replacement from its presence.
        marker = p.parent / (p.name + ".uinity-art.json")
        if marker.exists():
            try:
                marker_status = json.loads(marker.read_text()).get("status")
                if marker_status in {"placeholder", "replaced", "missing", "invalid"}:
                    status = marker_status
                else:
                    status = "invalid"
            except ValueError: status = "invalid"
        if p.exists():
            try:
                actual = inspect_png(p)
                if actual[:2] != tuple(asset["source_size"]): status = "invalid"
            except (ValueError, OSError): status = "invalid"
        variant_rows = []
        for variant in asset.get("variants", []):
            vp = root / variant["filename"]
            vm = vp.parent / (vp.name + ".uinity-art.json")
            vstatus = "missing" if not vp.exists() else "placeholder"
            if vm.exists():
                try:
                    marker_status = json.loads(vm.read_text()).get("status")
                    if marker_status in {"placeholder", "replaced", "missing", "invalid"}:
                        vstatus = marker_status
                    else:
                        vstatus = "invalid"
                except ValueError: vstatus = "invalid"
            variant_rows.append({"id":variant["id"],"key":variant["key"],"name":variant["name"],"filename":variant["filename"],"status":vstatus,"replacement_path":str(vp)})
        row = {"id":asset["id"],"key":asset["key"],"name":asset["name"],"description":asset["description"],"filename":f,"source_size":asset["source_size"],"target_size":asset["target_size"],"classification":asset["required"],"status":status,"replacement_path":str(p),"screens":asset["screens"],"category":asset["category"],"variants":variant_rows}
        inventory.append(row)
        img = f'<img src="{html.escape(os.path.relpath(p, Path(sheet).parent))}" alt="{html.escape(asset["id"] + " " + asset["name"])}">' if p.exists() else '<div class="missing">Missing preview</div>'
        variant_previews = []
        for variant in asset.get("variants", []):
            vp = root / variant["filename"]
            vimg = f'<img src="{html.escape(os.path.relpath(vp, Path(sheet).parent))}" alt="{html.escape(variant["id"] + " " + variant["name"])}">' if vp.exists() else '<div class="missing">Missing preview</div>'
            variant_previews.append(f'<div><div class="preview">{vimg}<b>{html.escape(variant["id"])}</b></div><code>{html.escape(variant["key"])}</code> · {html.escape(variant["name"])}</div>')
        cards.append(f'<article data-category="{html.escape(asset["category"])}"><div class="preview">{img}<b>{html.escape(asset["id"])}</b></div><h2>{html.escape(asset["name"])}</h2><code>{html.escape(f)}</code><p>{asset["source_size"][0]}×{asset["source_size"][1]} → {html.escape(asset["target_size"])}</p><p>{html.escape(asset["required"])} · {status}</p><p>{html.escape(", ".join(asset["screens"]))}</p>{"".join(variant_previews)}<small>{html.escape(asset["description"])}</small></article>')
    Path(report).parent.mkdir(parents=True, exist_ok=True)
    Path(report).write_text(json.dumps({"schema":"uinity-art-inventory@1.0.0","assets":inventory,"validation_errors":diagnostics(manifest,root)},indent=2)+"\n")
    categories = sorted({a["category"] for a in manifest["assets"]})
    options = ''.join(f'<option value="{html.escape(c)}">{html.escape(c)}</option>' for c in categories)
    Path(sheet).parent.mkdir(parents=True, exist_ok=True)
    Path(sheet).write_text('<!doctype html><html><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>uiNity UI Art Inventory</title><style>body{font:15px system-ui;background:#101722;color:#edf2f7;margin:2rem}header{position:sticky;top:0;background:#101722;padding:1rem}main{display:grid;grid-template-columns:repeat(auto-fill,minmax(250px,1fr));gap:1rem}article{background:#202b3a;padding:1rem;border-radius:10px;overflow-wrap:anywhere}.preview{height:160px;background:#080c12;display:grid;place-items:center;position:relative}.preview img{max-width:100%;max-height:100%;object-fit:contain;image-rendering:pixelated}.preview b{position:absolute;bottom:6px;left:8px;background:#000b;padding:3px 7px}code{color:#a8d5ff}small{color:#b8c3d1}.missing{color:#f99}</style><header><h1>uiNity UI Art Inventory</h1><label>Group <select id="filter"><option value="all">All</option>'+options+'</select></label></header><main>'+''.join(cards)+'</main><script>document.querySelector("#filter").onchange=e=>document.querySelectorAll("article").forEach(c=>c.hidden=e.target.value!=="all"&&c.dataset.category!==e.target.value)</script></html>\n')


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--manifest", default=str(Path(__file__).parent / "art/ui-art-manifest.json"))
    ap.add_argument("--assets", default="Assets/UiNityArt")
    ap.add_argument("--report", default="art/asset-inventory.json")
    ap.add_argument("--contact-sheet", default="art/contact-sheet.html")
    ap.add_argument("--validate", action="store_true")
    ap.add_argument("--generate", action="store_true")
    ap.add_argument("--reports", action="store_true")
    args = ap.parse_args()
    manifest = read_manifest(args.manifest)
    root = Path(args.assets)
    if args.generate: generate(manifest, root)
    if args.reports or args.validate: build_reports(manifest, root, args.report, args.contact_sheet)
    errors = diagnostics(manifest, root)
    if errors:
        print("\n".join(errors)); return 1
    print(f"uiNity art manifest: {len(manifest['assets'])} assets; validation passed")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
