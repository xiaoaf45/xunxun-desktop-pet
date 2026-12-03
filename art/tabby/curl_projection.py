"""Project anatomic landmarks through Blender's camera for the painted resting pose."""

from pathlib import Path

import bpy
import numpy as np


class CurlProjection:
    def __init__(self, directory, head, rig):
        self.directory = Path(directory) / "curl-projection"
        self.directory.mkdir(parents=True, exist_ok=True)
        self.back_points = rig.back.landmarks
        self.parts = {
            "head": [
                o
                for o in head.children
                if o.name.startswith(("Head | rounded", "Ear |", "Nose |"))
            ],
            "body": [rig.parts["trunk"]],
            "feet": [rig.parts["paw1"], rig.parts["paw3"]],
            "tail": [rig.tail],
        }

    def record(self, index, camera):
        bpy.context.view_layer.update()
        view = np.array(camera.matrix_world.inverted())
        scale = 272 / camera.data.ortho_scale
        landmarks = {}
        for name, objects in self.parts.items():
            points = []
            for obj in objects:
                coords = np.empty((len(obj.data.vertices), 3), dtype="f")
                obj.data.vertices.foreach_get("co", coords.ravel())
                if name == "tail":
                    rings = coords[:-1].reshape(-1, 32, 3)
                    coords = np.vstack((rings.mean(axis=1)[:43:6], coords[-1]))
                else:
                    if name == "body":
                        coords = coords[self.back_points]
                    coords = coords[:: max(1, len(coords) // 64)]
                matrix = view @ np.array(obj.matrix_world)
                local = coords @ matrix[:3, :3].T + matrix[:3, 3]
                points.extend(
                    np.column_stack(
                        (135.5 - scale * local[:, 0], 121.5 - scale * local[:, 1])
                    )
                )
            landmarks[name] = np.array(points, dtype="f")
        np.savez(self.directory / f"pose-{index:02}.npz", **landmarks)
