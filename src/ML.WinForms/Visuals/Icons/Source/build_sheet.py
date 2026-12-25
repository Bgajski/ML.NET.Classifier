"""rebuild the Windows Forms Contour icon sheet from the local SVG sources"""

import argparse
import base64
import json
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

from playwright.sync_api import Error as BrowserError, sync_playwright


SOURCE = Path(__file__).resolve().parent
ICONS = SOURCE.parent
SVG_NAMESPACE = "http://www.w3.org/2000/svg"


def load_layout():
    """reject an outdated icon manifest before rendering any files"""
    source = (ICONS / "InterfaceIcons.cs").read_text(encoding="utf-8-sig")
    source = re.sub(r"//[^\n]*|/\*.*?\*/", "", source, flags=re.DOTALL)
    definition = re.search(r"enum\s+IconId\s*\{([^}]*)\}", source)
    if not definition:
        raise ValueError("Cannot find IconId in InterfaceIcons.cs")
    names = [name.strip() for name in definition[1].split(",") if name.strip()]
    mapping = json.loads((SOURCE / "tiles.json").read_text(encoding="utf-8"))
    if not isinstance(mapping, dict) or not names or names != list(mapping):
        raise ValueError("The names and order in tiles.json must match the C# IconId enum")
    if not all(isinstance(value, str) for value in mapping.values()):
        raise ValueError("Each icon in tiles.json needs an SVG filename")
    grid = dict(re.findall(r"const int (Tile|Columns|Rows)\s*=\s*(\d+)", source))
    if len(grid) != 3 or len(set(mapping.values())) != len(mapping):
        raise ValueError("Expected grid dimensions and one unique source file for each icon")
    columns = int(grid["Columns"])
    if int(grid["Tile"]) < 1 or columns < 1 or (len(mapping) + columns - 1) // columns != int(grid["Rows"]):
        raise ValueError("The number of icon rows does not match the C# grid")
    return mapping, int(grid["Tile"]), columns


def load_sources(names, size):
    """make one mask per design for both background variants"""
    ET.register_namespace("", SVG_NAMESPACE)
    folder = SOURCE / "svg"
    files = {f.name for f in folder.glob("*.svg")}
    if set(names) != files:
        raise ValueError(f"{folder} differs from tiles.json: {sorted(files ^ set(names))}")
    sources = []
    for name in names:
        path = folder / name
        svg = ET.parse(path).getroot()
        if svg.tag != f"{{{SVG_NAMESPACE}}}svg" or svg.get("viewBox") != "0 0 24 24":
            raise ValueError(f"{path} must have a 0 0 24 24 SVG viewBox")
        svg.set("width", str(size))
        svg.set("height", str(size))
        for element in svg.iter():
            for key in ("fill", "stroke"):
                color = element.get(key, "none").lower()
                if color == "none":
                    continue
                if color not in ("#0a3156", "#ffffff"):
                    raise ValueError(f"{path} has an unexpected {key} color {color}")
                element.set(key, "#ffffff" if color == "#0a3156" else "#000000")
        sources.append(ET.tostring(svg, encoding="unicode"))
    return sources


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--chromium", help="Use an existing Chromium executable.")
    parser.add_argument("--check", action="store_true", help="Check the Contour sheet without writing.")
    args = parser.parse_args()
    mapping, size, columns = load_layout()
    names = list(mapping.values())
    render = (SOURCE / "render.js").read_text(encoding="utf-8")
    path = ICONS / "Icons.png"
    sources = load_sources(names, size)
    with sync_playwright() as pw:
        browser = pw.chromium.launch(executable_path=args.chromium, args=["--disable-gpu"])
        page = browser.new_page(offline=True, device_scale_factor=1)
        encoded = page.evaluate(render, {
            "names": names, "size": size, "columns": columns, "sources": sources,
            "existing": base64.b64encode(path.read_bytes()).decode() if args.check else None
        })
        browser.close()

    if not encoded:
        raise ValueError("The Contour source differs from the checked-in sheet. Rebuild Icons.png.")
    if not args.check:
        path.write_bytes(base64.b64decode(encoded))
    print(f"{'Verified' if args.check else 'Built'} {path.relative_to(ICONS.parent)} ({len(names)} designs)")


if __name__ == "__main__":
    try:
        main()
    except (ValueError, BrowserError, ET.ParseError, OSError) as exc:
        sys.exit(f"Icon build failed: {exc}")
