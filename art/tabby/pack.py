"""Pack the transparent Blender renders and projected paw contacts into WPF resources."""

import json
import sys
from pathlib import Path
from PIL import Image, ImageOps
from settle import register

source, target = map(Path, sys.argv[1:])
manifest = json.loads((source / "clips.json").read_text())
manifest["runNeck"] = json.loads((source / "run-neck.json").read_text())
count = sum(length for _, length in manifest["clips"].values())
width, height, columns = 272, 244, 20
sheet = Image.new("RGBA", (columns * width, (count + columns - 1) // columns * height))
sleep = Image.open(Path(__file__).with_name("rest-poses.png")).convert("RGBA")
# Round RGB to the nearest multiple of eight while preserving the full alpha channel.
rgb = [min(255, ((value + 4) // 8) * 8) for value in range(256)]
color_table = rgb * 3 + list(range(256))
for clip, (start, length) in manifest["clips"].items():
    if clip == "Settle":
        poses = [
            ImageOps.mirror(Image.open(source / f"Settle-{i:02}.png").convert("RGBA"))
            for i in range(length)
        ]
        settling = register(poses, sleep.crop((2 * width, 0, 3 * width, height)))
    for i in range(length):
        if clip == "Rest":
            frame = sleep.crop((i * width, 0, (i + 1) * width, height))
        elif clip == "Settle":
            frame = settling[i]
        else:
            frame = ImageOps.mirror(
                Image.open(source / f"{clip}-{i:02}.png").convert("RGBA")
            )
        assert frame.size == (width, height)
        box = frame.getchannel("A").getbbox()
        assert (
            box and box[0] > 0 and box[1] > 0 and box[2] < width and box[3] < height
        ), (clip, i, box)
        slot = start + i
        sheet.paste(
            frame.point(color_table), (slot % columns * width, slot // columns * height)
        )
sheet.save(target / "tabby-motion.png", optimize=True)
(target / "tabby-motion.json").write_text(
    json.dumps(manifest, indent=2) + "\n", encoding="utf8"
)
