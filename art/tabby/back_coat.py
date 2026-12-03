"""Continuous shoulder-to-rump skin and its material coordinates for the curl rig."""

import bpy
import numpy as np
from mathutils.bvhtree import BVHTree


def smooth(a, b, value):
    t = np.clip((value - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


# Standing body axes (spine, near side, dorsal) in the portrait sculpt.
BIND_AXES = np.array([[0.828, 0.561, 0.0], [0.561, -0.828, 0.0], [0.0, 0.0, 1.0]])
BIND_CENTER = np.array([-0.046, -0.035, 1.34])
BIND_RADII = np.array([1.27, 0.62, 0.68])
TURN = np.radians(62.0)


def turn(d, amount):
    axial, side, up = d.T
    c, s = np.cos(amount), np.sin(amount)
    return np.column_stack((c * axial + s * up, side, -s * axial + c * up))


def curled(d):
    # One convex lumbar arch continues under the shoulder. The low points sit
    # on the folded thighs; the upper section has room for the rib cage.
    axial, side, up = d.T
    front = 1 - smooth(-0.82, 0.44, axial)
    hind = smooth(-0.20, 0.57, axial)
    waist = np.exp(-(((axial - 0.06) / 0.48) ** 2))
    ventral = np.maximum(-up, 0)
    return np.column_stack(
        (
            -0.008 + 1.26 * axial - 0.20 * up,
            -0.42
            + 0.25 * axial
            + 0.12 * front
            - 0.16 * hind
            - (0.75 - 0.14 * front + 0.18 * hind) * side,
            0.85
            + 0.087 * axial
            + (0.885 + 0.11 * axial + 0.082 * up) * up
            + (0.09 + 0.31 * front + 0.13 * waist) * ventral**2,
        )
    )


COAT_COORDS = "Tabby back | material coordinates"


def chart_material(original, chart):
    material = original.copy()
    material.name = "Crouch | continuous tabby pelt"
    h, w = chart.shape[:2]
    im = bpy.data.images.new(
        "Tabby pelt | shoulder to rump", width=w, height=h, alpha=False
    )
    im.colorspace_settings.name = "sRGB"
    # Pack the original sRGB chart with the editable scene.
    rgba = np.empty((h, w, 4), dtype="f")
    rgba[:, :, :3] = chart[::-1] / 255
    rgba[:, :, 3] = 1
    im.pixels.foreach_set(rgba.ravel())
    im.pack()
    nodes = material.node_tree.nodes
    links = material.node_tree.links
    base = nodes.get("Principled BSDF").inputs["Base Color"]
    original_color = base.links[0].from_socket
    coords = nodes.new("ShaderNodeAttribute")
    coords.attribute_name = COAT_COORDS
    separate = nodes.new("ShaderNodeSeparateXYZ")
    links.new(coords.outputs["Vector"], separate.inputs[0])
    texture = nodes.new("ShaderNodeTexImage")
    texture.image = im
    texture.extension = "EXTEND"
    links.new(coords.outputs["Vector"], texture.inputs["Vector"])
    mix = nodes.new("ShaderNodeMixRGB")
    links.new(separate.outputs["Z"], mix.inputs[0])
    links.new(original_color, mix.inputs[1])
    links.new(texture.outputs["Color"], mix.inputs[2])
    # Soft self-occlusion where the rib cage rests above a flexed leg.
    ao = nodes.new("ShaderNodeAmbientOcclusion")
    ao.inputs["Distance"].default_value = 0.36
    ao.samples = 12
    links.new(mix.outputs[0], ao.inputs["Color"])
    shade = nodes.new("ShaderNodeMixRGB")
    shade.inputs[0].default_value = 0.30
    links.new(mix.outputs[0], shade.inputs[1])
    links.new(ao.outputs["Color"], shade.inputs[2])
    links.new(shade.outputs[0], base)
    return material


class BackCoat:
    def __init__(self, vertices, mesh, material, chart, undercoat):
        self.undercoat = undercoat
        self.pigment_name = mesh.color_attributes[0].name
        local = (vertices - BIND_CENTER) @ BIND_AXES.T / BIND_RADII
        self.radius = np.linalg.norm(local, axis=1)[:, None]
        self.chart = local / self.radius
        rolled = turn(self.chart, TURN)
        rolled[:, 1] = abs(rolled[:, 1])
        x, y, z = curled(rolled).T
        self.uv = np.column_stack(
            (
                (107.33 - 58.25 * x + 0.5) / 272,
                1 - (205.50 - 58.25 * (0.1338 * y + 0.9910 * z) + 0.5) / 244,
            )
        )
        self.dorsal = smooth(-0.78, -0.12, self.chart[:, 0]) * (
            0.72 + 0.28 * smooth(-0.8, -0.26, self.chart[:, 2])
        )
        self.landmarks = np.flatnonzero(
            (rolled[:, 0] > -0.05)
            & (rolled[:, 0] < 0.88)
            & (self.chart[:, 1] > 0.16)
            & (rolled[:, 2] > -0.25)
        )
        self.material = chart_material(material, chart)
        coords = mesh.attributes.new(COAT_COORDS, "FLOAT_VECTOR", "POINT")
        coords.data.foreach_set(
            "vector", np.column_stack((self.uv, self.dorsal)).astype("f").ravel()
        )
        mesh.materials[0] = self.material
        mesh.calc_loop_triangles()
        self.triangles = np.asarray(
            [tri.vertices[:] for tri in mesh.loop_triangles], dtype=np.int32
        )

    def pose(self, fold, spine):
        # Shoulder stays over its bearing foreleg while the pelvis settles.
        local = fold - 0.80 * (1 - smooth(-0.8, 0.30, self.chart[:, 0])) * fold * (
            1 - fold
        )
        d = turn(self.chart, TURN * local)
        standing = BIND_CENTER + (d * self.radius * BIND_RADII) @ BIND_AXES
        return (1 - local[:, None]) * spine(standing) + local[:, None] * curled(d)

    def hip(self, bind, fold, spine):
        # Hip sockets lie inside the rib-to-rump envelope. Keeping them at
        # standing width while the pelvis turns pushes the femoral head through
        # the back. Keep both hip joints inside the same folded body coordinates.
        local = (bind - BIND_CENTER) @ BIND_AXES.T / BIND_RADII
        local[1] *= 0.38
        local[2] = 0.60 * local[2] + 0.065
        seated = curled(local[None, :])[0]
        # The thicker folded coat moves toward the camera; its supporting
        # joint stays at pelvic depth beneath the muscle and fur.
        hind = smooth(-0.20, 0.57, local[0])
        seated[1] += hind * (0.16 + 0.18 * local[1])
        return (1 - fold) * spine(bind) + fold * seated

    def bind_surface(self, mesh, body):
        # Voxel union at the legs changes topology. Sample the one posed skin
        # *after* union so a projecting stifle cannot introduce a second set of
        # stripes. Barycentric interpolation follows the same material vertices.
        tree = BVHTree.FromPolygons(body, self.triangles, all_triangles=True)
        xyz = np.empty((len(mesh.vertices), 3), dtype="f")
        mesh.vertices.foreach_get("co", xyz.ravel())
        hits = [tree.find_nearest(pt) for pt in xyz]
        cp = np.asarray([h[0][:] for h in hits])
        tri = self.triangles[[h[2] for h in hits]]
        dist = np.asarray([h[3] for h in hits])
        a, b, c = body[tri].transpose(1, 0, 2)
        e = b - a
        f = c - a
        offset = cp - a

        def dot(a, b):
            return (a * b).sum(axis=1)

        ee, ef, ff = dot(e, e), dot(e, f), dot(f, f)
        de, df = dot(offset, e), dot(offset, f)
        den = np.maximum(ee * ff - ef * ef, 1e-14)
        u = (ff * de - ef * df) / den
        v = (ee * df - ef * de) / den
        factors = np.column_stack((1 - u - v, u, v))
        uv = (factors[:, :, None] * self.uv[tri]).sum(axis=1)
        dorsal = (factors * self.dorsal[tri]).sum(axis=1)
        contact = (1 - smooth(0.045, 0.24, dist)) * smooth(0.24, 0.54, xyz[:, 2])
        # Continue the chest's cream bib through the shoulder seam, retaining
        # the original leg cuffs on the free part of each limb.
        fur = mesh.color_attributes[self.pigment_name]
        colors = np.empty((len(xyz), 4), dtype="f")
        fur.data.foreach_get("color", colors.ravel())
        sternum = (factors[:, :, None] * self.undercoat[tri]).sum(axis=1)
        colors[:, :3] += contact[:, None] * (sternum - colors[:, :3])
        fur.data.foreach_set("color", colors.ravel())
        weight = dorsal * contact
        attr = mesh.attributes.get(COAT_COORDS) or mesh.attributes.new(
            COAT_COORDS, "FLOAT_VECTOR", "POINT"
        )
        attr.data.foreach_set(
            "vector", np.column_stack((uv, weight)).astype("f").ravel()
        )
