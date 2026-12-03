"""Bake a diffuse tabby coat chart using the exposed fur of the curled portrait."""

from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import (
    distance_transform_edt,
    gaussian_filter,
    grey_closing,
    map_coordinates,
)

from curl_art import reference_parts, smooth


def make_coat_chart():
    rgba = (
        np.asarray(
            Image.open(Path(__file__).with_name("lounge-awake.png")).convert("RGBA"),
            dtype=float,
        )
        / 255
    )
    visible = reference_parts()["body"] & (rgba[:, :, 3] > 0.98)
    inside, nearest = distance_transform_edt(visible), distance_transform_edt(
        ~visible, return_distances=False, return_indices=True
    )
    fur = rgba[tuple(nearest)][:, :, :3]
    # Separate pigment from the soft shadow under the chin. Neighbouring
    # unmarked guard hairs supply the local orange level on the photographed side.
    green = gaussian_filter(fur[:, :, 1], 0.60)
    envelope = gaussian_filter(grey_closing(green, size=(21, 21)), 2)
    observed = np.clip((envelope - green - 0.010) / 0.17, 0, 1)
    grain = fur[:, :, 0] - gaussian_filter(fur[:, :, 0], 1.05)
    scale = 3
    h, w = visible.shape
    y, x = (np.indices((h * scale, w * scale)) + 0.5) / scale - 0.5

    def lookup(field):
        return map_coordinates(field, [y, x], order=1, mode="nearest", prefilter=False)

    # Continue the same tapered markings around the crest and onto the far
    # flank, including the fur that the ear and tail hide in the portrait.
    def band(along, across, start, tip, width):
        length = np.clip((tip - along) / (tip - start), 0, 1)
        half = width * length**0.70
        return (1 - smooth(half - 0.55, half + 0.65, abs(across))) * smooth(
            0, 1.6, tip - along
        )

    fallback = np.maximum.reduce(
        (
            band(y, x - (93 + 0.009 * (y - 121) ** 2), 98, 129, 11),
            band(x, y - (111.8 + 0.28 * (x - 57) + 0.012 * (x - 58) ** 2), 48, 81, 7.6),
            band(x, y - (140.7 + 0.013 * (x - 59) ** 2), 38, 85, 7.5),
            band(x, y - (161.6 + 0.022 * (x - 68) ** 2), 36, 81, 7.1),
            band(y, x - (118 - 0.32 * (y - 111)), 99, 135, 7),
            band(y, x - (144 - 0.30 * (y - 111)), 104, 139, 6),
            0.50 * band(x, y - (182 + 0.017 * (x - 63) ** 2), 39, 80, 4.2),
        )
    )
    confidence = smooth(1.8, 8.0, lookup(inside))
    stripes = fallback + (lookup(observed) - fallback) * confidence
    warmth = smooth(101, 171, y)
    amber = (
        np.array([245, 149, 57])
        + (np.array([239, 135, 48]) - np.array([245, 149, 57])) * warmth[:, :, None]
    )
    tint = confidence * lookup(envelope - gaussian_filter(envelope, 15))
    amber += np.clip(tint, -0.05, 0.04)[:, :, None] * np.array([65, 90, 73])
    # The belly turns cream below the flank. This part of the pelt is
    # visible when standing and is covered by the tail when fully curled.
    belly = smooth(165, 201, y) * smooth(36, 80, x)
    amber += belly[:, :, None] * np.array([3.0, 13.0, 12.0])
    russet = np.array([201.0, 100.0, 37.0])
    paint = amber + (russet - amber) * stripes[:, :, None]
    rng = np.random.default_rng(418)
    hair = gaussian_filter(rng.normal(size=y.shape), (0.75, 1.6))
    paint += (1.9 * hair + np.clip(115 * lookup(grain), -3, 3) * confidence)[:, :, None]
    return np.uint8(np.clip(np.rint(paint), 0, 255))
