"""Pose a domestic-cat gallop, using Muybridge's Animal Locomotion plate 720.
Phase zero is the extended flight before the first forepaw touches down.
Lengths are in this model's units, time is one normalized stride.
"""

import math
import numpy as np

STRIDE = 2.85


def foot(phase, index):
    fore = index % 2
    touchdown = (0.11 if fore else 0.58) + (0.065 if index >= 2 else 0)
    support = 0.31 if fore else 0.29
    t = (phase - touchdown) % 1
    first = (0.24 if fore else 0.27) + STRIDE * support / 2
    last = first - STRIDE * support
    if t <= support:
        return first - STRIDE * t, 0
    # Cubic Hermite swing. Matching the stance velocity at both endpoints
    # keeps contact continuous when the paw returns to the floor.
    u = (t - support) / (1 - support)
    knots = np.array(
        [(last, 0), (-0.46, 0.38), (-0.02, 0.62), (0.53, 0.42), (first, 0)]
        if fore
        else [(last, 0), (-0.88, 0.19), (-0.35, 0.58), (0.54, 0.42), (first, 0)]
    )
    q = min(3, int(4 * u))
    x = 4 * u - q
    tangents = np.gradient(knots, axis=0)
    tangents[[0, -1]] = [-STRIDE * (1 - support) / 4, 0]
    return (
        (2 * x**3 - 3 * x * x + 1) * knots[q]
        + (x**3 - 2 * x * x + x) * tangents[q]
        + (-2 * x**3 + 3 * x * x) * knots[q + 1]
        + (x**3 - x * x) * tangents[q + 1]
    )


def gather(phase):
    return (1 - math.cos(2 * math.pi * (phase - 0.02))) / 2


def spine(points, amount, forward):
    """Flex the lumbar region while bringing the pelvis underneath the trunk."""
    if amount is None:
        return points
    q = points.copy()
    length = points @ forward
    rear = np.clip((0.53 - length) / 1.65, 0, 1)
    q += (rear * (0.44 * amount - 0.18))[:, None] * forward
    q[:, 2] += (0.24 * np.exp(-(((length + 0.15) / 0.64) ** 2)) + 0.15 * rear) * amount
    return q
