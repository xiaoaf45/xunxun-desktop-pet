"""Pack the transparent Blender renders and projected paw contacts into WPF resources."""

import json
import sys
from pathlib import Path
from PIL import Image, ImageOps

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
    for i in range(length):
        if clip == "Rest":
            frame = sleep.crop((i * width, 0, (i + 1) * width, height))
        else:
            frame = ImageOps.mirror(
                Image.open(source / f"{clip}-{i:02}.png").convert("RGBA")
            )
        if clip in ("LoungeLook", "LoungeGroom"):
            # Only the eyes or mouth can change once all four paws have settled.
            # Both the detail and the backing pose use exactly the same camera.
            regions = (
                ((139, 130, 183, 175), (183, 159, 223, 199))
                if clip == "LoungeLook"
                else ((148, 175, 191, 215),)
            )
            detail = Image.new("RGBA", frame.size)
            for bounds in regions:
                detail.paste(frame.crop(bounds), bounds[:2])
            frame = detail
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
