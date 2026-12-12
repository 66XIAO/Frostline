"""Run with Blender --background --factory-startup --python build_alpine_models.py."""
from pathlib import Path
from math import sin, cos, pi, radians
from random import Random
import bpy
import bmesh
from mathutils import Vector

root = Path(__file__).resolve().parents[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
snow, ice, blue = 'f7fbff', 'bad9e2', '638194'
ink, slate, pine, needle = '192e40', '354d60', '154641', '347166'
gold, orange, coral, teal = 'ffc44c', 'df7b28', 'd84c38', '17878a'
bark, timber, honey, cream = '50382d', '986044', 'c68959', 'ffecd0'
V = Vector

class Shape:
    def __init__(self, name):
        self.name, self.verts, self.faces, self.colors = name, [], [], []

    def solid(self, vertices, faces, color):
        start = len(self.verts)
        self.verts.extend(vertices)
        self.faces.extend([tuple(start + i for i in face) for face in faces])
        self.colors.extend([color] * len(faces))

    def rings(self, rows, n, color, phase=0):
        # Rows specify height, centre X/Z and elliptical radii (game metres).
        vertices = [(x + rx*cos(i*2*pi/n+phase), y, z + rz*sin(i*2*pi/n+phase))
                    for y,x,z,rx,rz in rows for i in range(n)]
        faces = [tuple(reversed(range(n))), tuple(range(len(vertices)-n,len(vertices)))]
        for j in range(len(rows)-1):
            for i in range(n):
                a, b = j*n+i, j*n+(i+1)%n
                faces.append((a,b,b+n,a+n))
        self.solid(vertices, faces, color)

    def oval(self, p, size, color, n=12):
        rows = []
        for angle in (-88,-62,-31,0,31,62,88):
            a = radians(angle)
            rows.append((p[1]+size[1]*sin(a),p[0],p[2],size[0]*cos(a),size[2]*cos(a)))
        self.rings(rows,n,color)

    def beam(self, a, b, r, tip, color, n=8):
        a,b=V(a),V(b)
        axis=(b-a).normalized()
        u=axis.cross(V((0,0,1)) if abs(axis.z)<.85 else V((0,1,0))).normalized()
        v=axis.cross(u)
        pts=[p+rad*(u*cos(i*2*pi/n)+v*sin(i*2*pi/n)) for p,rad in ((a,r),(b,tip)) for i in range(n)]
        fs=[tuple(reversed(range(n))),tuple(range(n,2*n))]
        fs += [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
        self.solid(pts,fs,color)

    def box(self, p, size, color):
        x,y,z=p
        a,b,c=(v/2 for v in size)
        self.solid([(x+i*a,y+j*b,z+k*c) for k in (-1,1) for j in (-1,1) for i in (-1,1)],
                   [(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)],color)

    def leaf(self, a,b,width,thick,color):
        a,b=V(a),V(b)
        side=(b-a).cross(V((0,1,0))).normalized()
        if side.length < .01: side=V((1,0,0))
        mid=a.lerp(b,.45)
        self.solid([a,b,mid+width*side,mid-width*side,mid+V((0,thick,0)),mid-V((0,thick*.5,0))],
                   [(0,2,4),(2,1,4),(1,3,4),(3,0,4),(2,0,5),(1,2,5),(3,1,5),(0,3,5)],color)

    def finish(self):
        mesh=bpy.data.meshes.new(self.name)
        mesh.from_pydata([(x,z,y) for x,y,z in self.verts],[],self.faces)
        mesh.update()
        # Face-corner paint survives FBX import and keeps each piece to one draw material.
        paint=mesh.color_attributes.new(name='Alpine',type='BYTE_COLOR',domain='CORNER')
        for face,c in zip(mesh.polygons,self.colors):
            rgb=tuple(int(c[i:i+2],16)/255 for i in (0,2,4))
            for k in face.loop_indices: paint.data[k].color_srgb=(*rgb,1)
        bm=bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.to_mesh(mesh)
        bm.free()
        mesh.materials.append(material)
        ob=bpy.data.objects.new(self.name,mesh)
        bpy.context.collection.objects.link(ob)
        return ob

material=bpy.data.materials.new('Alpine enamel and cloth')
material.use_nodes=True
nodes=material.node_tree.nodes
paint=nodes.new('ShaderNodeVertexColor')
paint.layer_name='Alpine'
material.node_tree.links.new(paint.outputs['Color'],nodes.get('Principled BSDF').inputs['Base Color'])
material.node_tree.nodes.get('Principled BSDF').inputs['Roughness'].default_value=.78

def racer(parts=None):
    original=Shape('Racer')
    def mesh(name):
        if parts is None: return original
        if name not in parts: parts[name]=Shape(name)
        return parts[name]
    m=original
    for s in (-1,1):
        x=s*.22
        side="L" if s<0 else "R"
        m=mesh("RaceSkis")
        # Sidecut, upturned shovel, twin tails and laminated edges.
        sections=[(-1.05,.09,.095),(-.85,.115,.06),(-.18,.087,.048),(.52,.086,.05),(.91,.125,.092),(1.12,.065,.19)]
        for (za,wa,ya),(zb,wb,yb) in zip(sections,sections[1:]):
            pts=[(x+side*w,y+dy,z) for z,w,y in [(za,wa,ya),(zb,wb,yb)] for dy in (-.035,0) for side in (-1,1)]
            m.solid(pts,[(0,2,3,1),(4,5,7,6),(0,4,6,2),(1,3,7,5),(0,1,5,4),(2,6,7,3)],teal if zb<.9 else gold)
        m.box((x,.095,-.10),(.16,.08,.45),slate)
        m=mesh("RaceBoot"+side)
        m.oval((x,.225,.025),(.138,.16,.24),ink)
        for y in (.23,.31): m.box((x,y,.16),(.24,.037,.065),gold)
        knee=(s*.26,.56,.21)
        m=mesh("RaceShin"+side)
        m.beam((x,.27,.00),knee,.115,.14,slate)
        m.oval(knee,(.144,.14,.13),slate)
        m=mesh("RaceThigh"+side)
        m.beam(knee,(s*.17,.85,-.1),.145,.175,ink)
        m=mesh("RaceArm"+side)
        shoulder=(s*.28,1.32,.095)
        elbow=(s*.44,1.02,-.07)
        hand=(s*.47,1.08,.27)
        m.beam(shoulder,elbow,.15,.117,coral)
        m.oval(shoulder,(.16,.14,.15),coral)
        m=mesh("RaceForearm"+side)
        m.beam(elbow,hand,.115,.075,orange)
        m.oval(hand,(.096,.094,.11),ink)
        m=mesh("RacePole"+side)
        tip=(s*.59,.08,-.83)
        m.beam(hand,tip,.021,.012,blue)
        m.oval((s*.58,.15,-.75),(.077,.017,.077),teal)
    m=mesh("RaceTorso")
    m.rings([(.79,0,-.09,.24,.17),(.92,0,-.05,.29,.21),(1.17,0,.025,.33,.235),(1.34,0,.10,.32,.19),(1.42,0,.115,.19,.13)],16,coral)
    m.rings([(.94,0,-.215,.158,.084),(1.02,0,-.245,.212,.11),(1.28,0,-.195,.219,.13),(1.37,0,-.16,.15,.08)],12,teal)
    for s in (-1,1):
        m.beam((s*.15,1.29,-.29),(s*.12,1.0,-.32),.022,.019,gold)
        m.box((s*.14,1.14,-.344),(.052,.055,.027),ink)
    m.box((0,1.07,-.342),(.16,.053,.02),cream)
    m.oval((0,1.52,.145),(.208,.166,.203),cream)
    m.rings([(1.50,0,.14,.225,.217),(1.58,0,.14,.23,.216),(1.68,0,.13,.197,.19),(1.745,0,.12,.103,.10)],16,gold)
    m.rings([(1.53,0,.14,.227,.219),(1.574,0,.14,.231,.221)],16,ink)
    m.oval((0,1.55,.324),(.189,.074,.069),teal)
    for x in (-.072,.072): m.beam((x,1.67,-.015),(x,1.70,.056),.017,.015,ink)
    return m

def penguin():
    m=Shape('BirdBody')
    m.rings([(.13,0,-.04,.14,.25),(.23,0,-.06,.35,.66),(.43,0,-.04,.49,.85),(.61,0,.06,.435,.76),(.76,0,.26,.31,.52),(.82,0,.38,.16,.32)],18,ink)
    m.oval((0,.42,.34),(.447,.30,.64),cream)
    m.oval((0,.75,.62),(.335,.36,.36),ink)
    for s in (-1,1):
        m.oval((s*.272,.74,.715),(.073,.163,.18),gold)
        m.oval((s*.206,.84,.878),(.062,.065,.052),cream)
        m.oval((s*.209,.845,.917),(.038,.042,.026),ink)
        m.oval((s*.204,.856,.937),(.012,.014,.008),snow)
    m.beam((0,.76,.90),(0,.732,1.24),.099,.008,orange)
    for j in range(-3,4):
        x=j*.078
        m.leaf((x,.66-.02*abs(j),-.34),(x*1.35,.30,-1.12+.055*abs(j)),.086,.045,slate if j%2 else '293f50')
    return m

def yeti():
    m=Shape('YetiBody')
    m.rings([(.61,0,0,.27,.24),(.81,0,0,.50,.40),(1.20,0,-.02,.60,.46),(1.64,0,0,.76,.49),(1.82,0,0,.78,.43),(2.0,0,0,.36,.27)],16,ice)
    m.oval((0,2.15,.075),(.455,.46,.415),snow)
    m.oval((0,2.125,.394),(.313,.236,.142),blue)
    m.oval((0,2.12,.52),(.126,.08,.086),ink)
    for s in (-1,1):
        m.oval((s*.145,2.23,.492),(.071,.056,.037),gold)
        m.oval((s*.145,2.23,.524),(.031,.039,.017),ink)
        m.beam((s*.04,2.27,.50),(s*.263,2.34,.434),.063,.055,snow)
        horn=[(s*.31,2.43,0),(s*.45,2.52,-.055),(s*.54,2.66,-.105),(s*.506,2.81,-.14)]
        for i,(a,b) in enumerate(zip(horn,horn[1:])):m.beam(a,b,[.125,.091,.049][i],[.091,.049,.008][i],(bark,honey,cream)[i])
    for row in range(3):
        for j in range(16):
            a=2*pi*(j+.4*(row%2))/16
            rx=.70-row*.07
            base=(rx*cos(a),1.87-row*.27,.41*sin(a))
            tip=((rx+.085)*cos(a),1.52-row*.27,.55*sin(a))
            m.leaf(base,tip,.135-row*.012,.065,(snow,'e0f0f3',ice)[(j+row)%3])
    for s in (-1,1):
        for j in range(3):
            m.leaf((s*(.25+j*.055),2.27,.32-j*.06),(s*(.34+j*.055),1.96-j*.045,.34-j*.05),.075,.037,snow)
    return m

def limbs(kind,side):
    s=side
    arm=Shape(kind+'Arm'+('L' if s<0 else 'R'))
    foot=Shape(kind+'Foot'+('L' if s<0 else 'R'))
    if kind=='Bird':
        arm.leaf((0,0,0),(s*.63,-.17,-.54),.17,.075,ink)
        for j in range(3):
            arm.leaf((s*.14,-.01,-.10-j*.035),(s*(.58-j*.072),-.15,-.52-j*.025),.067,.032,slate)
        foot.oval((0,-.016,-.09),(.115,.038,.17),orange)
        for j in (-1,0,1):foot.beam((0,0,0),(j*.095,-.021,-.24+.024*abs(j)),.045,.012,gold)
    else:
        arm.beam((0,0,0),(s*.20,-.46,.075),.245,.198,ice)
        arm.oval((s*.22,-.54,.09),(.235,.29,.21),ice)
        arm.oval((s*.27,-.83,.16),(.205,.22,.17),blue)
        foot.beam((0,0,0),(s*.055,-.48,.04),.24,.18,ice)
        foot.oval((s*.055,-.55,.15),(.225,.15,.34),blue)
        for j in range(3):
            arm.beam((s*(.15+j*.09),-.92,.19),(s*(.16+j*.09),-1.07,.24),.041,.01,ink)
            foot.oval((s*.055+(j-1)*.104,-.59,.385),(.054,.055,.09),ink)
            arm.leaf((s*(.09+j*.08),-.15,-.10),(s*(.20+j*.07),-.48,-.15),.077,.043,snow)
    return arm,foot

def spruce(far):
    m=Shape('Fir'+('Far' if far else 'Near'))
    rng=Random(24)
    m.beam((0,0,0),(0,.99,0),.044,.007,bark,7)
    tiers,n=(4,5) if far else (6,8)
    for k in range(tiers):
        t=k/(tiers-1)
        y=.17+.66*t
        radius=.255*(1-.72*t)
        for j in range(n):
            a=2*pi*(j+.41*k)/n+rng.uniform(-.12,.12)
            r=radius*rng.uniform(.87,1.12)
            direction=V((cos(a),0,sin(a)))
            base=V((0,y+.16-.08*t,0))
            tip=V((0,y-.04,0))+r*direction
            m.leaf(base,tip,r*.43,.033,pine if j%2 else needle)
            m.leaf(base+V((0,.018,0)),tip.lerp(base,.13)+V((0,.018,0)),r*.35,.029,snow if j%3 else ice)
    m.beam((0,.84,0),(0,1.035,0),.061,.003,snow,6)
    return m

def cabin(far):
    m=Shape('Lodge'+('Far' if far else 'Near'))
    m.box((0,.14,0),(5.85,.48,4.15),slate)
    m.box((0,1.51,0),(5.65,2.64,4),timber)
    for s in (-1,1):
        # Solid gable and thick snow overhang, visible from either direction.
        z=s*2.02
        m.solid([(-2.83,2.82,z),(2.83,2.82,z),(0,4.56,z),(-2.83,2.82,z-s*.1),(2.83,2.82,z-s*.1),(0,4.56,z-s*.1)],[(0,1,2),(3,5,4),(0,3,4,1),(1,4,5,2),(2,5,3,0)],honey)
        for y,col in [(0,bark),(.17,snow)]:
            pts=[(s*x,h+y+dy,d) for d in (-2.65,2.65) for x,h in [(0,4.62),(3.52,2.70)] for dy in (-.15,.02)]
            m.solid(pts,[(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)],col)
        for j in (-1,1):
            m.box((s*2.84,1.68,j*.99),(.12,.98,.95),bark)
            m.box((s*2.92,1.68,j*.99),(.06,.77,.76),gold)
            if not far:
                m.box((s*2.96,1.68,j*.99),(.05,.07,.8),cream)
                m.box((s*2.96,1.68,j*.99),(.05,.8,.067),cream)
        if not far:
            for j in range(8):
                y=.44+j*.30
                m.beam((-2.99,y,z),(2.99,y,z),.115,.115,honey,6)
            for j in range(7):
                x=s*3.43
                m.beam((x,2.81,-2.27+j*.74),(x,2.55-.12*(j%3),-2.27+j*.74),.056,.005,ice,5)
        m.box((0,.99,z+s*.12),(1.02,1.8,.12),teal)
        m.box((0,1.43,z+s*.20),(.59,.59,.05),gold)
    m.box((1.25,4.23,.62),(.65,1.95,.65),slate)
    m.box((1.25,5.17,.62),(.77,.17,.77),snow)
    return m

def rock(far):
    m=Shape('Boulder'+('Far' if far else 'Near'))
    n=6 if far else 10
    m.rings([(-.18,0,0,.73,.72),(.19,.03,0,.99,.98),(.58,-.07,.04,.90,.83),(.81,-.20,.08,.59,.56)],n,slate,.2)
    m.rings([(.55,-.07,.04,.93,.86),(.74,-.13,.06,.79,.72),(.96,-.22,.09,.51,.47),(1.02,-.26,.09,.26,.26)],n,snow,.2)
    return m

def flag(far):
    m=Shape('Pennant'+('Far' if far else 'Near'))
    m.beam((0,0,0),(0,3.49,0),.085,.052,teal,6 if far else 10)
    for y in (.39,.76,2.64):m.beam((0,y,0),(0,y+.17,0),.088,.083,gold,8)
    if not far:m.oval((0,3.50,0),(.072,.078,.072),orange)
    for i in range(3):
        a,b=i/3,(i+1)/3
        points=[(u*.87,3.46-u*.12-d*(.62-.19*u),.085*sin(u*5)+.02*d) for u in (a,b) for d in (0,1)]
        m.solid(points,[(0,1,3,2)],(coral,cream,coral)[i])
    return m

def crag(far):
    m=Shape('Crag'+('Far' if far else 'Near'))
    n=6 if far else 9
    for j,(x,z,h,w) in enumerate([(-.42,0,.86,.44),(.13,.05,1,.47),(.52,.02,.76,.36)]):
        m.rings([(0,x,z,w,.31),(.42*h,x-.06,z+.02,w*.93,.28),(.81*h,x+.05,z,w*.83,.26),(h,x+.075,z-.02,w*.72,.23)],n,(slate,blue,'495e69')[j],j*.56)
        m.rings([(.96*h,x+.075,z-.02,w*.79,.25),(h+.013,x+.075,z-.03,w*.70,.23)],n,ice if j==0 else snow,j*.56)
    return m

def fallen_tree(far):
    m=Shape('Log'+('Far' if far else 'Near'))
    m.beam((-.98,.42,0),(.98,.45,0),.39,.35,bark,7 if far else 12)
    for side in (-1,1):
        x=side*.98
        for length,rad,col in [(.012,.31,honey),(.024,.21,timber),(.031,.12,honey)]:
            if far and length>.012: continue
            m.beam((x,.43,0),(x+side*length,.43,0),rad,rad*.98,col,9)
    m.beam((-.89,.67,.02),(.85,.71,.02),.19,.135,snow,7)
    m.beam((-.18,.54,.02),(.04,.99,.17),.14,.083,timber,7)
    return m

def barricade(far):
    m=Shape('Fence'+('Far' if far else 'Near'))
    for x in (-.84,.84):
        m.box((x,.46,0),(.13,.96,.31),timber)
    for j in range(8):
        m.box((-.875+j*.25,.74,0),(.25,.28,.25),gold if j%2 else ink)
    m.box((0,.894,0),(2,.052,.27),snow)
    if not far:
        for side in (-1,1):
            for j in range(2):
                m.box((side*.84,.70+j*.11,-.135),(.05,.044,.02),ice)
    return m

def gondola(far):
    m=Shape('Gondola'+('Far' if far else 'Near'))
    m.rings([(-.77,0,0,.66,.88),(-.58,0,0,.90,1.06),(-.12,0,0,.98,1.17)],8,coral,pi/8)
    m.rings([(-.12,0,0,.98,1.17),(.47,0,0,.86,1.02)],8,slate,pi/8)
    m.rings([(.47,0,0,.88,1.04),(.61,0,0,.78,.96)],8,snow,pi/8)
    if not far:
        for side in (-1,1):
            for along in (-.43,.43):
                m.beam((side*.895,-.12,along),(side*.80,.48,along*.9),.031,.03,teal,5)
    return m

def massif(far):
    m=Shape('Massif'+('Far' if far else 'Near'))
    n=7 if far else 11
    for x,z,y,w in [(-.52,.11,.71,.68),(.0,0,1,.78),(.62,-.10,.78,.56)]:
        rows=[(-.24,x,z,w*1.3,w),(.30*y,x-.1,z,w*.75,w*.70),
              (.57*y,x-.03,z+.08,w*.47,w*.44),(.76*y,x+.05,z+.13,w*.28,w*.27),
              (y,x+.12,z+.13,.014,.018)]
        m.rings(rows[:3],n,'718899',.22)
        m.rings(rows[2:],n,'e9f2f5',.22)
        if not far:
            for j in range(4):
                angle=(j+.2)*pi*.50
                m.leaf((x+.04+.25*w*cos(angle),.75*y,z+.12+.24*w*sin(angle)),
                       (x+.80*w*cos(angle),.22*y,z+.71*w*sin(angle)),w*.075,.025,ice)
    return m

# Generate the articulated athlete and the three-seat rescue sled independently of the scenery.
import sys
riding_only='--riding' in sys.argv
if riding_only:
    parts={}
    racer(parts)
    seated=Shape("RaceSeatedLegs")
    seated.oval((0,.84,-.09),(.25,.145,.18),ink)
    sled=Shape("RescueSled")
    for side in (-1,1):
        x=side*.61
        runner=[(x,.04,-2.63),(x,.04,1.94),(x,.11,2.45),(x,.38,2.72)]
        for a,b in zip(runner,runner[1:]):sled.beam(a,b,.074,.074,slate)
        for z in (-2,-.8,.65,1.7):sled.beam((x,.10,z),(x,.39,z),.049,.045,blue)
        rail=[(side*.81,.58,-2.55),(side*.84,.73,-1.7),(side*.78,.69,1.45),(side*.54,.74,2.33),(0,.65,2.62)]
        for a,b in zip(rail,rail[1:]):sled.beam(a,b,.054,.054,gold)
    sections=[(-2.6,.62,.41),(-2.15,.85,.35),(1.62,.80,.35),(2.31,.59,.46),(2.64,.12,.61)]
    for (z,a,y),(zz,b,yy) in zip(sections,sections[1:]):
        pts=[(side*w,h+d,k) for k,w,h in [(z,a,y),(zz,b,yy)] for d in (0,.17) for side in (-1,1)]
        sled.solid(pts,[(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)],coral)
    for z in (-1.55,-.04,1.43):
        sled.box((0,.60,z),(.99,.16,.65),teal)
        sled.beam((-.49,.66,z-.36),(.49,.66,z-.36),.085,.085,ink)
    shapes=[*parts.values(),seated,sled]
else:
    shapes=[racer(),penguin(),yeti()]
    for animal in ('Bird','Yeti'):
        for side in (-1,1):shapes.extend(limbs(animal,side))
    for maker in (spruce,cabin,rock,flag,crag,fallen_tree,barricade,gondola,massif):
        shapes.extend(maker(far) for far in (False,True))

objects=[shape.finish() for shape in shapes]
# Basis witnesses allow Unity to recover metre scale and handedness independently of FBX conventions.
for name,loc in [('BasisO',(0,0,0)),('BasisX',(1,0,0)),('BasisY',(0,0,1)),('BasisZ',(0,1,0))]:
    ob=bpy.data.objects.new(name,None)
    bpy.context.collection.objects.link(ob)
    ob.location=loc
fbx=root/'Assets/Resources'/('RidingKit.fbx' if riding_only else 'AlpineCollection.fbx')
bpy.ops.export_scene.fbx(filepath=str(fbx),object_types={'MESH','EMPTY'},mesh_smooth_type='FACE',
                         use_mesh_modifiers=True,add_leaf_bones=False,bake_anim=False,colors_type='SRGB')
if riding_only: sys.exit(0)
# Arrange the editable catalogue with assembled animals and separate near/far studies.
joints={'Arm':((.4,.49,.08),(.66,1.73,0)), 'Foot':((.22,.17,-.64),(.35,.72,0))}
for ob in objects:
    name=ob.name
    if name=='Racer':continue
    if name.startswith(('Bird','Yeti')):
        is_yeti=name.startswith('Yeti')
        ob.location.x=4 if is_yeti else 2
        for part,origins in joints.items():
            if part in name:
                x,y,z=origins[is_yeti]
                ob.location += V((x*(-1 if name.endswith('L') else 1),z,y))
    else:
        kind=next(i for i,k in enumerate(['Fir','Lodge','Boulder','Pennant','Crag','Log','Fence','Gondola','Massif']) if name.startswith(k))
        ob.location=(kind*9-5,10 if name.endswith('Near') else 19,0)
        if name.startswith('Fir'): ob.scale=(5,5,5)
for area in bpy.context.screen.areas:
    if area.type=='VIEW_3D':
        area.spaces.active.shading.color_type='VERTEX'
        area.spaces.active.region_3d.view_distance=28
        area.spaces.active.region_3d.view_location=(9,8,1)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(root/'Art/AlpineCollection.blend'))
print('FROSTLINE MODELS:',len(objects),'meshes;',sum(len(o.data.polygons) for o in objects),'polygons')
