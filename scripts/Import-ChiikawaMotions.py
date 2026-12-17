"""Convert the pinned Chiikawa Dots Pets atlases to Companion's local frames."""

import argparse
import json
from pathlib import Path
import shutil
import subprocess

from PIL import Image


REVISION = "bb96582f525fbdf88a236b4703433ae92bfd5888"
ROWS = {
    "idle": (0, 6),
    "running-right": (1, 8),
    "running-left": (2, 8),
    "waving": (3, 4),
    "jumping": (4, 5),
    "failed": (5, 8),
    "waiting": (6, 6),
    "running": (7, 6),
    "review": (8, 6),
    "look": (9, 16),
}
FRAME_WIDTH = 192
FRAME_HEIGHT = 208


def convert(source: Path, output: Path) -> None:
    revision = subprocess.check_output(
        ["git", "-C", str(source), "rev-parse", "HEAD"], text=True
    ).strip()
    if revision != REVISION:
        raise ValueError(f"Expected the pinned source revision {REVISION}")
    cast = json.loads((source / "promo" / "cast.json").read_text(encoding="utf-8"))["cast"]
    folders = {folder.name for folder in (source / "pets").iterdir() if folder.is_dir()}
    if len(cast) != 11 or {pet["id"] for pet in cast} != folders:
        raise ValueError("The pinned cast and sprite directories do not match")

    output.mkdir()
    for pet in cast:
        character_dir = source / "pets" / pet["id"]
        target = output / pet["id"]
        target.mkdir()
        shutil.copyfile(character_dir / "pet.json", target / "pet.json")
        timings = pet["holdsMs"]
        if set(timings) != set(ROWS) - {"look"}:
            raise ValueError(f"Unexpected motion manifest for {pet['id']}")
        # Look frames are static poses selected by direction, not a timed loop.
        with Image.open(character_dir / "spritesheet.png") as sprite:
            if sprite.size != (8 * FRAME_WIDTH, 11 * FRAME_HEIGHT):
                raise ValueError(f"Unexpected sprite dimensions for {pet['id']}")
            atlas = sprite.convert("RGBA")
            for motion, (row, frame_count) in ROWS.items():
                file_motion = "happy" if motion == "waving" else motion
                if motion != "look" and (
                    len(timings[motion]) != frame_count
                    or any(type(ms) is not int or not 10 <= ms <= 5000 for ms in timings[motion])
                ):
                    raise ValueError(f"Unexpected timing for {pet['id']}/{motion}")
                for index in range(frame_count):
                    x = index % 8 * FRAME_WIDTH
                    y = (row + index // 8) * FRAME_HEIGHT
                    frame = atlas.crop((x, y, x + FRAME_WIDTH, y + FRAME_HEIGHT))
                    if not frame.getbbox():
                        raise ValueError(f"Empty frame for {pet['id']}/{motion}/{index}")
                    frame.save(target / f"{file_motion}-{index}.png", optimize=True)
        (target / "motions.json").write_text(
            json.dumps(timings, indent=2) + "\n", encoding="utf-8"
        )


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("source", type=Path)
    cli.add_argument("output", type=Path)
    args = cli.parse_args()
    convert(args.source, args.output)
