"""Run inside Blender on the exported 40-frame settle.blend."""

import bpy
import numpy as np
from mathutils.bvhtree import BVHTree


def world_vertices(obj, graph):
    evaluated = obj.evaluated_get(graph)
    matrix = np.array(evaluated.matrix_world)
    coords = np.empty(len(evaluated.data.vertices) * 3, dtype="f")
    evaluated.data.vertices.foreach_get("co", coords)
    return coords.reshape(-1, 3) @ matrix[:3, :3].T + matrix[:3, 3]


def coat_coordinates(mesh):
    attr = mesh.attributes["Tabby back | material coordinates"]
    coords = np.empty((len(mesh.vertices), 3), dtype="f")
    attr.data.foreach_get("vector", coords.ravel())
    return coords * np.array([272, -244, 1]) + np.array([-0.5, 243.5, 0])


scene = bpy.context.scene
assert scene.frame_end == 40
# Hidden authoring controls must participate in dependency graph evaluation.
bpy.data.collections["Pose controls | unhide to edit limbs"].hide_viewport = False
# Choose the same four fur landmarks on the near flank in material space.
# Test the exported visible coat against the moving skin in the middle poses.
scene.frame_set(scene.frame_end)
trunk = bpy.data.objects["trunk"]
bind_uv = coat_coordinates(trunk.data)
body = world_vertices(trunk, bpy.context.evaluated_depsgraph_get())
near = np.flatnonzero((body[:, 1] < -0.57) & (bind_uv[:, 2] > 0.85))
marks = [
    near[np.argmin(np.linalg.norm(bind_uv[near, :2] - point, axis=1))]
    for point in ((55, 140), (66, 139), (73, 126), (77, 156))
]
start_paws, planted = {}, {}
for frame in range(1, scene.frame_end + 1):
    scene.frame_set(frame)
    graph = bpy.context.evaluated_depsgraph_get()
    for i, landing in enumerate((17, 24, 14, 27)):
        for part in ("thigh", "shin", "paw"):
            obj = bpy.data.objects[f"{part}{i}"]
            points = world_vertices(obj, graph)
            assert points[:, 2].min() >= -0.002, (frame, obj.name, "crossed floor")
            if part == "paw":
                assert not obj.hide_render
                local = points - points[0]
                assert np.allclose(local, start_paws.setdefault(i, local), atol=1e-5), (
                    frame,
                    i,
                    "pad changed",
                )
                if frame >= landing:
                    assert np.allclose(
                        points, planted.setdefault(i, points), atol=1e-5
                    ), (frame, i, "foot slid")
    if 17 <= frame <= 31:  # Includes desktop poses 5 through 13.
        body = world_vertices(trunk, graph)
        coat = bpy.data.objects[f"Coat | {frame:02}"]
        surface = BVHTree.FromObject(coat, graph)
        painted = coat_coordinates(coat.data)
        for mark in marks:
            _, _, face, gap = surface.find_nearest(body[mark])
            uv = painted[list(coat.data.polygons[face].vertices)].mean(axis=0)
            assert gap < 0.055 and uv[2] > 0.7, (frame, mark, "missing flank surface")
            assert np.linalg.norm(uv[:2] - bind_uv[mark, :2]) < 2.5, (
                frame,
                mark,
                "stripe moved on coat",
            )
        # The thigh must not make a second hump on the rear/dorsal skyline.
        angles = np.linspace(0, np.pi / 2, 9)
        camera = np.array(scene.camera.matrix_world)
        normals = np.outer(np.cos(angles), camera[:3, 0]) + np.outer(
            np.sin(angles), camera[:3, 1]
        )
        outline = (body @ normals.T).max(axis=0)
        for rear in ("thigh0", "thigh2"):
            leg = world_vertices(bpy.data.objects[rear], graph)
            excess = (
                ((leg @ normals.T).max(axis=0) - outline)
                * 272
                / scene.camera.data.ortho_scale
            )
            assert excess.max() < 1.5, (frame, rear, "protrudes through back")
    tail = world_vertices(bpy.data.objects["Tail | root to tip"], graph)
    assert tail[:, 2].min() >= -0.002, (frame, "tail coat crossed floor")
    rings = tail[:-1].reshape(-1, 32, 3)
    centers = rings.mean(axis=1)
    radii = np.linalg.norm(rings - centers[:, None], axis=2)
    # Six interpolated sections per link, followed by the rounded end cap.
    lengths = np.linalg.norm(np.diff(centers[:43:6], axis=0), axis=1)
    if frame == 1:
        bind_radii, bind_lengths = radii, lengths
    assert np.allclose(radii, bind_radii, atol=1e-5), (frame, "pinched tail")
    assert np.allclose(lengths, bind_lengths, atol=1e-5), (frame, "stretched tail")
print(
    "PASS: stable flank markings and a continuous back outline across desktop poses 5 to 13"
)
print(
    "PASS: four rigid paws, planted contacts, elbow and hock clearance, seven tail links and stable fur cross-sections on all 40 frames"
)
