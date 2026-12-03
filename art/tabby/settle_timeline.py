"""Save the exact displayed coat and its editable pose controls on a Blender timeline."""

from pathlib import Path

import bpy
import numpy as np


class Timeline:
    def __init__(self, path):
        self.path = Path(path).resolve()
        self.coats = []
        self.deformation = {}

    def capture(self, frame, rig, head, eye_objects):
        self.coats.append(rig.surface.data.copy())
        for obj in [rig.tail, rig.parts["trunk"]]:
            coords = np.empty(len(obj.data.vertices) * 3, dtype="f")
            obj.data.vertices.foreach_get("co", coords)
            self.deformation.setdefault(obj, []).append(coords)
        camera = bpy.context.scene.camera
        camera.keyframe_insert(data_path="location", frame=frame)
        camera.data.keyframe_insert(data_path="ortho_scale", frame=frame)
        for obj in [head, *rig.parts.values()]:
            obj.keyframe_insert(data_path="scale", frame=frame)
            obj.keyframe_insert(data_path="location", frame=frame)
            key = (
                "rotation_quaternion"
                if obj.rotation_mode == "QUATERNION"
                else "rotation_euler"
            )
            obj.keyframe_insert(data_path=key, frame=frame)
        for obj in eye_objects:
            obj.hide_viewport = obj.hide_render
            for key in ("hide_render", "hide_viewport"):
                obj.keyframe_insert(data_path=key, frame=frame)

    def save(self, rig, original):
        scene = bpy.context.scene
        frames = len(self.coats)
        scene.frame_start, scene.frame_end, scene.render.fps = 1, frames, 14
        source = bpy.data.collections.new("Pose controls | unhide to edit limbs")
        scene.collection.children.link(source)
        for name, obj in rig.parts.items():
            if name.startswith("paw"):
                continue
            for collection in list(obj.users_collection):
                collection.objects.unlink(obj)
            source.objects.link(obj)
            obj.hide_render = obj.hide_viewport = False
        source.hide_render = source.hide_viewport = True
        baked = bpy.data.collections.new("Fitted coat | one surface per pose")
        scene.collection.children.link(baked)
        for i, mesh in enumerate(self.coats, 1):
            obj = bpy.data.objects.new(f"Coat | {i:02}", mesh)
            baked.objects.link(obj)
            for frame, hidden in [(0, True), (i, False), (i + 1, True)]:
                obj.hide_render = obj.hide_viewport = hidden
                for key in ("hide_render", "hide_viewport"):
                    obj.keyframe_insert(data_path=key, frame=frame)
        rig.surface.hide_render = rig.surface.hide_viewport = True
        original.hide_render = original.hide_viewport = True
        for obj, poses in self.deformation.items():
            obj.shape_key_add(name="Basis")
            keys = obj.data.shape_keys
            keys.use_relative = False
            for i, coords in enumerate(poses, 1):
                block = obj.shape_key_add(name=f"Pose {i:02}")
                block.interpolation = "KEY_LINEAR"
                block.data.foreach_set("co", coords)
                keys.eval_time = block.frame
                keys.keyframe_insert(data_path="eval_time", frame=i)
        for parent in ("Petting glove", "Yarn ball"):
            for obj in bpy.data.objects[parent].children:
                obj.hide_viewport = True
        for obj in scene.objects:
            if obj.hide_render and not obj.animation_data:
                obj.hide_viewport = True
        for i, name in [
            (1, "Stand"),
            (7, "Tuck hind paws"),
            (16, "Plant forepaws"),
            (23, "Wrap tail"),
            (31, "Lower chin"),
            (40, "Rest"),
        ]:
            scene.timeline_markers.new(name, frame=i)
        scene.frame_set(1)
        self.path.parent.mkdir(exist_ok=True, parents=True)
        bpy.context.preferences.filepaths.save_version = 0
        bpy.ops.wm.save_as_mainfile(filepath=str(self.path), compress=True, copy=True)
