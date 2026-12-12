"""Build the mobile scenery catalogue from the purchased/downloaded project ZIPs in Blender."""
from pathlib import Path
import tempfile
import zipfile

import bpy
from mathutils import Vector

project = Path(__file__).resolve().parents[1]
packs = project / 'Builds/ThirdPartyAssets'
destination = project / 'Assets/Resources/ResortScenery.fbx'
riders = destination.parent / 'Riders'
riders.mkdir(exist_ok=True)
for archive, entries in {
    'penguin-squad-all.zip': ['penguin-squad-all/slate/slate-orange.fbx'],
    'yeti-all.zip': ['yeti-all/yeti.fbx', 'yeti-all/textures/T_Yeti_BaseColor.png'],
}.items():
    with zipfile.ZipFile(packs / archive) as source:
        for entry in entries:
            (riders / Path(entry).name).write_bytes(source.read(entry))
# Height for trees/gates, width for lodges, XYZ envelope for cliff segments.
items = {
    'Tree_Fir_Blanketed': ('SnowFir', 1),
    'Tree_Spruce_Branchy': ('SnowSpruce', 1),
    'Lodge_Base': ('BaseChalet', 8.6),
    'Lodge_Summit': ('SummitChalet', 7.2),
    'ROCK_03_LargeBoulder': ('CourseBoulder', (2,2,1)),
    'LOG_02_FallenLogSnowy': ('CourseLog', (2,.8,1)),
    'PROP_01_FenceStraightSnowy': ('CourseFence', (2,.31,1)),
    'Gondola': ('LiftCabin', 2.3),
    'Tower_8m': ('LiftTower', 8),
    'Trail_Sign_Intermediate': ('TrailSign', 2.15),
    'Gate_Red': ('RedGate', 2.5),
    'Gate_Blue': ('BlueGate', 2.5),
    'ROCK_12_CliffLarge': ('SnowCliff', (1.65, 1.1, 1)),
    'ROCK_15_IcyCliffFormation': ('IceCliff', (1.65, 1.1, 1)),
    'HERO_02_FrozenWaterfall': ('FrozenFalls', 15),
    'HERO_04_LargeIceArch': ('IceArch', 8),
}

def bake(parts, name, target):
    coords, faces, colors = [], [], []
    images = {}
    for obj in parts:
        mesh = obj.data
        mesh.calc_loop_triangles()
        start = len(coords)
        coords.extend(obj.matrix_world @ v.co for v in mesh.vertices)
        paint = mesh.color_attributes.active_color
        uv = mesh.uv_layers.active
        for tri in mesh.loop_triangles:
            faces.append(tuple(start+i for i in tri.vertices))
            mat = obj.material_slots[tri.material_index].material
            bsdf = next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
            base = bsdf.inputs['Base Color']
            tex = next((n.image for n in mat.node_tree.nodes if n.type=='TEX_IMAGE' and n.image),None)
            if tex and tex.name not in images:
                images[tex.name] = tex.pixels[:]
            for loop in tri.loops:
                col = list(base.default_value)
                if tex:
                    u,v = uv.data[loop].uv
                    w,h = tex.size
                    x,y = min(w-1,int((u%1)*w)),min(h-1,int((v%1)*h))
                    col = images[tex.name][4*(y*w+x):4*(y*w+x)+4]
                if paint:
                    index = loop if paint.domain=='CORNER' else mesh.loops[loop].vertex_index
                    tint = paint.data[index].color
                    col = [col[i]*tint[i] for i in range(4)]
                colors.append((*col[:3],1))
    # Align the long side of transverse obstacles with the collision rectangle.
    if name in ('CourseLog','CourseFence') and max(p.y for p in coords)-min(p.y for p in coords)>max(p.x for p in coords)-min(p.x for p in coords):
        coords=[Vector((p.y,-p.x,p.z)) for p in coords]
    lo,hi = [Vector([fn(p[i] for p in coords) for i in range(3)]) for fn in (min,max)]
    size = hi-lo
    if name.endswith('Gate') and size.y>size.x:
        raise ValueError('Gate width is not along X')
    if isinstance(target,tuple):
        scale = Vector([target[i]/size[i] for i in range(3)])
    else:
        dim = max(size.x,size.y) if 'Chalet' in name else size.z
        scale = Vector((1,1,1))*(target/dim)
    origin = Vector((lo.x if name.endswith('Gate') else (lo.x+hi.x)/2,(lo.y+hi.y)/2,lo.z))
    data=bpy.data.meshes.new(name)
    data.from_pydata([(p-origin)*scale for p in coords],[],faces)
    data.update()
    paint=data.color_attributes.new(name='Alpine',type='BYTE_COLOR',domain='CORNER')
    for k,c in enumerate(colors):
        paint.data[k].color=c
    obj=bpy.data.objects.new(name+'Near',data)
    bpy.context.collection.objects.link(obj)
    far=obj.copy()
    far.data=data.copy()
    far.name=name+'Far'
    bpy.context.collection.objects.link(far)
    modifier=far.modifiers.new('Distance detail','DECIMATE')
    modifier.ratio=.48
    bpy.context.view_layer.objects.active=far
    bpy.ops.object.modifier_apply(modifier=modifier.name)
    print(name,len(data.polygons),len(far.data.polygons))
    return obj,far

bpy.ops.wm.read_factory_settings(use_empty=True)
catalogue=[]
with tempfile.TemporaryDirectory(dir=packs) as working:
    for src,(name,target) in items.items():
        pack='Cenji_LowPoly_Winter_Nature_Pack_FREE.zip' if src.startswith(('ROCK_', 'LOG_', 'PROP_', 'HERO_')) else 'chairlift-kit-all.zip'
        with zipfile.ZipFile(packs/pack) as z:
            entry=next(n for n in z.namelist() if n.endswith('/'+src+'.glb') and '/viewer/' not in n)
            path=Path(working)/(src+'.glb')
            path.write_bytes(z.read(entry))
        before=set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=str(path))
        imported=set(bpy.data.objects)-before
        catalogue.extend(bake(sorted((o for o in imported if o.type=='MESH'),key=lambda o:o.name),name,target))
        for ob in imported:
            bpy.data.objects.remove(ob,do_unlink=True)
for name,loc in [('BasisO',(0,0,0)),('BasisX',(1,0,0)),('BasisY',(0,0,1)),('BasisZ',(0,1,0))]:
    ob=bpy.data.objects.new(name,None)
    bpy.context.collection.objects.link(ob)
    ob.location=loc
# Unity converts imported linear FBX colours to sRGB for the game's gamma-space shader.
bpy.ops.export_scene.fbx(filepath=str(destination),object_types={'MESH','EMPTY'},bake_anim=False,colors_type='LINEAR')
