"""Finish the Blender Settle clip against the original illustrated curled pose.

Track corresponding features backwards over the rendered motion. Ease into the
illustration's proportions while the limbs are moving. All poses use the same
floor; the last cell is the original curl, ready for the live gaze overlay.
"""

import cv2
import numpy as np
from scipy.interpolate import RBFInterpolator
from scipy.ndimage import distance_transform_edt
from PIL import Image

# Terminal Blender portrait -> approved curled illustration, in right-facing 272x244 pixels.
MATCH = np.array(
    [
        [(152, 74), (153, 55)],
        [(126, 128), (114, 110)],
        [(177, 112), (178, 102)],
        [(156, 112), (157, 102)],
        [(235, 114), (236, 120)],
        [(229, 141), (224, 145)],
        [(215, 166), (212, 160)],
        [(200, 127), (197, 127)],
        [(112, 151), (99, 141)],
        [(125, 185), (111, 170)],
        [(130, 150), (118, 129)],
        [(139, 157), (129, 145)],
        [(147, 165), (145, 156)],
        [(174, 177), (167, 172)],
        [(185, 177), (182, 182)],
        [(195, 180), (197, 188)],
        [(151, 134), (153, 119)],
        [(191, 157), (194, 155)],
        [(157, 181), (152, 169)],
        [(156, 189), (147, 177)],
        [(162, 192), (153, 183)],
        [(181, 208), (180, 198)],
        [(211, 190), (202, 193)],
        [(165, 212), (146, 205)],
        [(150, 217), (135, 213)],
        [(134, 219), (122, 210)],
        [(105, 213), (97, 210)],
        [(61, 184), (37, 177)],
        [(59, 161), (41, 142)],
        [(84, 128), (81, 107)],
        [(108, 140), (106, 108)],
        [(102, 202), (104, 194)],
        [(89, 186), (84, 190)],
        [(69, 174), (61, 186)],
        [(54, 170), (45, 172)],
    ],
    dtype="float64",
)
W, H = 272, 244
BORDER = np.array(
    [(x, y) for x in (0, 68, 136, 204, 271) for y in (0, 243)]
    + [(x, y) for x in (0, 271) for y in (60, 120, 180)]
)
YY, XX = np.indices((H, W), dtype="float32")
GRID = np.stack(np.meshgrid(np.arange(2, W, 4), np.arange(2, H, 4)), axis=-1)


def smooth(a, b, x):
    v = np.clip((x - a) / (b - a), 0, 1)
    return v * v * (3 - 2 * v)


def maps(dest, src):
    a = np.vstack((dest, BORDER))
    b = np.vstack((src, BORDER))
    displacement = RBFInterpolator(a, b - a, kernel="thin_plate_spline", smoothing=65)(
        GRID.reshape(-1, 2)
    )
    d = cv2.resize(
        displacement.reshape(GRID.shape), (W, H), interpolation=cv2.INTER_CUBIC
    ).astype("float32")
    return XX + d[:, :, 0], YY + d[:, :, 1]


def texture(frame, mapping):
    a = np.asarray(frame)
    mask = a[:, :, 3] > 128
    nearest = distance_transform_edt(~mask, return_distances=False, return_indices=True)
    rgb = a[:, :, :3].copy()
    rgb[~mask] = rgb[nearest[0][~mask], nearest[1][~mask]]
    distance = distance_transform_edt(mask) - distance_transform_edt(~mask)
    return (
        cv2.remap(rgb, *mapping, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE),
        cv2.remap(
            distance.astype("float32"),
            *mapping,
            cv2.INTER_LINEAR,
            borderMode=cv2.BORDER_REPLICATE
        ),
    )


def register(frames, curl):
    def gray(im):
        a = np.asarray(im).astype("float32")
        rgb = a[:, :, :3] * (a[:, :, 3:] / 255) + 225 * (1 - a[:, :, 3:] / 255)
        return cv2.cvtColor(rgb.astype("uint8"), cv2.COLOR_RGB2GRAY)

    positions = [MATCH[:, 0].astype("float32")]
    for i in range(len(frames) - 1, 0, -1):
        prev = positions[-1]
        pts, success, _ = cv2.calcOpticalFlowPyrLK(
            gray(frames[i]),
            gray(frames[i - 1]),
            prev,
            None,
            winSize=(19, 19),
            maxLevel=2,
        )
        positions.append(
            np.where(success.astype(bool), prev + np.clip(pts - prev, -5, 5), prev)
        )
    poses = []
    for i, (frame, pts) in enumerate(zip(frames, reversed(positions))):
        p = i / (len(frames) - 1)
        if p < 0.24:
            poses.append(frame)
            continue
        if i == len(frames) - 1:
            poses.append(curl)
            continue
        fit = smooth(0.39, 0.96, p)
        dest = pts + (MATCH[:, 1] - MATCH[:, 0]) * fit
        rgb, shape = texture(frame, maps(dest, pts))
        paint = smooth(0.67, 0.97, p)
        if paint > 0:
            final, contour = texture(curl, maps(dest, MATCH[:, 1]))

            # After landmark registration, refine small residual fur and eyelid
            # offsets at the handoff; both colours meet on one moving surface.
            def guide(rgb, d):
                lum = cv2.cvtColor(rgb, cv2.COLOR_RGB2GRAY)
                return np.where(d > 0, lum, 226).astype("uint8")

            a, b = guide(rgb, shape), guide(final, contour)
            flow = np.clip(
                cv2.calcOpticalFlowFarneback(a, b, None, 0.5, 3, 15, 4, 5, 1.1, 0),
                -7,
                7,
            )
            rev = np.clip(
                cv2.calcOpticalFlowFarneback(b, a, None, 0.5, 3, 15, 4, 5, 1.1, 0),
                -7,
                7,
            )

            def pull(im, f, t):
                return cv2.remap(
                    im,
                    XX - t * f[:, :, 0],
                    YY - t * f[:, :, 1],
                    cv2.INTER_LINEAR,
                    borderMode=cv2.BORDER_REPLICATE,
                )

            rgb = (1 - paint) * pull(rgb, flow, paint) + paint * pull(
                final, rev, 1 - paint
            )
            shape = (1 - paint) * pull(shape, flow, paint) + paint * pull(
                contour, rev, 1 - paint
            )
        alpha = np.rint(255 * np.clip(shape + 0.5, 0, 1)).astype("uint8")
        rgb = np.rint(rgb).astype("uint8")
        rgb[alpha == 0] = 0
        poses.append(Image.fromarray(np.dstack((rgb, alpha))))
    return poses
