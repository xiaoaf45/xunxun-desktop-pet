"""Blender controls for lowering onto the forepaws and wrapping the tail."""

import math

import bmesh
import bpy
import numpy as np
from mathutils import Quaternion, Vector, kdtree

# Sacrum through the cream tip, measured in the bind pose of Tabby.blend.
BIND = np.array(
    [
        [0.695, 0.448, 1.375],
        [0.925, 0.585, 1.488],
        [1.135, 0.691, 1.605],
        [1.235, 0.809, 1.801],
        [1.245, 0.862, 1.975],
        [1.215, 0.920, 2.179],
        [1.245, 0.969, 2.314],
        [1.395, 1.074, 2.421],
    ]
)
LENGTHS = np.linalg.norm(np.diff(BIND, axis=0), axis=1)
DIRECTIONS = np.diff(BIND, axis=0) / LENGTHS[:, None]
# Directions for the folded tail in the reference camera, root first.
CURLED = np.array(
    [
        [0.4135, -0.661, -0.6261],
        [0.196, -0.5992, -0.7762],
        [-0.55, -0.6386, -0.5382],
        [-0.9141, -0.1985, -0.3536],
        [-0.9778, -0.1553, -0.1408],
        [-0.9829, -0.1783, -0.0468],
        [-0.9957, -0.0906, -0.0204],
    ]
)
SWING = (
    (0.85, -0.38, 0.18),
    (0.76, -0.46, 0.34),
    (0.58, -0.46, 0.61),
    (0.31, -0.44, 0.83),
    (-0.05, -0.40, 0.91),
    (-0.48, -0.34, 0.81),
    (-0.60, -0.32, 0.74),
)
WRAP = (
    (0.75, -0.42, -0.50),
    (0.60, -0.53, -0.61),
    (0.25, -0.49, -0.82),
    (-0.18, -0.49, -0.85),
    (-0.64, -0.43, -0.63),
    (-0.88, -0.38, -0.28),
    (-0.96, -0.24, 0.11),
)
CURLED /= np.linalg.norm(CURLED, axis=1)[:, None]
RADII = [0.17, 0.185, 0.20, 0.21, 0.22, 0.235, 0.24, 0.25]
TIP_LENGTH = 0.345
PELVIS = np.array([0.19, -0.63, 0.52])
FORWARD = np.array([-0.828, -0.561, 0.0])
FORWARD /= np.linalg.norm(FORWARD)
UP = np.array([0.0, 0.0, 1.0])
AXIS = np.cross(FORWARD, UP)
PIVOT = np.array([0.0, 0.0, 1.38])


def ease(a, b, x):
    v = np.clip((x - a) / (b - a), 0, 1)
    return v * v * (3 - 2 * v)


def pose(p):
    hips = ease(0.03, 0.54, p)
    chest = ease(0.24, 0.80, p)
    pillow = ease(0.34, 0.96, p)
    steps = np.zeros((4, 2))
    for i, (start, land, travel, lift) in enumerate(
        [
            (0.06, 0.40, 0.59, 0.12),
            (0.30, 0.57, 0.21, 0.065),
            (0.02, 0.32, 0.55, 0.11),
            (0.38, 0.65, 0.17, 0.065),
        ]
    ):
        t = ease(start, land, p)
        steps[i] = (travel * t, lift * math.sin(math.pi * t) ** 2)
    return (
        steps,
        -0.31 * hips - 0.42 * chest,
        0.18 * hips * (1 - chest) - 0.055 * chest,
        pillow,
    )


def rotate(v, angle):
    return np.array(Quaternion(Vector(AXIS), float(angle)) @ Vector(v))


def pelvis_weight(v):
    return ease(-0.48, 0.72, (v - PIVOT) @ (-FORWARD))


def unit(v):
    return v / np.linalg.norm(v)


def tube(points, roll=0.0):
    # Sweep circular rings along a Hermite centerline. Transport the section
    # frame so it never flips when a link crosses vertical. The cream end is a dome.
    delta = np.diff(points, axis=0)
    tangents = [delta[0], *((delta[:-1] + delta[1:]) * 0.5), delta[-1]]
    centers = []
    radius = []
    for i in range(len(delta)):
        for u in np.arange(6) / 6:
            centers.append(
                (2 * u**3 - 3 * u * u + 1) * points[i]
                + (u**3 - 2 * u * u + u) * tangents[i]
                + (-2 * u**3 + 3 * u * u) * points[i + 1]
                + (u**3 - u * u) * tangents[i + 1]
            )
            radius.append(RADII[i] * (1 - u) + RADII[i + 1] * u)
    tip = unit(delta[-1])
    for angle in np.linspace(0, math.pi / 2, 9)[:-1]:
        centers.append(points[-1] + tip * (TIP_LENGTH * math.sin(angle)))
        radius.append(RADII[-1] * math.cos(angle))
    tangents = np.array([unit(t) for t in np.gradient(centers, axis=0)])
    # The broad dimension of the coat initially faces into the camera. It
    # rolls out with the curl. Every section retains its dimensions.
    guide = unit((1 - roll) * np.array([0.0, -0.991, 0.134]) + roll * UP)
    side = unit(guide - tangents[0] * np.dot(guide, tangents[0]))
    ring = np.linspace(0, 2 * math.pi, 32, endpoint=False)
    vertices = []
    for c, t, r in zip(centers, tangents, radius):
        preferred = guide - t * np.dot(guide, t)
        if np.linalg.norm(preferred) > 0.15:
            if np.dot(side, preferred) < 0:
                preferred = -preferred
            side = unit(preferred)
        else:
            side = unit(side - t * np.dot(side, t))
        across = np.cross(t, side)
        vertices.extend(
            c
            + r * (1.43 * np.cos(ring)[:, None] * side + np.sin(ring)[:, None] * across)
        )
    vertices.append(points[-1] + tip * TIP_LENGTH)
    return np.array(vertices)


def painted_mesh(label, vertices, faces, material, colors, tree, undercoat=None):
    mesh = bpy.data.meshes.new(label)
    mesh.from_pydata(vertices.tolist(), [], faces)
    mesh.materials.append(material)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bm.to_mesh(mesh)
    bm.free()
    mesh.polygons.foreach_set("use_smooth", np.ones(len(mesh.polygons), dtype=bool))
    pigment = mesh.color_attributes.new(
        name=colors.name, type="FLOAT_COLOR", domain="POINT"
    )
    source = [tree.find(Vector(v)) for v in vertices]
    sampled = np.array([colors.data[i].color[:] for _, i, _ in source])
    if undercoat is not None:
        # All previously hidden fur continues the bind-space bands around the
        # articulated limb. This avoids cream chest pigment on the outer elbow.
        distance = np.array([d for _, _, d in source])
        repair = ease(0.018, 0.095, distance)
        if label.startswith(("thigh", "shin")):
            cream = ease(0.16, 0.33, sampled[:, 2] / np.maximum(0.02, sampled[:, 0]))
            repair = np.maximum(
                repair,
                cream * ease(0.34, 0.56, vertices[:, 2]) * ease(0.012, 0.075, distance),
            )
        if label.startswith("paw"):
            repair = np.zeros(len(vertices))
        sampled[:, :3] += (undercoat - sampled[:, :3]) * repair[:, None]
    pigment.data.foreach_set("color", np.asarray(sampled, dtype="f").ravel())
    obj = bpy.data.objects.new(label, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


class Crouch:
    def __init__(self, source, original, bind_path):
        tree = kdtree.KDTree(len(original))
        for j, pt in enumerate(original):
            tree.insert(pt, j)
        tree.balance()
        pigment = source.data.color_attributes.active_color
        material = source.data.materials[0]

        def mesh(label, coords, faces, undercoat=None):
            return painted_mesh(
                label, coords, faces, material, pigment, tree, undercoat
            )

        with np.load(bind_path) as bind:
            self.joints = [bind[f"joints{i}"] for i in range(4)]
            self.parts = {}
            self.bind = {}
            for name in (
                "trunk",
                *[f"{part}{i}" for i in range(4) for part in ("thigh", "shin", "paw")],
            ):
                self.bind[name] = bind[name]
                self.parts[name] = mesh(
                    name,
                    bind[name],
                    bind[name + "_faces"].tolist(),
                    bind[name + "_pigment"],
                )
        # The thigh nestles against the flank as the cat sits onto one hip.
        # This volume stays inside the standing torso until the hock folds.
        bpy.ops.mesh.primitive_uv_sphere_add(segments=72, ring_count=48)
        haunch = bpy.context.object
        haunch.name = "Curled haunch"
        haunch.data.materials.append(material)
        uv = np.array([v.co[:] for v in haunch.data.vertices])
        # Tilt the crown toward the shoulder while the underside curves back.
        uv[:, 0] -= 0.23 * uv[:, 2]
        haunch.data.vertices.foreach_set("co", uv.astype("f").ravel())
        rgb = self.haunch_pigment(uv)
        paint = haunch.data.color_attributes.new(
            name=pigment.name, type="FLOAT_COLOR", domain="POINT"
        )
        paint.data.foreach_set(
            "color", np.column_stack((rgb, np.ones(len(rgb)))).astype("f").ravel()
        )
        self.parts["haunch"] = haunch
        coords = tube(BIND)
        faces = []
        for base in range(0, len(coords) - 33, 32):
            for j in range(32):
                a = base + j
                b = base + (j + 1) % 32
                faces.append((a, b, b + 32, a + 32))
        for j in range(32):
            base = len(coords) - 33
            faces.append((base + j, base + (j + 1) % 32, len(coords) - 1))
        faces.append(tuple(reversed(range(32))))
        self.tail = mesh("Tail | root to tip", coords, faces)
        # Join the fitted coat volumes in pose space, so the elbow and stifle
        # read as fur-covered joints. The four toe pads keep their bind detail.
        self.surface = None
        self.tone = material
        self.pigment_name = pigment.name
        self.phase = None
        for label, obj in self.parts.items():
            obj.hide_render = not label.startswith("paw")

    @staticmethod
    def haunch_pigment(uv):
        # Bind the bands to the surface of the rounded hip.
        x, y, z = uv.T
        a = np.arctan2(x, -y)
        cream = np.array([0.90, 0.33, 0.045])
        russet = np.array([0.62, 0.16, 0.016])
        bands = np.zeros(len(x))
        for height, tilt, width in [
            (0.63, -0.21, 0.12),
            (0.21, -0.12, 0.105),
            (-0.27, 0.12, 0.105),
        ]:
            arc = height + tilt * np.sin(a) + 0.08 * np.cos(1.6 * a)
            span = 1 - ease(0.02, 1.24, abs(a - 0.61))
            bands = np.maximum(
                bands,
                (1 - ease(width * span, width * span + 0.065, abs(z - arc))) * span,
            )
        return cream + (russet - cream) * bands[:, None]

    def apply(self, p):
        if self.phase == p:
            return
        self.phase = p
        steps, bob, lean, _ = pose(p)
        shift = PELVIS * ease(0.12, 0.83, p)
        offset = PIVOT - rotate(PIVOT, lean) + UP * bob
        rot = np.array(Quaternion(Vector(AXIS), float(lean)).to_matrix())

        def spine(pt):
            return (
                pt @ rot.T + offset + np.asarray(pelvis_weight(pt))[..., None] * shift
            )

        def set_vertices(obj, verts):
            obj.data.vertices.foreach_set("co", np.asarray(verts, dtype="f").ravel())
            obj.data.update()

        set_vertices(self.parts["trunk"], spine(self.bind["trunk"]))
        for i, (hip, knee, ankle) in enumerate(self.joints):
            step, lift = steps[i]
            H = spine(hip)
            target = ankle + FORWARD * step + UP * lift
            if i % 2 == 0:
                target += (
                    np.array([0.561, -0.828, 0])
                    * (-0.18 if i == 0 else 0.09)
                    * (step / (0.59 if i == 0 else 0.55))
                )
            axis = unit(target - H)
            # Stifles swing forward and outward, elbows fold back under the chest.
            pole = (FORWARD if i % 2 == 0 else -FORWARD) + (
                1 if i < 2 else -1
            ) * np.array([0.561, -0.828, 0]) * 0.36
            bend_dir = unit(pole - axis * np.dot(pole, axis))
            span = np.linalg.norm(target - H)
            a, b = np.linalg.norm(knee - hip), np.linalg.norm(ankle - knee)
            along = np.clip((a * a - b * b + span * span) / (2 * span), -a, a)
            circle = math.sqrt(max(0, a * a - along * along))
            center = H + axis * along
            # The far elbow can otherwise fold underneath the ground. Rotate
            # the bend plane about the hip-ankle line, keeping both bone lengths.
            vertical = UP - axis * axis[2]
            capacity = np.linalg.norm(vertical)
            if circle * capacity > 1e-6:
                vertical /= capacity
                required = np.clip((0.34 - center[2]) / (circle * capacity), -1, 1)
                current = np.dot(bend_dir, vertical)
                if current < required:
                    lateral = bend_dir - current * vertical
                    bend_dir = vertical * required + unit(lateral) * math.sqrt(
                        1 - required * required
                    )
            K = center + bend_dir * circle
            for part, A, B, C, D in [
                ("thigh", hip, knee, H, K),
                ("shin", knee, ankle, K, target),
            ]:
                obj = self.parts[f"{part}{i}"]
                q = Vector(B - A).rotation_difference(Vector(D - C))
                obj.rotation_mode = "QUATERNION"
                obj.rotation_quaternion = q
                obj.location = Vector(C) - q @ Vector(A)
            self.parts[f"paw{i}"].location = target - ankle
        folded = ease(0.12, 0.84, p)
        haunch = self.parts["haunch"]
        haunch.location = (1 - folded) * np.array(
            [0.47, 0.10, 1.21]
        ) + folded * np.array([0.32, -0.48, 0.95])
        haunch.scale = (1 - folded) * np.array([0.42, 0.34, 0.34]) + folded * np.array(
            [0.86, 0.69, 0.89]
        )
        self.merge_coat()
        joints = [spine(BIND[0]) + folded * np.array([-0.072, -0.47, -0.179])]
        for i, direction in enumerate(DIRECTIONS):
            # Expose the side of the tail through the middle of the sweep.
            # Pointing its full length into the lens made the tip read as a ball.
            side = unit(np.array(SWING[i]))
            sweep = unit(np.array(WRAP[i]))
            t = float(ease(0.12 + 0.012 * i, 0.94 + 0.008 * i, p))
            stops = (direction, side, sweep, CURLED[i])
            u = min(t * 3, 3.0)
            j = min(int(u), 2)
            # All joints swing behind the flank in the same direction before
            # wrapping. Independent shortest arcs could fold adjacent links back.
            v = u - j
            a, b = stops[j : j + 2]
            ma = 0.5 * (b - stops[max(0, j - 1)])
            mb = 0.5 * (stops[min(3, j + 2)] - a)
            tangent = unit(
                (2 * v**3 - 3 * v**2 + 1) * a
                + (v**3 - 2 * v**2 + v) * ma
                + (-2 * v**3 + 3 * v**2) * b
                + (v**3 - v**2) * mb
            )
            # The underside of the thick coat reaches the floor before its
            # centerline. Steer the next link along the floor at contact.
            clearance = 1.43 * RADII[i + 1] + 0.012
            if i == len(LENGTHS) - 1:
                clearance += 0.035
            zmin = (clearance - joints[-1][2]) / LENGTHS[i]
            if tangent[2] < zmin:
                dz = min(0.99, zmin)
                tangent[:2] = unit(tangent[:2]) * math.sqrt(1 - dz * dz)
                tangent[2] = dz
            joints.append(joints[-1] + tangent * LENGTHS[i])
        set_vertices(self.tail, tube(np.array(joints), ease(0.28, 0.90, p)))
        if not np.allclose(
            np.linalg.norm(np.diff(joints, axis=0), axis=1), LENGTHS, atol=1e-6
        ):
            raise ValueError(f"Tail changed length at {p}")

    def merge_coat(self):
        bpy.context.view_layer.update()
        shell = bmesh.new()
        for label, part in self.parts.items():
            if label.startswith("paw"):
                continue
            previous = len(shell.verts)
            shell.from_mesh(part.data)
            shell.verts.ensure_lookup_table()
            fresh = [shell.verts[i] for i in range(previous, len(shell.verts))]
            bmesh.ops.transform(shell, verts=fresh, matrix=part.matrix_world)
        mesh = bpy.data.meshes.new("Fitted coat")
        shell.to_mesh(mesh)
        shell.free()
        mesh.materials.append(self.tone)
        if self.surface is None:
            self.surface = bpy.data.objects.new("Crouch | continuous coat", mesh)
            bpy.context.scene.collection.objects.link(self.surface)
        else:
            previous = self.surface.data
            self.surface.data = mesh
            bpy.data.meshes.remove(previous)
        bpy.context.view_layer.objects.active = self.surface
        mesh.remesh_voxel_size = 0.028
        mesh.use_remesh_preserve_attributes = True
        bpy.ops.object.voxel_remesh()
        mesh = self.surface.data
        bm = bmesh.new()
        bm.from_mesh(mesh)
        smooth = [v for v in bm.verts if v.co.z > 0.31]
        for _ in range(12):
            bmesh.ops.smooth_vert(
                bm,
                verts=smooth,
                factor=0.72,
                use_axis_x=True,
                use_axis_y=True,
                use_axis_z=True,
            )
        bm.to_mesh(mesh)
        bm.free()
        mesh.polygons.foreach_set("use_smooth", np.ones(len(mesh.polygons), dtype=bool))
        # Soften the vertex-colour seam where the stifle meets the flank.
        # Do this on the unified 3-D surface, away from the separate toes.
        colors = mesh.color_attributes[self.pigment_name]
        paint = np.empty((len(colors.data), 4), dtype="f")
        colors.data.foreach_get("color", paint.ravel())
        edges = np.empty((len(mesh.edges), 2), dtype="i")
        mesh.edges.foreach_get("vertices", edges.ravel())
        a = edges.ravel()
        b = edges[:, ::-1].ravel()
        count = np.maximum(1, np.bincount(a, minlength=len(paint)))
        for _ in range(3):
            for ch in range(3):
                neighbors = (
                    np.bincount(a, weights=paint[b, ch], minlength=len(paint)) / count
                )
                paint[:, ch] += 0.56 * (neighbors - paint[:, ch])
        colors.data.foreach_set("color", paint.ravel())
        mesh.update()
