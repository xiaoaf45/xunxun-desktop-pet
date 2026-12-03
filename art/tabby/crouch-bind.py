"""Generate the articulated crouch bind surfaces from the portrait sculpt dimensions.

Run with Python, NumPy and scikit-image. The Blender bake transfers the original
model's vertex pigments onto these volumes in their standing bind pose.
"""

import sys
from pathlib import Path
import numpy as np
from skimage.measure import marching_cubes
from coat_chart import make_coat_chart


def ease(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def union(a, b, k):
    return np.minimum(a, b) - np.maximum(k - np.abs(a - b), 0) ** 2 / (4 * k)


def ellipsoid(p, center, radii):
    return (
        np.sqrt(sum(((v - c) / r) ** 2 for v, c, r in zip(p, center, radii))) - 1
    ) * min(radii)


def capsule(p, a, b, r1, r2):
    axis = b - a
    t = np.clip(
        sum((v - c) * d for v, c, d in zip(p, a, axis)) / np.dot(axis, axis), 0, 1
    )
    return np.sqrt(sum((v - c - d * t) ** 2 for v, c, d in zip(p, a, axis))) - (
        r1 + (r2 - r1) * t
    )


def world(v):
    L, U, y = v.T
    x = 196 + L * 0.828 + U * 0.561
    depth = 3 + L * 0.561 - U * 0.828
    lower = ease(270, 348, y)
    near = ease(-35, 35, U)
    fore = 1 - ease(-32, 36, L)
    x += lower * (fore * (9 + 6 * near) + (1 - fore) * (-6 + 20 * near))
    x -= 16 * (1 - ease(247, 301, y)) * (1 - ease(104, 202, x))
    y = (
        y
        + 0.65
        * ease(265, 328, y)
        * (1 - ease(336, 369, y))
        * (1 - ease(78, 113, abs(L)))
        + (1 - fore) * lower * (1 - near) * 2
    )
    angle = np.arctan(0.135)
    c = np.cos(angle)
    s = np.sin(angle)
    d = depth / 100
    h = (206 - y) / 100
    return np.stack(
        [(x - 199.5) / 100, c * d + s * h, -s * d + c * h + 1.940], axis=1
    ).astype("f")


def sample(label, field, axes):
    step = 2.2
    grid = [np.arange(a, b, step, dtype="f") for a, b in axes]
    distance = field(np.ix_(*grid))
    v, f, _, _ = marching_cubes(distance, 0, spacing=(step,) * 3)
    ring = v + np.array([a[0] for a in axes])
    L, U, y = ring.T
    depth = 3 + L * 0.561 - U * 0.828
    angle = np.arctan2(abs(U) / 61, (271 - y) / 63)
    stripes = np.zeros_like(L)
    if label == "trunk":
        for center, end in [(-42, 1.20), (1, 1.51), (45, 1.54), (84, 1.40)]:
            w = 11 * (1 - ease(0.24, end, angle)) ** 0.58
            stripes = np.maximum(
                stripes,
                (1 - ease(w, w + 2, abs(L - center - 5 * np.sin(angle * 1.7))))
                * (1 - ease(end - 0.1, end, angle)),
            )
        ivory = (
            (1 - ease(-75, -25, L))
            * (1 - ease(27, 51, abs(U)))
            * (1 - ease(298, 342, y))
        )
    else:
        fore = int(label[-1]) % 2
        cuff = y + 0.105 * (depth - 3)
        for c in [307, 337] if fore else [295, 321]:
            stripes = np.maximum(
                stripes,
                1
                - ease(
                    4.5,
                    7,
                    abs(cuff - c - (0.05 * (L + 75) if fore else 0.17 * (L - 74))),
                ),
            )
        ivory = ease(357, 379, y + depth * 0.12)

    def mix(a, b, w):
        return a + (b - a) * w[:, None]

    orange = np.array([244.0, 144.0, 50.0])
    russet = np.array([201.0, 97.0, 32.0])
    cream = np.array([247.0, 211.0, 169.0])
    rgb = mix(mix(orange, russet, stripes), cream, ivory) / 255
    result[label + "_pigment"] = np.where(
        rgb <= 0.04045, rgb / 12.92, ((rgb + 0.055) / 1.055) ** 2.4
    ).astype("f")
    result[label] = world(ring)
    result[label + "_faces"] = f.astype("i")


result = {"coat_chart": make_coat_chart()}


def torso(p):
    f = ellipsoid(p, (0, 0, 272), (119, 62, 62))
    f = union(f, ellipsoid(p, (-67, 0, 263), (50, 56, 68)), 13)
    return union(f, ellipsoid(p, (62, 0, 272), (66, 62, 59)), 13)


sample("trunk", torso, [(-132, 135), (-76, 76), (184, 346)])
for i, (fore, side) in enumerate([(False, 1), (True, 1), (False, -1), (True, -1)]):
    L = -80 if fore else 79
    U = side * (50 if fore else 55)
    ground = 389 - (3 + L * 0.561 - U * 0.828) * 0.135
    hip = np.array([L + (7 if fore else -8), U * 0.88, 277.0])
    knee = np.array([L + (1 if fore else -6), U * 0.98, 319.0])
    ankle = np.array([L + (-8 if fore else 10), U, ground - 17])
    middle = np.array([L + (-4 if fore else 6), U, 350.0])
    start = ankle - np.array([8, 0, 0])
    axes = [(L - 59, L + 60), (U - 47, U + 47), (235, 419)]
    sample(
        f"thigh{i}", lambda p: capsule(p, hip, knee, 34 if not fore else 31, 28), axes
    )
    sample(
        f"shin{i}",
        lambda p: union(
            capsule(p, knee, middle, 26, 24), capsule(p, middle, ankle, 24, 17), 3
        ),
        axes,
    )

    def paw(p):
        f = ellipsoid(p, (start[0], U, ground - 7), (30, 24, 17))
        for toe in (-1, 0, 1):
            f = union(
                f,
                ellipsoid(
                    p,
                    (start[0] - 15 + abs(toe) * 3, U + toe * 12, ground - 6),
                    (17, 10, 14),
                ),
                2,
            )
        return f

    sample(f"paw{i}", paw, axes)
    result[f"joints{i}"] = world(np.stack([hip, knee, ankle]))
out = Path(sys.argv[1])
out.parent.mkdir(parents=True, exist_ok=True)
np.savez_compressed(out, **result)
