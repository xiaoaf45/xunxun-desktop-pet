"""Bake the source Blender cat to transparent WPF animation cells.
blender -b art/tabby/Tabby.blend -P art/tabby/bake.py -- <output directory>
"""

import sys, math, json
from pathlib import Path
import bpy
import numpy as np
from mathutils import Vector
from bpy_extras.object_utils import world_to_camera_view

out = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
out.mkdir(parents=True, exist_ok=True)
scene = bpy.context.scene
camera = scene.camera
scene.render.resolution_x, scene.render.resolution_y = 272, 244
scene.cycles.samples = 12
camera.data.ortho_scale = 5.65
camera.location.z += 0.035
WIDTH = 136
forward = np.array([-0.828, -0.561, 0.0])
up = np.array([0.0, 0.0, 1.0])
head = bpy.data.objects["Head | turn at neck"]
neck = head.location.copy()
skin = next(o for o in scene.objects if o.name.startswith("Torso"))
origin = np.array(skin.matrix_world.translation)
rest = np.empty((len(skin.data.vertices), 3), dtype="f")
skin.data.vertices.foreach_get("co", rest.ravel())
rest = rest + origin


def ease(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def bell(p, c, width):
    return math.exp(-(((p - c) / width) ** 2))


feet = np.array(
    [
        [1.08, -0.20, 0.13],
        [-0.38, -1.05, 0.14],
        [0.28, 0.72, 0.13],
        [-1.02, -0.32, 0.14],
    ]
)
# Smooth joint weights on the continuous coat. The toes retain a rigid terminal segment.
dist = ((rest[:, None, :2] - feet[None, :, :2]) ** 2).sum(axis=2)
weights = np.exp(-(dist - dist.min(axis=1)[:, None]) / 0.065)
weights /= weights.sum(axis=1)[:, None]
z = rest[:, 2]
legmask = (1 - ease(0.62, 1.23, z)) * (1 - ease(0.16, 0.55, dist.min(axis=1)))
toeweight = 1 - ease(0.21, 0.40, z)
shinweight = 1 - ease(0.55, 0.83, z)
tailweight = ease(0.96, 1.34, rest[:, 0]) * ease(1.32, 2.12, z)


def rotated(points, pivot, angle):
    v = points - pivot
    f = v @ forward
    h = v[:, 2]
    c, s = math.cos(angle), math.sin(angle)
    return (
        points
        + (f * (c - 1) - h * s)[:, None] * forward
        + (f * s + h * (c - 1))[:, None] * up
    )


def pose_body(targets, bob, tail, lean, hang):
    pivot = np.array((0.0, 0.0, 1.38))
    body = rotated(rest, pivot, lean) + up * bob
    result = body.copy()
    for i, ((step, lift), foot) in enumerate(zip(targets, feet)):
        bend = -1 if i % 2 else 1
        hip = foot + up * 1.16 - forward * 0.045
        knee = (hip + foot) / 2 + forward * (0.235 * bend)
        # Solve both segments in the leg's bend plane; preserve lengths on swing and contact.
        ankle = foot + forward * step + up * lift
        H = rotated(hip[None, :], pivot, lean)[0] + up * bob
        delta = ankle - H
        df, dh = delta @ forward, delta[2]
        span = math.hypot(df, dh)
        a, b = np.linalg.norm(knee - hip), np.linalg.norm(foot - knee)
        along = min(a, (a * a - b * b + span * span) / (2 * max(span, 0.001)))
        perp = math.sqrt(max(0, a * a - along * along)) * bend
        K = (
            H
            + forward * ((along * df - perp * dh) / span)
            + up * ((along * dh + perp * df) / span)
        )

        def angle(v):
            return math.atan2(v[2], v @ forward)

        thigh = rotated(rest, hip, angle(K - H) - angle(knee - hip)) + H - hip
        shin = rotated(rest, knee, angle(ankle - K) - angle(foot - knee)) + K - knee
        limb = thigh + (shin - thigh) * shinweight[:, None]
        limb += (rest + ankle - foot - limb) * toeweight[:, None]
        result += (limb - body) * (weights[:, i] * legmask)[:, None]
    result[:, 1] += tailweight * tail
    result[:, 0] += tailweight * 0.32 * tail
    if hang:
        result = rotated(result, np.array(neck), hang)
    skin.data.vertices.foreach_set("co", (result - origin).astype("f").ravel())
    skin.data.update()


def mat(name, rgb, rough=0.55):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*rgb, 1)
    m.use_nodes = True
    bs = m.node_tree.nodes["Principled BSDF"]
    bs.inputs["Base Color"].default_value = (*rgb, 1)
    bs.inputs["Roughness"].default_value = rough
    return m


def ellipsoid(name, point, radii, material, parent=None):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=28, ring_count=16)
    o = bpy.context.object
    o.name = name
    o.parent = parent
    o.location = point
    o.scale = radii
    o.data.materials.append(material)
    for f in o.data.polygons:
        f.use_smooth = True
    return o


def empty(name):
    obj = bpy.data.objects.new(name, None)
    scene.collection.objects.link(obj)
    return obj


cream = mat("Ivory glove", (0.98, 0.83, 0.66))
cuff = mat("Sage knitted cuff", (0.20, 0.52, 0.42))
hand = empty("Petting glove")
parts = [ellipsoid("Palm", (0, 0, 0), (0.235, 0.122, 0.119), cream, hand)]
for j, (y, length) in enumerate(
    [(-0.082, 0.14), (-0.026, 0.19), (0.031, 0.18), (0.078, 0.13)]
):
    o = ellipsoid(
        "Curled fingertip",
        (0.13 + length * 0.45, y, -0.034),
        (length, 0.047, 0.061),
        cream,
        hand,
    )
    o.rotation_euler.y = 0.18
    parts.append(o)
o = ellipsoid("Thumb", (0.015, -0.110, -0.072), (0.144, 0.068, 0.067), cream, hand)
o.rotation_euler.y = 0.46
parts.append(o)
bpy.ops.object.select_all(action="DESELECT")
for o in parts:
    o.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
bpy.ops.object.join()
glove = bpy.context.object
bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
glove.data.remesh_voxel_size = 0.015
bpy.ops.object.voxel_remesh()
for f in glove.data.polygons:
    f.use_smooth = True
ellipsoid("Turned cuff", (-0.194, 0.005, 0.043), (0.093, 0.14, 0.136), cuff, hand)
for offset in (-0.233, -0.203):
    ellipsoid("Cuff rib", (offset, 0.005, 0.045), (0.026, 0.141, 0.132), cuff, hand)
hand.scale = (1.55, 1.5, 1.48)
ball = empty("Yarn ball")
wool = mat("Apricot wool", (0.95, 0.27, 0.075))
thread = mat("Wound yarn", (0.96, 0.60, 0.19))
ellipsoid("Ball", (0, 0, 0), (0.205,) * 3, wool, ball)
for k in range(3):
    bpy.ops.mesh.primitive_torus_add(
        major_segments=40, minor_segments=8, major_radius=0.20, minor_radius=0.009
    )
    o = bpy.context.object
    o.parent = ball
    o.rotation_euler = (0.55 + k * 0.66, 0.24 + k * 0.79, 0.3)
    o.data.materials.append(thread)
# Relaxed closed lids live on the head, and follow its tilt under the hand.
eye_parts = [
    o
    for o in list(scene.objects)
    if any(
        o.name.startswith(n)
        for n in ("Eye globe", "Catchlight", "Lower eyelid", "Upper eyelid")
    )
]
closed = []
for side in ("near", "far"):
    eye = bpy.data.objects["Eye globe | " + side]
    curve = bpy.data.curves.new("Soft smiling eyelid", "CURVE")
    curve.dimensions = "3D"
    curve.bevel_depth = 0.016
    spline = curve.splines.new("POLY")
    spline.points.add(20)
    center = eye.matrix_world.translation
    skull = bpy.data.objects["Head | rounded cranium and cream cheeks"]
    for k, p in enumerate(spline.points):
        u = k / 10 - 1
        pt = Vector(
            (
                center.x + u * (0.255 if side == "near" else 0.195),
                -4,
                center.z + 0.048 * (1 - u * u) - 0.047 * u,
            )
        )
        inv = skull.matrix_world.inverted()
        hit, loc, _, _ = skull.ray_cast(inv @ pt, inv.to_3x3() @ Vector((0, 1, 0)))
        wp = skull.matrix_world @ loc
        wp.y -= 0.018
        p.co = (*wp, 1)
        p.radius = max(0.12, (1 - u * u) ** 0.6)
    o = bpy.data.objects.new("Contented eyelid " + side, curve)
    scene.collection.objects.link(o)
    o.parent = head
    o.matrix_parent_inverse = head.matrix_world.inverted()
    o.data.materials.append(mat("Lash " + side, (0.12, 0.047, 0.018)))
    closed.append(o)
clips = {
    "Stand": 1,
    "Walk": 32,
    "Bat": 20,
    "Kick": 20,
    "Pet": 18,
    "Paw": 12,
    "Sniff": 8,
    "Rest": 12,
    "Stretch": 12,
    "Hop": 32,
    "Drag": 24,
    "Fetch": 20,
    "ShortWalk": 24,
    "Look": 147,
}
meta = {}
anchors = []
for name, count in clips.items():
    meta[name] = [sum(v[1] for v in meta.values()), count]
    selected = sys.argv[sys.argv.index("--") + 2 :]
    if selected and name not in selected:
        continue
    camera.data.ortho_scale = 5.98 if name == "Drag" else 5.65
    if name == "Look":
        sys.path.insert(0, str(Path(__file__).parent))
        from faces import bake_faces

        head.location = neck
        for obj in head.children:
            obj.hide_render = False
        bake_faces(scene, head, skin, closed, eye_parts, out)
        continue
    for j in range(count):
        loop = name in ("Walk", "ShortWalk", "Drag", "Hop")
        p = j / (count if loop else max(1, count - 1))
        wave = math.sin(p * math.tau)
        steps = np.zeros((4, 2))
        bob = pitch = roll = shift = 0.0
        lean = hang = yaw = 0.0
        tail = 0.07 * wave
        close = False
        hand_on = name == "Pet"
        ball_on = name in ("Kick", "Bat", "Fetch")
        if name in ("Walk", "ShortWalk"):
            for i in range(4):
                t = (p - i * 0.25) % 1
                stride = 1.12
                support = 0.66
                if t < support:
                    steps[i, 0] = stride * (support * 0.5 - t)
                else:
                    t = (t - support) / (1 - support)
                    steps[i] = [
                        stride * support * (ease(0, 1, t) - 0.5),
                        0.225 * math.sin(math.pi * t) ** 2,
                    ]
            bob = -0.026 + 0.018 * math.sin(p * math.tau * 2)
            pitch = 0.021 * math.sin(p * math.tau * 2 + 0.5)
            tail = 0.16 * wave
            if name == "ShortWalk":
                steps *= 0.47
                bob *= 0.55
                pitch *= 0.55
        elif ball_on:
            hit = 0.43 if name == "Bat" else 0.46
            ready = ease(0.03, 0.22, p) * (1 - ease(0.24, hit, p))
            reach = ease(0.22, hit, p) * (1 - ease(hit + 0.05, 0.81, p))
            travel = np.clip((p - hit) / (1 - hit), 0, 1)
            launch = 1 - (1 - travel) ** 2
            if name == "Bat":
                # Push the ball out, reach over it, then draw it back to the starting point.
                roll_out = ease(hit, 0.66, p) * (1 - ease(0.68, 0.91, p))
                travel_distance = 0.27 * roll_out
                follow = ease(hit, 0.57, p) * (1 - ease(0.81, 0.99, p))
                steps[1] = [
                    -0.12 * ready
                    + 0.64 * reach
                    + follow * (0.64 * (1 - reach) + travel_distance + 0.13),
                    0.32 * ready + 0.15 * reach + 0.23 * follow,
                ]
                contact = 0.64
            else:
                contact = 0.88
                travel_distance = (0.90 if name == "Kick" else 0.47) * launch
                if name == "Fetch":
                    travel_distance += 0.70 * (1 - ease(0, hit, p))
                steps[1] = [
                    -0.12 * ready + contact * reach,
                    0.43 * ready + 0.15 * reach,
                ]
            pitch = -0.09 * reach + 0.07 * ready
            bob = -0.08 * ready - 0.045 * reach
            ball.location = feet[1] + forward * (
                contact + 0.20 + 0.19 + travel_distance
            )
            ball.location.z = 0.215 + (
                0.29 if name == "Kick" else 0.04
            ) * 4 * travel * (1 - travel)
            ball.rotation_euler.y = -travel_distance / 0.205
        elif name == "Pet":
            a = math.sin(p * math.pi)
            close = 0.11 < p < 0.94
            roll = 0.14 * a
            pitch = 0.055 * a
            shift = 0.044 * a
            tail = 0.21 * a
            hand.location = (
                -0.83 + 0.56 * p,
                -0.85,
                3.79 + 0.27 * (1 - a) + 0.045 * wave,
            )
            hand.rotation_euler = (1.04, 0.04 + 0.18 * wave, -0.21)
        elif name == "Paw":
            steps[1] = [0.55 * p, 0.99 * p]
            pitch = 0.05 * p
            bob = -0.065 * p
        elif name == "Sniff":
            pitch = -0.23 * p
            bob = -0.095 * p
        elif name == "Rest":
            bob = -0.77 * p
            pitch = -0.18 * p
            roll = 0.18 * p
            close = p > 0.52
            steps[:, 0] = [-0.14 * p, -0.22 * p, -0.14 * p, -0.22 * p]
        elif name == "Stretch":
            a = math.sin(math.pi * p)
            steps[[1, 3], 0] = 0.44 * a
            bob = -0.24 * a
            pitch = -0.24 * a
            close = a > 0.7
        elif name == "Hop":
            # Separate hind push-off and forefoot landing contact intervals.
            stride = 2.35
            for i in range(4):
                fore = i % 2
                touchdown = (0.61 if fore else 0.02) + (0.035 if i >= 2 else 0)
                support = 0.26 if fore else 0.27
                t = (p - touchdown) % 1
                bias = 0.17 if fore else -0.11
                first = bias + stride * support / 2
                last = first - stride * support
                if t < support:
                    steps[i, 0] = first - stride * t
                else:
                    # Fold under the chest, reach with the forefeet; the hocks
                    # trail the takeoff before gathering underneath the hips.
                    swing = (t - support) / (1 - support)
                    points = (
                        [
                            (last, 0),
                            (-0.34, 0.32),
                            (-0.08, 0.58),
                            (0.51, 0.36),
                            (first, 0),
                        ]
                        if fore
                        else [
                            (last, 0),
                            (-0.67, 0.20),
                            (-0.24, 0.66),
                            (0.43, 0.45),
                            (first, 0),
                        ]
                    )
                    segment = min(int(swing * 4), 3)
                    blend = ease(0, 1, swing * 4 - segment)
                    steps[i] = (
                        np.array(points[segment]) * (1 - blend)
                        + np.array(points[segment + 1]) * blend
                    )
            yaw = -0.53 + 0.05 * wave
            bob = (
                -0.29 * bell(p, 0.12, 0.105)
                + 0.31 * bell(p, 0.46, 0.14)
                - 0.22 * bell(p, 0.77, 0.105)
            )
            lean = 0.16 * bell(p, 0.28, 0.13) - 0.14 * bell(p, 0.61, 0.12)
            pitch = -0.11 * bell(p, 0.59, 0.13)
            tail = 0.26 * math.sin(p * math.tau - 0.65)
        elif name == "Drag":
            hang = 0.58 + 0.075 * wave
            for i in range(4):
                angle = p * math.tau + i * 2.15
                steps[i] = [
                    (0.39 if i % 2 else 0.48) * math.sin(angle),
                    0.15 + 0.20 * (1 + math.cos(angle)),
                ]
            bob = 0.20
            yaw = 0.22 * wave
            roll = 0.12 * math.cos(p * math.tau)
            pitch = 0.11
            tail = 0.41 * math.sin(p * math.tau - 0.8)
        pose_body(steps, bob, tail, lean, hang)
        tilted_neck = rotated(
            np.array(neck)[None, :], np.array((0.0, 0.0, 1.38)), lean
        )[0]
        head.location = Vector(tilted_neck) + Vector((shift, 0, bob))
        head.rotation_euler = (pitch, roll, yaw)
        body_only = name in ("Stand", "Walk", "ShortWalk", "Paw", "Sniff")
        for obj in head.children:
            obj.hide_render = body_only
        for o in closed:
            o.hide_render = body_only or not close
        for o in eye_parts:
            o.hide_render = body_only or close
        for o in hand.children:
            o.hide_render = not hand_on
        for o in ball.children:
            o.hide_render = not ball_on
        if name == "Paw":
            toe = feet[1] + forward * (steps[1, 0] + 0.18) + up * steps[1, 1]
            uv = world_to_camera_view(scene, camera, Vector(toe))
            anchors.append([round(WIDTH * (1 - uv.x), 3), round(122 * (1 - uv.y), 3)])
        scene.render.filepath = str(out / f"{name}-{j:02}.png")
        bpy.ops.render.render(write_still=True)
if not selected or "Paw" in selected:
    (out / "clips.json").write_text(
        json.dumps(
            {"clips": meta, "paw": anchors, "stride": 136 / 5.65 * 0.828 * 1.12},
            indent=2,
        )
    )
