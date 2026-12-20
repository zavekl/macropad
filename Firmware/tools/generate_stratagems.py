"""Build the offline M'PAD stratagem catalogue from the Helldivers Wiki data API.

Run from the repository root with Pillow available:
    python Firmware/tools/generate_stratagems.py
The upstream data and artwork are CC BY-NC-SA 4.0. See docs/interface-tactile.md.
"""
import argparse
import binascii
from concurrent.futures import ThreadPoolExecutor
from hashlib import sha256
from io import BytesIO
import json
from pathlib import Path
import unicodedata
from urllib.parse import urlparse
import subprocess

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
BASE = "https://helldivers-api.dionatha.com.br"
CACHE = ROOT / "build" / "stratagem-source"
SIZE = 32
DIRECTIONS = {"up": 0, "down": 1, "left": 2, "right": 3}
CATEGORIES = {
    "support_weapon": 1, "backpack": 2, "vehicle": 3, "eagle": 4,
    "orbital": 5, "sentry": 6, "emplacement": 7, "mission": 8,
}
NAMES = {
    "Reinforce": "Renfort", "Resupply": "Ravitaillement",
    "Eagle Airstrike": "Frappe Eagle", "Orbital Precision Strike": "Frappe de precision",
    "Eagle Rearm": "Rearmement Eagle", "SEAF Artillery": "Artillerie SEAF",
    "Hellbomb": "Bombe infernale", "SoS Beacon": "Balise SOS",
}


def read_url(path):
    parsed = urlparse(path)
    if parsed.scheme or parsed.netloc or not path.startswith("/"):
        raise ValueError(f"Chemin API invalide : {path}")
    return subprocess.run(
        ["curl", "-fLsS", "--retry", "2", "--max-time", "25", BASE + path],
        check=True, stdout=subprocess.PIPE,
    ).stdout


def prepare(entry):
    slug = entry["id"]
    key = binascii.crc_hqx(slug.encode(), 0xFFFF)
    code = sum(DIRECTIONS[direction] << (2 * i) for i, direction in enumerate(entry["code"]))
    mission = entry["availability"] != "loadout"
    category = CATEGORIES["mission" if mission else entry["kind"]]
    # Keep tile positions compatible with the original SD atlas.
    atlas_group = 4 if mission else {"offensive": 2, "defensive": 3}.get(entry["permitType"], 1)
    name = NAMES.get(entry["name"], entry["name"]).replace("’", "'")
    name = unicodedata.normalize("NFKD", name).encode("ascii", "ignore").decode()
    url = entry["image"]["url"]
    if not url.startswith("/images/v1/stratagems/"):
        raise ValueError(url)
    cached = CACHE / Path(url).name
    if not cached.exists():
        cached.write_bytes(read_url(url))
    with Image.open(BytesIO(cached.read_bytes())) as art:
        art = art.convert("RGBA")
        art.thumbnail((SIZE, SIZE), Image.Resampling.LANCZOS)
        canvas = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 255))
        canvas.alpha_composite(art, ((SIZE - art.width) // 2, (SIZE - art.height) // 2))
        indexed = canvas.convert("RGB").quantize(16, dither=Image.Dither.NONE)
    palette = indexed.getpalette()
    colors = bytearray()
    for i in range(0, 48, 3):
        r, g, b = palette[i:i+3]
        colors.extend((((r & 248) << 8) | ((g & 252) << 3) | (b >> 3)).to_bytes(2, "little"))
    px = indexed.tobytes()
    pixels = bytes((px[i] << 4) | px[i+1] for i in range(0, len(px), 2))
    return key, code, len(entry["code"]), category, atlas_group, name, bytes(colors) + pixels


def main():
    CACHE.mkdir(parents=True, exist_ok=True)
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, help="Local copy of the API JSON")
    args = parser.parse_args()
    data = json.loads(args.source.read_bytes() if args.source else read_url("/v1/stratagems.json"))
    entries = [item for item in data["data"] if not item["upcoming"]
               and item["availability"] != "unavailable" and item["code"]]
    if any(len(item["code"]) > 9 for item in entries):
        raise ValueError("Le firmware accepte au plus neuf directions par stratagème.")
    with ThreadPoolExecutor(max_workers=8) as pool:
        items = sorted(pool.map(prepare, entries), key=lambda entry: (entry[4], entry[5].casefold()))
    if len({item[0] for item in items}) != len(items) or any(not item[0] for item in items):
        raise ValueError("Collision d’identifiant pour le catalogue.")
    source = data["meta"]["dataVersion"]
    header = [
        "#pragma once", "#include <Arduino.h>",
        f"// Generated from The Helldivers Wiki / Helldivers Data API ({source}).",
        "// CC BY-NC-SA 4.0. See docs/interface-tactile.md for source and attribution.",
        "namespace MpadStratagemCatalog {",
        "  struct Item { uint16_t id; uint32_t code; uint8_t length, category; const char* name; };",
        "  constexpr Item items[]={",
    ]
    for key, code, length, category, _, name, _ in items:
        header.append(f"    {{0x{key:04X},0x{code:X},{length},{category},{json.dumps(name)}}},")
    atlas = b"".join(item[-1] for item in items)
    signature = sha256(atlas).digest()[:8]
    atlas_path = ROOT / "Firmware/sdcard/ui/stratagems.rgb"
    atlas_path.write_bytes(signature + atlas)
    header.extend(["  };", f"  constexpr uint8_t size={SIZE};",
                   "  constexpr size_t tileBytes=32+size*size/2;",
                   "  constexpr uint8_t signature[]={"+",".join(f"0x{v:02X}" for v in signature)+"};",
                   "}", ""])
    (ROOT / "Firmware/MPAD/MpadStratagemCatalog.h").write_text("\n".join(header), encoding="utf-8")
    cs = ["// Generated by Firmware/tools/generate_stratagems.py.", "namespace MPAD;", "",
          "static class HelldiverCatalog", "{",
          "    public static (uint Code, byte Length) Get(ushort id) => id switch", "    {"]
    for key, code, length, *_ in sorted(items):
        cs.append(f"        0x{key:04X} => (0x{code:X}u, (byte){length}),")
    cs.extend(["        _ => (0u, (byte)0)", "    };", "}", ""])
    (ROOT / "Windows/HelldiverCatalog.g.cs").write_text("\n".join(cs), encoding="utf-8")
    print(f"{len(items)} stratagèmes, {len(items) * len(items[0][-1])} octets d’icônes, source {source}.")


if __name__ == "__main__":
    main()
