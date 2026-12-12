"""After Frostline > Export Blender catalogue, run Blender in background with this script."""
from pathlib import Path
import math
import struct
import sys

import bpy
import numpy as np
from mathutils import Vector

if not bpy.app.background:
    raise RuntimeError("Use blender --background --factory-startup --python Art/assemble_catalogue.py")

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
builds = Path(args[0]).resolve() if args else Path(__file__).resolve().parents[1] / "Builds"
directory = builds / "AlpineMeshes"
files = (directory / "catalogue.txt").read_text(encoding="utf-8-sig").splitlines()
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.name = "Frostline  /  Alpine workshop"
scene.view_settings.view_transform = 'Standard'
scene.unit_settings.system = 'METRIC'
material = bpy.data.materials.new("Frostline • Snowlight")
material.use_nodes = True
tree = material.node_tree
paint = tree.nodes.new("ShaderNodeVertexColor")
paint.layer_name = 'Alpine'
paint.location = (-480, 180)
surface = tree.nodes.get("Principled BSDF")
tree.links.new(paint.outputs['Color'], surface.inputs['Base Color'])
surface.inputs['Roughness'].default_value = .68


def read_mesh(path, label):
    # Unity +Z downhill corresponds to Blender -Y, +Y height corresponds to +Z.
    def convert(v):
        result = v[:, (0, 2, 1)].copy()
        result[:, 1] *= -1
        return result

    with path.open("rb") as f:
        magic, n, k = struct.unpack("<4sii", f.read(12))
        if magic != b'FLM1' or n <= 0 or k <= 0 or k % 3 or path.stat().st_size != 12 + n*28 + k*4:
            raise ValueError(path)
        data = np.fromfile(f, dtype=[("v", "<f4", 3), ("n", "<f4", 3), ("c", "u1", 4)], count=n)
        indices = np.fromfile(f, dtype="<i4", count=k)
    if indices.min() < 0 or indices.max() >= n:
        raise ValueError(path)
    # Weld duplicate samples along the triangle grid. Store the authored normals and
    # colours on corners so painting seams survive editing, even on hard edges.
    points = convert(data["v"])
    _, unique, remap = np.unique(points.round(6), axis=0, return_index=True, return_inverse=True)
    welded = remap.reshape(-1)[indices].astype(np.int32)
    tris = welded.reshape(-1, 3)
    if (tris == np.roll(tris, 1, axis=1)).any():
        raise ValueError("Welding collapsed a triangle in " + label)
    mesh = bpy.data.meshes.new(label)
    mesh.vertices.add(len(unique))
    mesh.vertices.foreach_set("co", points[unique].ravel())
    mesh.loops.add(k)
    mesh.loops.foreach_set("vertex_index", welded)
    mesh.polygons.add(k // 3)
    mesh.polygons.foreach_set("loop_start", np.arange(0, k, 3, dtype=np.int32))
    mesh.polygons.foreach_set("use_smooth", np.ones(k // 3, dtype=bool))
    mesh.update(calc_edges=True)
    colors = mesh.color_attributes.new(name="Alpine", type='BYTE_COLOR', domain='CORNER')
    colors.data.foreach_set("color_srgb", (data["c"][indices].astype(np.float32)/255).ravel())
    mesh.normals_split_custom_set(convert(data["n"])[indices])
    mesh.materials.append(material)
    return mesh


def collection(label):
    group = bpy.data.collections.new(label)
    scene.collection.children.link(group)
    return group


def put(group, mesh, xyz, yaw=0):
    item = bpy.data.objects.new(mesh.name, mesh)
    group.objects.link(item)
    item.location = xyz
    item.rotation_euler.z = math.radians(yaw)
    return item


meshes = {}
for filename in files:
    path = directory / filename
    source, key = path.stem.split("-", 1)
    meshes[source, key] = read_mesh(path, source + " · " + key)

rider = collection("01  Skier and rescue sled")
animals = collection("02  New companions")
kit = collection("03  Alternate equipment")
alpine = collection("04  Source characters")
resort = collection("05  Trail scenery")
near = collection("06  Alpine near")
far = collection("07  Alpine far")
for (source, key), mesh in sorted(meshes.items()):
    if source == 'RidingKit' or source == 'Outfit':
        alternate = source == 'Outfit'
        x, y = (5, 7) if alternate else (0, 0)
        if key == 'RescueSled':
            x += 5
        if key == 'RaceSeatedLegs':
            y += 2
        put(kit if alternate else rider, mesh, (x, y, 0))
    elif source == 'Companions':
        if key == "RescueSled":
            put(kit, mesh, (10, 7, 0))
        elif key == "BearPaw":
            for side in [-1, 1]:
                for y in [-.487, .526]:
                    put(animals, mesh, (2.3+side*.373, y, .171))
        elif key == "BirdFin":
            for side in [-1, 1]:
                put(animals, mesh, (-2.3+side*.366, 0, .31), yaw=180 if side < 0 else 0)
        elif key.startswith("Bear"):
            put(animals, mesh, (2.3, -.8, .83) if key.endswith("Head") else (2.3, 0, 0))
        else:
            put(animals, mesh, (-2.3, -.75, .45) if key.endswith("Head") else (-2.3, 0, 0))
    elif source == 'Scenery':
        i = len(resort.objects)
        put(resort, mesh, ((i % 5-2)*16, 38+(i//5)*10, 0))
    elif source == 'AlpineCollection':
        if key.endswith(("Near", "Far")):
            group = near if key.endswith("Near") else far
            i = len(group.objects)
            put(group, mesh, ((i-4)*9, 17 if group == near else 26, 0))
        elif key == "Racer":
            put(alpine, mesh, (0, 7, 0))
        else:
            bird = key.startswith("Bird")
            x = -2.3 if bird else -5
            dx, y, z = 0, 0, .05 if bird else 0
            if "Arm" in key:
                dx, y, z = (.36, -.12, .59) if bird else (.58, 0, 1.66)
            elif "Foot" in key:
                dx, y, z = (.16, .56, .16) if bird else (.27, 0, .7)
            put(alpine, mesh, (x + (-dx if key.endswith("L") else dx), 7+y, z))
    else:
        raise ValueError(source)

if any(m.users == 0 for m in meshes.values()):
    raise ValueError("An asset is missing from the layout")
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type != 'VIEW_3D':
            continue
        view = area.spaces.active
        view.shading.color_type = 'VERTEX'
        view.shading.light = 'STUDIO'
        view.overlay.show_floor = False
        view.overlay.show_axis_x = view.overlay.show_axis_y = False
        view.overlay.show_cursor = False
        view.region_3d.view_location = (1, 0, .81)
        view.region_3d.view_rotation = Vector((.38, -1, .27)).to_track_quat('Z', 'Y')
        view.region_3d.view_distance = 10.4

# Front-row portrait. The collections behind it stay visible for editing.
bpy.context.view_layer.update()
for group in (kit, alpine, resort, near, far):
    group.hide_render = True
    bpy.context.view_layer.layer_collection.children[group.name].hide_viewport = True
for piece in rider.objects:
    if piece.name.endswith(("RescueSled", "RaceSeatedLegs")):
        piece.hide_render = True
        if piece.name.endswith("RaceSeatedLegs"):
            piece.hide_set(True)
studio = collection("08  Portrait studio")
world = scene.world = bpy.data.worlds.new("Blue hour")
world.use_nodes = True
background = world.node_tree.nodes.get('Background')
background.inputs["Color"].default_value = (.52, .7, 1, 1)
background.inputs["Strength"].default_value = .52
floor = bpy.data.meshes.new("Studio floor")
floor.from_pydata([(-150, -150, 0), (150, -150, 0), (150, 150, 0), (-150, 150, 0)], [], [(0,1,2,3)])
backdrop = bpy.data.materials.new("Powder blue")
backdrop.diffuse_color = (.54,.74,.87,1)
floor.materials.append(backdrop)
put(studio, floor, (0,0,0))


def point(data, at, aim):
    obj = put(studio, data, at)
    obj.rotation_euler = (Vector(aim)-obj.location).to_track_quat('-Z','Y').to_euler()
    return obj


def softbox(name, at, power, width, color):
    light = bpy.data.lights.new(name, 'AREA')
    light.energy = power
    light.shape = 'DISK'
    light.size = width
    light.color = color
    return point(light, at, (0, 0, .55))


softbox("Sunrise", (-4,-3,7), 580, 3.4, (1,.84,.67))
softbox("Glacier", (2,3,4), 810, 3.2, (.60,.85,1))
softbox("Bounce", (4,-4,3), 190, 5, (.72,.84,1))
camera = bpy.data.cameras.new("Team portrait")
camera.lens = 50
scene.camera = point(camera, (3.8,-10.4,3.35), (0,0,.67))
scene.render.engine = 'CYCLES'
scene.cycles.samples = 24
scene.cycles.use_denoising = True
scene.render.resolution_x = 1800
scene.render.resolution_y = 880
scene.view_settings.view_transform = 'AgX'
scene.view_settings.look = 'AgX - Medium High Contrast'
studio.hide_viewport = True

print(len(meshes), "unique meshes,", sum(len(m.polygons) for m in meshes.values()), "triangles")
bpy.ops.wm.save_as_mainfile(filepath=str(builds / "Frostline_HighPoly.blend"), compress=True)
