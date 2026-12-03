"""Render the head in isolation with camera-calibrated pupil and eyelid poses."""

import math
import bpy
import bmesh
import numpy as np
from mathutils import Vector, kdtree

# Layout per view: neutral pupil, left/right/up/down, half shut, fully shut.
YAW = (-42, -28, -14, 0, 14, 28, 42)
PITCH = (-16, 0, 16)
EYES = ((0, 0), (-0.074, 0), (0.074, 0), (0, 0.065), (0, -0.065))


def eye_poses(scene, eye_parts):
    globe_data = []
    lids = []
    for eye in (o for o in eye_parts if o.name.startswith("Eye globe")):
        color = eye.data.color_attributes.active_color
        coords = np.array([v.co[:] for v in eye.data.vertices])
        colors = np.array([c.color[:] for c in color.data])
        # Sample the fixed corneal surface in its own coordinates, before turning
        # the neck. A glance moves iris pigment under the highlights and eyelids.
        tree = kdtree.KDTree(len(coords))
        for i, (x, y, z) in enumerate(coords):
            tree.insert((x, 0, z), i)
        tree.balance()
        palette = []
        for dx, dz in EYES:
            if dx == 0 and dz == 0:
                palette.append(colors.astype("f").ravel())
                continue
            indices = [tree.find((x + dx, 0, z - dz))[1] for x, y, z in coords]
            palette.append(colors[indices].astype("f").ravel())
        globe_data.append((color, palette))

        lid = eye.copy()
        lid.data = eye.data.copy()
        scene.collection.objects.link(lid)
        lid.name = "Moving upper eyelid"
        lid.data.materials.clear()
        fur = bpy.data.materials.get("Lid apricot") or bpy.data.materials.new(
            "Lid apricot"
        )
        fur.diffuse_color = (0.90, 0.32, 0.062, 1)
        lid.data.materials.append(fur)
        mesh = bmesh.new()
        mesh.from_mesh(lid.data)
        bmesh.ops.bisect_plane(
            mesh,
            geom=list(mesh.verts) + list(mesh.edges) + list(mesh.faces),
            plane_co=(0, 0, -0.025),
            plane_no=(0.13, 0, 1),
            dist=0.00001,
            clear_inner=True,
        )
        mesh.to_mesh(lid.data)
        mesh.free()
        lid.location.y -= 0.018
        lids.append(lid)
    return globe_data, lids


def bake_faces(scene, head, skin, closed, eye_parts, out, clip):
    skin.hide_render = True
    for obj in scene.objects:
        if obj.parent and obj.parent.name in ("Petting glove", "Yarn ball"):
            obj.hide_render = True
    globe_data, lids = eye_poses(scene, eye_parts)
    for py, pitch in enumerate(PITCH):
        for hx, yaw in enumerate(YAW):
            head.rotation_euler = (
                math.radians(
                    pitch * (0.55 if clip == "Focus" else 1)
                    + (11 if clip == "Focus" else 0)
                ),
                0,
                math.radians(-yaw),
            )
            for e in range(7):
                for attr, colors in globe_data:
                    attr.data.foreach_set("color", colors[e if e < 5 else 0])
                for lid in lids:
                    lid.hide_render = e != 5
                for lid in closed:
                    lid.hide_render = e != 6
                for obj in eye_parts:
                    obj.hide_render = e == 6
                index = (py * len(YAW) + hx) * 7 + e
                scene.render.filepath = str(out / f"{clip}-{index:02}.png")
                bpy.ops.render.render(write_still=True)
    for attr, colors in globe_data:
        attr.data.foreach_set("color", colors[0])
    for lid in lids:
        bpy.data.objects.remove(lid, do_unlink=True)
    skin.hide_render = False
