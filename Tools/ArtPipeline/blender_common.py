"""Shared helpers for DiceSiege Blender scripts (run with the bpy module, headless).
Coordinates are written in UNITY space (x right, y up, z forward) and converted here.
Measured (16): with the export settings below, Blender (bx, by, bz) arrives in Unity as (-bx, bz, -by).
So Unity u maps to Blender b = A^T u with A = [[-1,0,0],[0,0,1],[0,-1,0]] (a reflection, det -1):
geometry built through it is mirrored in Blender, therefore faces are reversed once in to_object()."""
import json, math, os
import bpy, bmesh
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
PALETTE = json.load(open(os.path.join(HERE, "palette.json")))
FAMILY_ROW = {f["name"]: f["row"] for f in PALETTE["families"]}
STEPS = PALETTE["steps"]
ROWS = len(PALETTE["families"])


def swatch_uv(family, step):
    row = FAMILY_ROW[family]
    return ((step + 0.5) / STEPS, 1.0 - (row + 0.5) / ROWS)


A = Matrix(((-1, 0, 0), (0, 0, 1), (0, -1, 0)))      # Blender -> Unity
AT = A.transposed()                                     # Unity -> Blender


def P(ux, uy, uz):
    return AT @ Vector((ux, uy, uz))


def unity_linear(rx=0.0, ry=0.0, rz=0.0, scale=(1.0, 1.0, 1.0)):
    """Unity Euler (degrees, Z then X then Y like Quaternion.Euler) + scale, as a 4x4 Blender-space linear part."""
    r = (Matrix.Rotation(math.radians(ry), 3, 'Y') @ Matrix.Rotation(math.radians(rx), 3, 'X') @
         Matrix.Rotation(math.radians(rz), 3, 'Z'))
    m = AT @ r @ Matrix.Diagonal(scale) @ A
    return m.to_4x4()


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


class Builder:
    """Accumulates geometry for one exported object into a single bmesh, painting faces with palette swatches."""

    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")

    def _paint_new(self, before, family, step):
        u, v = swatch_uv(family, step)
        for f in self.bm.faces:
            if f not in before:
                for l in f.loops:
                    l[self.uv].uv = (u, v)

    def box(self, center, size, family, step, bevel=0.03, rot_y_deg=0.0, rot_x_deg=0.0, rot_z_deg=0.0):
        """center/size in Unity coords (size = full extents). Rotations are Unity-space Euler degrees (applied Z, X, Y)."""
        before = set(self.bm.faces)
        m = Matrix.Translation(P(*center)) @ unity_linear(rot_x_deg, rot_y_deg, rot_z_deg, size)
        res = bmesh.ops.create_cube(self.bm, size=1.0, matrix=m)
        verts = res["verts"]
        if bevel > 0:
            edges = {e for vtx in verts for e in vtx.link_edges}
            bmesh.ops.bevel(self.bm, geom=list(edges), offset=min(bevel, 0.45 * min(size)), segments=1,
                            affect='EDGES', profile=0.5, clamp_overlap=True)
        self._paint_new(before, family, step)

    def cyl(self, center, radius, height, family, step, segments=8, radius_top=None, rot_x_deg=0.0, rot_z_deg=0.0):
        """Vertical cylinder / cone, center = middle of the height, Unity coords."""
        before = set(self.bm.faces)
        r2 = radius if radius_top is None else radius_top
        # the cone is built along local Blender Z, which A maps to Unity +Y
        m = Matrix.Translation(P(*center)) @ unity_linear(rot_x_deg, 0.0, rot_z_deg)
        bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=segments,
                              radius1=radius, radius2=r2, depth=height, matrix=m)
        self._paint_new(before, family, step)

    def to_object(self, flat=True, material="M_Palette"):
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=1e-5)
        bmesh.ops.reverse_faces(self.bm, faces=list(self.bm.faces), flip_multires=False)
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        self.bm.free()
        for p in me.polygons:
            p.use_smooth = not flat
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        mat = bpy.data.materials.get(material) or bpy.data.materials.new(material)
        me.materials.append(mat)
        return ob


def export_fbx(path, objects=None):
    if objects is not None:
        bpy.ops.object.select_all(action='DESELECT')
        for o in objects:
            o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=objects is not None, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
                             bake_space_transform=True, object_types={'MESH', 'ARMATURE', 'EMPTY'},
                             mesh_smooth_type='FACE', use_mesh_modifiers=True, add_leaf_bones=False,
                             bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, path_mode='STRIP')


def tri_count(objs):
    n = 0
    for o in objs:
        for p in o.data.polygons:
            n += len(p.vertices) - 2
    return n
