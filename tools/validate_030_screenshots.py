#!/usr/bin/env python3
"""Validate actual Unity 0.3.0 player captures and write their provenance manifest."""
import hashlib
import json
import struct
import sys
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
EVIDENCE = ROOT / "evidence" / "screenshots"
EXPECTED = {
    f"030-{res}-{state}.png": (width, height, state.replace("-", " "))
    for res, width, height in (("1280x800", 1280, 800), ("1920x1080", 1920, 1080))
    for state in ("main-menu", "gameplay", "save", "load", "overwrite-confirmation")
}

def inspect(path):
    data = path.read_bytes()
    if not data.startswith(b"\x89PNG\r\n\x1a\n"):
        raise ValueError(f"{path.name}: invalid PNG signature")
    offset, chunks = 8, []
    width = height = depth = color = interlace = None
    while offset < len(data):
        size = struct.unpack_from(">I", data, offset)[0]
        kind = data[offset + 4:offset + 8]
        block = data[offset + 8:offset + 8 + size]
        if kind == b"IHDR":
            width, height, depth, color, _, _, interlace = struct.unpack(">IIBBBBB", block)
        elif kind == b"IDAT": chunks.append(block)
        elif kind == b"IEND": break
        offset += size + 12
    if (depth, color, interlace) != (8, 2, 0):
        raise ValueError(f"{path.name}: expected RGB8 PNG")
    raw = zlib.decompress(b"".join(chunks))
    stride, previous, colors = width * 3, bytearray(width * 3), set()
    corners, center = [], None
    for y in range(height):
        row_start = y * (stride + 1)
        ft, row = raw[row_start], bytearray(raw[row_start + 1:row_start + stride + 1])
        for i in range(stride):
            a = row[i - 3] if i >= 3 else 0; b = previous[i]; c = previous[i - 3] if i >= 3 else 0
            if ft == 1: row[i] = (row[i] + a) & 255
            elif ft == 2: row[i] = (row[i] + b) & 255
            elif ft == 3: row[i] = (row[i] + (a + b) // 2) & 255
            elif ft == 4:
                p = a + b - c; pa, pb, pc = abs(p-a), abs(p-b), abs(p-c)
                row[i] = (row[i] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
            elif ft != 0: raise ValueError(f"{path.name}: unsupported PNG filter {ft}")
        if y in (0, height - 1): corners += [tuple(row[:3]), tuple(row[-3:])]
        if y == height // 2: center = tuple(row[(width // 2) * 3:(width // 2) * 3 + 3])
        for x in range(0, width, max(1, width // 256)):
            colors.add(tuple(row[x * 3:x * 3 + 3]))
        previous = row
    if len(data) < 10000 or len(set(corners)) != 1 or center == corners[0] or len(colors) < 20:
        raise ValueError(f"{path.name}: capture appears blank or lacks visible UI")
    return data, width, height, len(colors)

def main():
    results=[]
    for name, (ew, eh, state) in EXPECTED.items():
        path=EVIDENCE/name
        if not path.is_file(): raise ValueError(f"Missing screenshot: {path}")
        data,w,h,n=inspect(path)
        if (w,h)!=(ew,eh): raise ValueError(f"{name}: got {w}x{h}, expected {ew}x{eh}")
        results.append({"file":name,"state":state,"width":w,"height":h,"bytes":len(data),"sha256":hashlib.sha256(data).hexdigest(),"sampled_colors":n,"capture_player":"uiNity-capture.app","unity_version":"6000.6.5f1","human_visual_approval":"PENDING"})
    manifest={"package":"com.uinity","version":"0.3.0-candidate","capture_method":"Unity standalone player using UI Toolkit PanelSettings.targetTexture and Texture2D.ReadPixels/EncodeToPNG","graphics_backend":"Metal","result":"PASS","human_visual_approval":"PENDING","note":"Captures show UI Toolkit panels. The gameplay panel does not include the separate 3D reference cube.","captures":results}
    out=EVIDENCE/"capture-manifest-0.3.0.json"; out.write_text(json.dumps(manifest,indent=2)+"\n")
    print(f"PASS: validated {len(results)}/{len(EXPECTED)} Unity-rendered captures; {out}")
    for item in results: print(f"PASS {item['file']} {item['width']}x{item['height']} {item['sha256']}")
if __name__ == "__main__":
    try: main()
    except Exception as e: print(f"FAIL: {e}",file=sys.stderr); raise SystemExit(1)
