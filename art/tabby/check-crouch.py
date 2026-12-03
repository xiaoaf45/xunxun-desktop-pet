"""Run inside Blender on the exported 40-frame settle.blend."""

import bpy
import numpy as np


def world_vertices(obj, graph):
    evaluated = obj.evaluated_get(graph)
    matrix = np.array(evaluated.matrix_world)
    coords = np.empty(len(evaluated.data.vertices) * 3, dtype="f")
    evaluated.data.vertices.foreach_get("co", coords)
    return coords.reshape(-1, 3) @ matrix[:3, :3].T + matrix[:3, 3]


scene = bpy.context.scene
assert scene.frame_end == 40
# Hidden authoring controls must participate in dependency graph evaluation.
bpy.data.collections["Pose controls | unhide to edit limbs"].hide_viewport = False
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
    "PASS: four rigid paws, planted contacts, elbow and hock clearance, seven tail links and stable fur cross-sections on all 40 frames"
)
