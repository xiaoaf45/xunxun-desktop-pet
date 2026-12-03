"""Pack the transparent Blender renders and projected paw contacts into WPF resources."""

import json
import sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageOps
from curl_art import CurlArt
from curl_keys import PLAYBACK_POSES

source, target = map(Path, sys.argv[1:])
manifest = json.loads((source / "clips.json").read_text())
manifest["runNeck"] = json.loads((source / "run-neck.json").read_text())
# Source filenames keep Blender's timeline indices. The runtime atlas has
# contiguous cells, including the two expression clips that follow Settle.
poses = {
    name: PLAYBACK_POSES if name == "Settle" else range(length)
    for name, (_, length) in manifest["clips"].items()
}
count = 0
for name, keys in poses.items():
    manifest["clips"][name] = [count, len(keys)]
    count += len(keys)
width, height, columns = 272, 244, 20
sheet = Image.new("RGBA", (columns * width, (count + columns - 1) // columns * height))
sleep = Image.open(Path(__file__).with_name("rest-poses.png")).convert("RGBA")
curl = CurlArt(
    source,
    sleep.crop((544, 0, 816, 244)),
    Image.open(Path(__file__).with_name("lounge-awake.png")),
)
neutral_groom = ImageOps.mirror(
    Image.open(source / "LoungeGroom-00.png").convert("RGBA")
)
# Round RGB to the nearest multiple of eight while preserving the full alpha channel.
rgb = [min(255, ((value + 4) // 8) * 8) for value in range(256)]
color_table = rgb * 3 + list(range(256))
closed_pixels = np.asarray(curl.settle(39, sleep))
for clip, (start, length) in manifest["clips"].items():
    for i, source_pose in enumerate(poses[clip]):
        if clip == "LoungeLook":
            frame = curl.eyes(i)
        elif clip == "Rest":
            frame = sleep.crop((i * width, 0, (i + 1) * width, height)).point(
                color_table
            )
        else:
            frame = ImageOps.mirror(
                Image.open(source / f"{clip}-{source_pose:02}.png").convert("RGBA")
            )
            if clip == "Settle":
                if frame.size != (2 * width, 2 * height):
                    raise ValueError(
                        f"Rebake Settle pose {source_pose} at double resolution"
                    )
                frame = frame.resize((width, height), Image.Resampling.LANCZOS)
                frame = curl.settle(source_pose, frame)
            elif clip == "LoungeGroom":
                frame = curl.groom(frame, neutral_groom)
            else:
                frame = frame.point(color_table)
        if clip in ("LoungeLook", "LoungeGroom"):
            # Nonzero texels replace the base RGBA, including its alpha. Each
            # expression is restored once when the atlas is loaded.
            pixels = np.array(frame)
            changed = (pixels != closed_pixels).any(axis=2)
            pixels[~changed] = 0
            frame = Image.fromarray(pixels, "RGBA")
        assert frame.size == (width, height)
        box = frame.getchannel("A").getbbox()
        assert (box is None and clip in ("LoungeLook", "LoungeGroom")) or (
            box and box[0] > 0 and box[1] > 0 and box[2] < width and box[3] < height
        ), (clip, i, box)
        slot = start + i
        sheet.paste(frame, (slot % columns * width, slot // columns * height))


def packed_cell(clip, index):
    slot = manifest["clips"][clip][0] + index
    x, y = slot % columns * width, slot // columns * height
    return sheet.crop((x, y, x + width, y + height))


# Check the same single sprite the WPF renderer draws, including its original alpha.
awake = Image.open(Path(__file__).with_name("lounge-awake.png")).convert("RGBA")
neutral = packed_cell("Settle", len(PLAYBACK_POSES) - 1)
detail = packed_cell("LoungeLook", 0)
neutral.paste(detail, mask=detail.getchannel("A").point(lambda a: 255 if a else 0))
if neutral.tobytes() != awake.tobytes():
    raise ValueError(
        "Packed resting face, tail or coat differs from the authored portrait"
    )
sheet.save(target / "tabby-motion.png", optimize=True)
(target / "tabby-motion.json").write_text(
    json.dumps(manifest, indent=2) + "\n", encoding="utf8"
)
