"""Paint the authored curl onto corresponding moving surfaces in the portrait camera.

Blender supplies matching landmarks from each camera pose. The head, tail,
paws and haunch carry their own registered artwork into the contact pose.
"""

from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import (
    binary_fill_holes,
    distance_transform_edt,
    gaussian_filter,
    map_coordinates,
    maximum_filter,
)


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def sample(values, x, y, order=1):
    return map_coordinates(values, [y, x], order=order, mode="nearest", prefilter=False)


def distance(alpha):
    inside = alpha >= 0.5
    return np.where(
        inside,
        distance_transform_edt(inside) - 0.5,
        0.5 - distance_transform_edt(~inside),
    )


def colors_at_edge(rgba):
    mask = rgba[:, :, 3] >= 0.5
    nearest = distance_transform_edt(~mask, return_distances=False, return_indices=True)
    return np.where(mask[:, :, None], rgba[:, :, :3], rgba[tuple(nearest)][:, :, :3])


def image(arr):
    return Image.fromarray(np.clip(np.rint(255 * arr), 0, 255).astype(np.uint8), "RGBA")


EYES = ((114, 119, 154, 161), (162, 158, 204, 194))
SIZE = (272, 244)


def region(start, segments):
    points = [np.array(start)]
    for c1, c2, end in segments:
        a = points[-1]
        t = np.linspace(0, 1, 25)[1:, None]
        points.extend(
            (1 - t) ** 3 * a
            + 3 * t * (1 - t) ** 2 * c1
            + 3 * t * t * (1 - t) * c2
            + t**3 * end
        )
    mask = Image.new("L", SIZE)
    ImageDraw.Draw(mask).polygon([tuple(pt) for pt in points], fill=255)
    return np.asarray(mask) > 0


def reference_parts():
    # Contact seams traced on the reference, in the fixed portrait camera.
    head = region(
        (113, 106),
        [
            ((101, 112), (95, 126), (97, 142)),
            ((98, 156), (103, 169), (119, 179)),
            ((130, 188), (142, 188), (148, 192)),
            ((151, 193), (152, 196), (154, 199)),
            ((160, 192), (174, 191), (180, 198)),
            ((183, 201), (183, 204), (182, 207)),
            ((207, 212), (250, 182), (253, 140)),
            ((266, 95), (252, 35), (226, 26)),
            ((179, 10), (117, 19), (113, 106)),
        ],
    )
    tail = region(
        (22, 153),
        [
            ((35, 152), (59, 165), (83, 169)),
            ((102, 168), (113, 173), (119, 181)),
            ((127, 192), (123, 207), (113, 214)),
            ((77, 231), (28, 219), (20, 207)),
            ((15, 180), (18, 161), (22, 153)),
        ],
    )
    feet = (np.indices(SIZE[::-1])[0] > 185) & (np.indices(SIZE[::-1])[1] > 107)
    return {
        "head": head,
        "tail": tail & ~head,
        "feet": feet & ~(head | tail),
        "body": ~(feet | tail | head),
    }


def registration(pos, target, grid):
    # Orthogonal Procrustes fit. A rigid head turns as a unit: the nose, ears
    # and eyelids cannot stretch independently when the camera angle changes.
    a, b = pos.mean(0), target.mean(0)
    p, t = pos - a, target - b
    u, k, v = np.linalg.svd(p.T @ t)
    correction = np.sign(np.linalg.det(u @ v))
    u[:, -1] *= correction
    ratio = (k[0] + correction * k[1]) / (p * p).sum()
    return (grid - a) @ (u @ v) * ratio + b


def tail_coordinates(pos, target, grid):
    # Use the local tangent of each projected link, with rounded root and tip
    # caps. The terminal cap's width is independent of the projected link length.
    best = np.full(grid.shape[:2], np.inf)
    result = np.empty_like(grid)
    for i in range(len(pos) - 1):
        v = pos[i + 1] - pos[i]
        w = target[i + 1] - target[i]
        q = grid - pos[i]
        l = max(np.linalg.norm(v), 0.001)
        unit = v / l
        arc = np.sum(q * unit, axis=2)
        portion = np.clip(arc / l, 0, 1)
        delta = q - portion[:, :, None] * v
        d = np.sum(delta * delta, axis=2)
        # A link owns its interior and the closest outside cap.
        ix = d < best
        norm = np.array([-unit[1], unit[0]])
        tw = w / max(np.linalg.norm(w), 0.001)
        across = np.array([-tw[1], tw[0]])
        mapped = (
            target[i]
            + portion[:, :, None] * w
            + (arc - portion * l)[:, :, None] * tw
            + np.sum(delta * norm, axis=2)[:, :, None] * across
        )
        result[ix] = mapped[ix]
        best[ix] = d[ix]
    return result


class CurlArt:
    def __init__(self, source, sleep, awake):
        self.directory = Path(source) / "curl-projection"
        with np.load(self.directory / "pose-39.npz") as end:
            self.terminal = {key: end[key] for key in end.files}
        self.y, self.x = np.indices(SIZE[::-1], dtype=np.float32)
        self.grid = np.dstack((self.x, self.y))
        self.awake = np.asarray(awake.convert("RGBA"), np.float32) / 255
        self.closed = self.awake.copy()
        sleeping = np.asarray(sleep.convert("RGBA"), np.float32) / 255
        self.eye_mask = np.zeros(SIZE[::-1], np.float32)
        for x0, y0, x1, y1 in EYES:
            s = np.s_[y0:y1, x0:x1]
            # Keep the supplied coat and outer antialiasing exactly. Replace
            # only pixels where an eyelid changes between the two illustrations.
            mask = (
                np.max(abs(sleeping[s][:, :, :3] - self.awake[s][:, :, :3]), axis=2)
                > 0.045
            )
            self.closed[s][mask] = sleeping[s][mask]
            self.eye_mask[s] = mask
        # Extract the dark eyelid ink from the authored closed face once.
        # During the blink it can follow the rigid head without a second crease.
        dark = (self.closed[:, :, 0] < 0.50) & (self.eye_mask > 0.5)
        nearest = distance_transform_edt(
            dark, return_distances=False, return_indices=True
        )
        clean = self.closed.copy()
        for ch in range(3):
            fill = gaussian_filter(self.closed[tuple(nearest)][:, :, ch], 1.25)
            clean[:, :, ch][dark] = fill[dark]
        self.lash = np.ones_like(clean[:, :, :3])
        self.lash[dark] = np.clip(
            self.closed[dark, :3] / np.maximum(0.02, clean[dark, :3]), 0, 1
        )
        self.layers = {}
        self.clean = clean
        self.half = [self.half_lids(level) for level in (0.24, 0.48, 0.73)]
        # Underpaint contact edges so lifting the cheek reveals fur on the body
        # and the rest of each paw. Never borrow a toe or lash for another part.
        parts = reference_parts()
        ids = np.zeros(SIZE[::-1], np.uint8)
        for i, name in enumerate(("body", "feet", "tail", "head")):
            ids[parts[name]] = i
        for i, name in enumerate(("body", "feet", "tail", "head")):
            own = parts[name] & (self.closed[:, :, 3] > 0.48)
            dist, nearest = distance_transform_edt(~own, return_indices=True)
            visible = self.closed[:, :, 3] * parts[name]
            under = (ids > i) * self.closed[:, :, 3] * (1 - smooth(7, 19, dist))
            extended = np.maximum(visible, under)
            color = clean[tuple(nearest)][:, :, :3]
            self.layers[name] = (extended, color)

    def settle(self, frame, base):
        phase = frame / 39.0
        if frame < 28:
            return base
        if frame == 39:
            return image(self.closed)
        if not base.getbbox():
            raise ValueError("Missing Blender frame")
        with np.load(self.directory / f"pose-{frame:02}.npz") as points:
            if all(np.max(abs(points[k] - v)) < 0.05 for k, v in self.terminal.items()):
                return image(self.closed)
            weights = np.zeros(SIZE[::-1], np.float32)
            rgb = np.zeros((*SIZE[::-1], 3), np.float32)
            front = np.zeros_like(weights)
            for name in ("body", "feet", "tail", "head"):
                target = self.terminal[name]
                if name == "tail":
                    uv = tail_coordinates(points[name], target, self.grid)
                else:
                    uv = registration(points[name], target, self.grid)
                x, y = uv[:, :, 0], uv[:, :, 1]
                alpha, color = self.layers[name]
                a = sample(alpha, x, y)
                paint = np.stack(
                    [sample(color[:, :, ch], x, y) for ch in range(3)], axis=2
                )
                if name in ("feet", "head"):
                    front = np.maximum(front, a)
                if name == "head":
                    head_uv = (x, y)
                rgb = rgb * (1 - a[:, :, None]) + paint * a[:, :, None]
                weights = weights * (1 - a) + a
        rgb /= np.maximum(weights[:, :, None], 1e-6)
        raw = np.asarray(base, np.float32) / 255
        coverage = weights
        # Contact gaps occur only while surfaces separate. Borrow the base
        # render's fur there; transparent pixels never contribute black.
        holes = binary_fill_holes(coverage > 0.3) & (coverage < 0.85)
        base_rgb = colors_at_edge(raw)
        rgb[holes] = rgb[holes] * coverage[holes, None] + base_rgb[holes] * (
            1 - coverage[holes, None]
        )
        coverage[holes] = np.maximum(coverage[holes], raw[:, :, 3][holes])
        nearest = distance_transform_edt(
            coverage < 0.5, return_distances=False, return_indices=True
        )
        painted = rgb[tuple(nearest)]
        # The back settles before the cheek touches the forepaws. Keep one
        # chin/toe contour during the dip; transfer their paint at contact.
        rear_mix = smooth(0.79, 0.82, phase)
        contact_mix = smooth(0.84, 0.92, phase)
        front = gaussian_filter(maximum_filter(front, size=9), 1.2)
        q = rear_mix + (contact_mix - rear_mix) * front
        blend = colors_at_edge(raw) * (1 - q[:, :, None]) + painted * q[:, :, None]
        d = (1 - q) * distance(raw[:, :, 3]) + q * distance(coverage)
        aa = np.clip(0.5 + d, 0, 1)
        aa += (1 - smooth(0, 0.2, q)) * (raw[:, :, 3] - aa) + smooth(0.80, 1, q) * (
            coverage - aa
        )
        if frame in (28, 29):
            picture, aperture = self.half[1 if frame == 28 else 0]
            # Put only the moving eyelids and eye openings on the bare skull.
            # Keep the cheek and the paw below it fully opaque.
            a = sample(aperture, *head_uv)
            for ch in range(3):
                original = sample(picture[:, :, ch], *head_uv)
                blend[:, :, ch] = blend[:, :, ch] * (1 - a) + original * a
        else:
            for ch in range(3):
                blend[:, :, ch] *= sample(self.lash[:, :, ch], *head_uv)
        result = np.dstack((blend, aa))
        result[aa < 0.5 / 255] = 0
        return image(result)

    def eyes(self, index):
        if index == 8:
            return image(self.closed)
        picture = self.awake.copy()
        if index in (1, 2, 3, 4):
            dx, dy = ((0, 0), (-4, 0), (4, 0), (0, -2.8), (0, 2.8))[index]
            # A single iris, pupil and catchlight move together in each fixed
            # aperture. Use the reference highlight to register the ocular axes.
            for bounds, angle, scale in zip(EYES, (44, 27), (0.96, 0.90)):
                x0, y0, x1, y1 = bounds
                region = np.s_[y0:y1, x0:x1]
                local = self.awake[region][:, :, :3]
                bright = (
                    (local[:, :, 0] > 240 / 255)
                    & (local[:, :, 1] > 233 / 255)
                    & (local[:, :, 2] > 211 / 255)
                )
                yy, xx = np.nonzero(bright)
                a = np.radians(angle)
                # Convert to the same head-local units as the eye painting.
                rx = (self.x[region] - x0 - xx.mean()) / (2 * scale)
                ry = (self.y[region] - y0 - yy.mean()) / (2 * scale)
                u = rx * np.cos(a) + ry * np.sin(a) - 1.9 - dx / (2 * scale)
                v = -rx * np.sin(a) + ry * np.cos(a) - 2.8 - dy / (2 * scale)

                def shade(top, bottom, t):
                    t = np.clip(t, 0, 1)[:, :, None]
                    return (np.array(top) * (1 - t) + np.array(bottom) * t) / 255

                def oval(cx, cy, w, h):
                    radius = np.hypot((u - cx) / w, (v - cy) / h)
                    return np.clip(0.5 + (1 - radius) * min(w, h) * 2 * scale, 0, 1)[
                        :, :, None
                    ]

                paint = shade((233, 205, 170), (255, 240, 215), (v + 8) / 15)
                for coverage, color in [
                    (
                        oval(0, 0.35, 7.6, 7.9),
                        shade((64, 33, 23), (191, 118, 59), (v + 7.55) / 15.8),
                    ),
                    (
                        oval(0.2, -0.2, 4.95, 5.85),
                        shade((36, 19, 15), (78, 37, 20), (v + 6.05) / 11.7),
                    ),
                    (oval(-1.9, -2.8, 1.25, 1.45), np.array([255, 247, 229]) / 255),
                ]:
                    paint = paint * (1 - coverage) + color * coverage
                mask = binary_fill_holes(self.eye_mask[region] > 0.5)
                edge = distance_transform_edt(mask)
                upper = 1 - smooth(-3, -1, -rx * np.sin(a) + ry * np.cos(a) - 2.8)
                interior = smooth(0.75 + 1.4 * upper, 2.0 + 1.6 * upper, edge)[
                    :, :, None
                ]
                picture[region][:, :, :3] = local * (1 - interior) + paint * interior
        elif index >= 5:
            picture = self.half[index - 5][0]
        return image(picture)

    def half_lids(self, openness):
        result = self.clean.copy()
        aperture = np.zeros(SIZE[::-1], np.float32)
        # The two eye openings have different foreshortening in the curled view.
        for bounds, start, angle, scale in zip(
            EYES, ((117.8, 129), (166.4, 171.6)), (44, 27), (0.96, 0.90)
        ):
            x0, y0, x1, y1 = bounds
            s = np.s_[y0:y1, x0:x1]
            a = np.radians(angle)
            dx = self.x[s] - start[0]
            dy = self.y[s] - start[1]
            u = (dx * np.cos(a) + dy * np.sin(a)) / (2 * scale)
            v = (-dx * np.sin(a) + dy * np.cos(a)) / (2 * scale)
            curve = (1.9 - 11 * openness) * np.sin(np.pi * np.clip(u / 20, 0, 1))
            opened = np.clip((v - curve) * 2 + 0.5, 0, 1) * self.eye_mask[s]
            result[s] = (
                result[s] * (1 - opened[:, :, None])
                + self.awake[s] * opened[:, :, None]
            )
            lash = np.clip(1 - abs(v - curve) * 1.9, 0, 1) * np.clip(
                4 * np.sin(np.pi * np.clip(u / 20, 0, 1)), 0, 1
            )
            result[s][:, :, :3] = (
                result[s][:, :, :3] * (1 - lash[:, :, None])
                + np.array([0.36, 0.18, 0.075]) * lash[:, :, None]
            )
            aperture[s] = np.maximum(opened, lash)
        return result, aperture

    def groom(self, base, neutral):
        rgb = np.asarray(base, np.float32) / 255
        neutral = np.asarray(neutral, np.float32) / 255
        # Isolate the actual Blender tongue and its antialiasing at the lip.
        pink = (rgb[:, :, 0] - rgb[:, :, 1] > 0.16) & (
            rgb[:, :, 2] - rgb[:, :, 1] > -0.11
        )
        changed = np.max(abs(rgb - neutral), axis=2) > 0.06
        zone = (self.x > 130) & (self.x < 162) & (self.y > 167) & (self.y < 211)
        mask = pink & changed & zone
        return image(np.where(mask[:, :, None], rgb, self.closed))
