"""Convert an authorized local Codex pet folder to the PNG frames used by this app."""
import argparse
import json
from pathlib import Path
import re
import shutil

from PIL import Image

ROWS = [('idle', 0, 6), ('happy', 3, 4), ('failed', 5, 8), ('waiting', 6, 6)]
CELL_WIDTH, CELL_HEIGHT = 192, 208


def convert(pet_dir, output):
    manifest = pet_dir / "pet.json"
    pet = json.loads(manifest.read_text(encoding="utf-8-sig"))
    pet_id = pet.get("id")
    if not isinstance(pet_id, str) or not re.fullmatch(r"[a-z0-9][a-z0-9_-]{0,47}", pet_id):
        raise ValueError("Invalid pet ID")
    image_file = pet.get("spritesheetPath", "spritesheet.webp")
    if not isinstance(image_file, str) or Path(image_file).name != image_file:
        raise ValueError("Spritesheet must be in the pet folder")
    source = pet_dir / image_file
    if source.is_symlink() or source.stat().st_size > 20 * 1024 * 1024:
        raise ValueError("Expected a local spritesheet under 20 MiB")
    with Image.open(source, formats=["PNG", "WEBP"]) as image:
        if image.size not in {(1536, 1872), (1536, 2288)}:
            raise ValueError("Expected a 192 × 208 Codex sprite cell")
        atlas = image.convert("RGBA")
    files = {}
    for name, row, count in ROWS:
        for index in range(count):
            left = index * CELL_WIDTH
            top = row * CELL_HEIGHT
            frame = atlas.crop((left, top, left + CELL_WIDTH, top + CELL_HEIGHT))
            if frame.getbbox() is None:
                break
            files[f"{name}-{index}.png"] = canvas(frame)
    if "idle-0.png" not in files:
        raise ValueError("Missing visible idle frame")
    directory = output / pet_id
    directory.mkdir(parents=True)
    shutil.copyfile(manifest, directory / "pet.json")
    for name, frame in files.items():
        frame.save(directory / name, optimize=True)


def canvas(frame):
    return frame


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("pet_directory", type=Path)
    parser.add_argument("output_root", type=Path)
    args = parser.parse_args()
    convert(args.pet_directory, args.output_root)
