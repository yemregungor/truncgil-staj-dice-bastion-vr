"""Animation preview for rigged enemies (19). Renders a character's actions from the game camera angle (52 degrees
down, from the front) and from a 3/4 view into PNG frames, plus a turnaround still, and zips each set so a single
file can be staged (Temp/Preview/<name>_<set>.zip); the GIFs are put together outside Blender.
EEVEE with the palette texture (closest filtering); the glow swatches (palette alpha 1) emit, as in the game.
Under Walk the checker floor scrolls at the clip's own walking speed, so foot sliding shows.
Use inside Blender after char_<name>.py:  g = runpy.run_path(anim_preview.py); g["render_clip"](...)."""
import math, os, zipfile
import bpy
from mathutils import Vector

PALETTE = r"C:\Dev\DiceSiege\Assets\_Project\Materials\Palette\T_Palette.png"
OUT = r"C:\Dev\DiceSiege\Temp\Preview"
RES = 360


def look_at(ob, target):
    ob.rotation_euler = (Vector(target) - ob.location).to_track_quat('-Z', 'Y').to_euler()


def preview_material():
    m = bpy.data.materials.get("M_Palette_Preview") or bpy.data.materials.new("M_Palette_Preview")
    m.use_nodes = True
    m.use_backface_culling = True
    nt = m.node_tree
    nt.nodes.clear()
    img = bpy.data.images.get("T_Palette_Preview")
    if img is None:
        img = bpy.data.images.load(PALETTE, check_existing=False)
        img.name = "T_Palette_Preview"
    img.alpha_mode = 'CHANNEL_PACKED'
    tex = nt.nodes.new('ShaderNodeTexImage')
    tex.image = img
    tex.interpolation = 'Closest'
    bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled')
    bsdf.inputs['Roughness'].default_value = 0.85
    mul = nt.nodes.new('ShaderNodeMath')
    mul.operation = 'MULTIPLY'
    mul.inputs[1].default_value = 1.2
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Emission Color'])
    nt.links.new(tex.outputs['Alpha'], mul.inputs[0])
    nt.links.new(mul.outputs[0], bsdf.inputs['Emission Strength'])
    nt.links.new(bsdf.outputs['BSDF'], out.inputs['Surface'])
    return m


def floor_material(square):
    m = bpy.data.materials.get("M_PreviewFloor") or bpy.data.materials.new("M_PreviewFloor")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    co = nt.nodes.new('ShaderNodeTexCoord')
    ck = nt.nodes.new('ShaderNodeTexChecker')
    ck.inputs['Scale'].default_value = 1.0 / square
    ck.inputs['Color1'].default_value = (0.20, 0.22, 0.26, 1)
    ck.inputs['Color2'].default_value = (0.16, 0.18, 0.21, 1)
    bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled')
    bsdf.inputs['Roughness'].default_value = 0.9
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    nt.links.new(co.outputs['Object'], ck.inputs['Vector'])
    nt.links.new(ck.outputs['Color'], bsdf.inputs['Base Color'])
    nt.links.new(bsdf.outputs['BSDF'], out.inputs['Surface'])
    return m


def get_obj(sc, name, data):
    ob = bpy.data.objects.get(name)
    if ob is None:
        ob = bpy.data.objects.new(name, data)
    if ob.name not in sc.collection.objects:
        sc.collection.objects.link(ob)
    return ob


def setup(scene_name, body, square=0.5):
    sc = bpy.data.scenes[scene_name]
    bpy.context.window.scene = sc
    sc.render.engine = 'BLENDER_EEVEE'
    sc.eevee.taa_render_samples = 8
    sc.render.resolution_x = sc.render.resolution_y = RES
    sc.render.resolution_percentage = 100
    sc.render.film_transparent = False
    sc.view_settings.view_transform = 'Standard'
    sc.render.image_settings.file_format = 'PNG'
    w = bpy.data.worlds.get("PreviewWorld") or bpy.data.worlds.new("PreviewWorld")
    w.use_nodes = True
    bg = w.node_tree.nodes.get("Background")
    bg.inputs[0].default_value = (0.045, 0.05, 0.075, 1)
    bg.inputs[1].default_value = 1.2
    sc.world = w
    ld = bpy.data.lights.get("PreviewSun") or bpy.data.lights.new("PreviewSun", 'SUN')
    ld.energy = 3.2
    ld.angle = math.radians(8)
    sun = get_obj(sc, "PreviewSun", ld)
    sun.rotation_euler = (math.radians(50), 0, math.radians(-30))
    fm = bpy.data.meshes.get("PreviewFloor")
    if fm is None:
        import bmesh
        bm = bmesh.new()
        bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=6.0)
        fm = bpy.data.meshes.new("PreviewFloor")
        bm.to_mesh(fm)
        bm.free()
    floor = get_obj(sc, "PreviewFloor", fm)
    floor.data.materials.clear()
    floor.data.materials.append(floor_material(square))
    body.data.materials[0] = preview_material()
    cams = {}
    for n in ("CamGame", "CamSide"):
        cd = bpy.data.cameras.get(n) or bpy.data.cameras.new(n)
        cd.type = 'ORTHO'
        cams[n] = get_obj(sc, n, cd)
    return sc, floor, cams


def aim(cams, target=(0, 0, 0.95), scale=2.6):
    t = Vector(target)
    g, s = cams["CamGame"], cams["CamSide"]
    g.location = t + 12 * Vector((0, -math.cos(math.radians(52)), math.sin(math.radians(52))))
    az, el = math.radians(55), math.radians(15)
    s.location = t + 12 * Vector((-math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el)))
    for c in (g, s):
        look_at(c, t)
        c.data.ortho_scale = scale


def render_clip(sc, rig, floor, cams, action, frames, loop, tag, speed=0.0, hold=0, target=(0, 0, 0.95), scale=2.6):
    """Renders frames 0..frames-1 (loop) or 0..frames + hold copies of the last one; returns the zip path."""
    rig.animation_data.action = bpy.data.actions[action]
    aim(cams, target, scale)
    folder = os.path.join(OUT, tag)
    os.makedirs(folder, exist_ok=True)
    for f in os.listdir(folder):
        if f.startswith(action + "_"):
            os.remove(os.path.join(folder, f))
    count = frames if loop else frames + 1 + hold
    files = []
    for i in range(count):
        sc.frame_set(min(i, frames))
        floor.location.y = speed * i / sc.render.fps
        for v, cam in cams.items():
            sc.camera = cam
            path = os.path.join(folder, "%s_%s_%03d.png" % (action, v, i))
            sc.render.filepath = path
            bpy.ops.render.render(write_still=True)
            files.append(path)
    zp = os.path.join(OUT, "%s_%s.zip" % (tag, action))
    with zipfile.ZipFile(zp, "w", zipfile.ZIP_DEFLATED) as z:
        for p in files:
            z.write(p, os.path.basename(p))
    return zp


def turnaround(sc, rig, cams, action, frame, tag, target=(0, 0, 0.85), scale=2.1, size=(420, 560)):
    """Four stills (front, 3/4 front-right, left side, back) of one pose, zipped."""
    rig.animation_data.action = bpy.data.actions[action]
    sc.frame_set(frame)
    cam = cams["CamSide"]
    old = (sc.render.resolution_x, sc.render.resolution_y)
    sc.render.resolution_x, sc.render.resolution_y = size
    sc.camera = cam
    cam.data.ortho_scale = scale
    t = Vector(target)
    files = []
    for name, az, el in (("front", 0, 8), ("q34", -40, 18), ("left", 90, 5), ("back", 180, 12), ("top", 0, 52)):
        a, e = math.radians(az), math.radians(el)
        cam.location = t + 12 * Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)))
        look_at(cam, t)
        path = os.path.join(OUT, tag, "turn_%s.png" % name)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        sc.render.filepath = path
        bpy.ops.render.render(write_still=True)
        files.append(path)
    sc.render.resolution_x, sc.render.resolution_y = old
    zp = os.path.join(OUT, "%s_turn.zip" % tag)
    with zipfile.ZipFile(zp, "w", zipfile.ZIP_DEFLATED) as z:
        for p in files:
            z.write(p, os.path.basename(p))
    return zp
