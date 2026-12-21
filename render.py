# EC Sound | render transparent product icons with Blender 5.1
import bpy as b,sys,os,math
from math import sin,cos,pi
from mathutils import Vector
b.ops.wm.read_factory_settings(use_empty=True)
sc=b.context.scene
sc.render.engine='CYCLES'
sc.cycles.samples=16
sc.cycles.use_denoising=True
sc.render.resolution_x=sc.render.resolution_y=420
sc.render.resolution_percentage=100
sc.render.film_transparent=True
sc.render.image_settings.file_format='PNG'
sc.render.image_settings.color_mode='RGBA'
sc.view_settings.view_transform='AgX'
sc.view_settings.look='AgX - Medium High Contrast'
try:
 p=b.context.preferences.addons['cycles'].preferences
 p.compute_device_type='OPTIX';p.get_devices()
 for d in p.devices:d.use=d.type=='OPTIX'
 if any(d.use for d in p.devices):sc.cycles.device='GPU'
except:pass
sc.world=b.data.worlds.new('Studio');sc.world.color=(.38,.42,.5)
def aim(o,target=(0,0,0)):o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler()
b.ops.object.camera_add(location=(5,-12,3.5));cam=b.context.object;sc.camera=cam;cam.data.type='ORTHO';aim(cam)
for pos,w,h,power,col in [((-4,-4,6),4,5,750,(1,.97,.94)),((4,-4,2),1,6,330,(.83,.92,1)),((1,4,4),5,2,1050,(.88,.94,1)),((-4,1,0),1,4,300,(1,.87,.68)),((0,-2,-5),4,1,85,(.78,.85,1))]:
 b.ops.object.light_add(type='AREA',location=pos);o=b.context.object;aim(o);o.data.shape='RECTANGLE';o.data.size=w;o.data.size_y=h;o.data.energy=power;o.data.color=col
def mat(name,rgb,metal,rough,coat=.1):
 m=b.data.materials.new(name);m.diffuse_color=(*rgb,1);m.use_nodes=True
 n=m.node_tree.nodes.get('Principled BSDF')
 for k,v in [('Base Color',(*rgb,1)),('Metallic',metal),('Roughness',rough),('Coat Weight',coat),('Coat Roughness',.15)]:n.inputs[k].default_value=v
 return m
body=mat('Anodized shell',(.53,.59,.65),.71,.26,.33)
gloss=mat('Ceramic',(.74,.79,.8),.18,.22,.48)
silver=mat('Diamond cut',(.67,.7,.74),.95,.16)
rubber=mat('Silicone',(.038,.044,.052),0,.43)
black=mat('Obsidian',(.009,.012,.017),.24,.2,.45)
hole=mat('Grille',(.002,.003,.004),.05,.62)
pad=mat('Nappa',(.035,.042,.051),0,.54,.02)
nt=pad.node_tree;noise=nt.nodes.new('ShaderNodeTexNoise');noise.inputs['Scale'].default_value=85
bump=nt.nodes.new('ShaderNodeBump');bump.inputs['Strength'].default_value=.28;bump.inputs['Distance'].default_value=.007;nt.links.new(noise.outputs[0],bump.inputs['Height']);nt.links.new(bump.outputs[0],nt.nodes['Principled BSDF'].inputs['Normal'])
led=mat('Indicator',(.02,.9,.4),.1,.2)
def group(loc=(0,0,0),rot=(0,0,0),parent=None):
 o=b.data.objects.new('Assembly',None);sc.collection.objects.link(o);o.parent=parent;o.location=loc;o.rotation_euler=rot;return o
def obj(o,m,p,loc,rot=(0,0,0)):
 o.parent=p;o.location=loc;o.rotation_euler=rot;o.data.materials.append(m)
 for f in getattr(o.data,'polygons',[]):f.use_smooth=True
 return o
def ball(p,l,s,m,rot=(0,0,0)):
 b.ops.mesh.primitive_uv_sphere_add(segments=40,ring_count=24);o=obj(b.context.object,m,p,l,rot);o.scale=s;return o
def box(p,l,s,r,m,rot=(0,0,0)):
 b.ops.mesh.primitive_cube_add(size=1);o=b.context.object;o.dimensions=s;b.ops.object.transform_apply(location=False,rotation=False,scale=True);obj(o,m,p,l,rot)
 v=o.modifiers.new('Radius','BEVEL');v.width=r;v.segments=7;o.modifiers.new('Normals','WEIGHTED_NORMAL');return o
def cyl(p,l,rad,h,m,rot=(0,0,0),radius=.012):
 b.ops.mesh.primitive_cylinder_add(vertices=64,radius=rad,depth=h);o=obj(b.context.object,m,p,l,rot)
 v=o.modifiers.new('Lip','BEVEL');v.width=radius;v.segments=4;o.modifiers.new('Normals','WEIGHTED_NORMAL');return o
def tube(p,points,r,m):
 cu=b.data.curves.new('Sweep','CURVE');cu.dimensions='3D';cu.bevel_depth=r;cu.bevel_resolution=5;cu.use_fill_caps=True
 sp=cu.splines.new('POLY');sp.points.add(len(points)-1)
 for a,c in zip(sp.points,points):a.co=(*c,1)
 o=b.data.objects.new('Sweep',cu);sc.collection.objects.link(o);return obj(o,m,p,(0,0,0))
def mesh(p,vs,fs,m):
 me=b.data.meshes.new('Form');me.from_pydata(vs,[],fs);me.update();o=b.data.objects.new('Form',me);sc.collection.objects.link(o);return obj(o,m,p,(0,0,0))
def ring(p,profile,m,wrinkle=0):
 vs=[];fs=[];n=100
 for i,(x,r) in enumerate(profile):
  for j in range(n):
   a=j*2*pi/n;rr=r*(1+wrinkle*(.5*sin(31*a+i*.15)+.4*cos(43*a-i*.1)))
   vs.append((x,.486*rr*cos(a),.633*rr*sin(a)))
   k=i*n+j;l=i*n+(j+1)%n
   if i:fs.append((k-n,l-n,l,k))
 return mesh(p,vs,fs,m)
def band(p,a0,a1,rx,rz,depth,t,m):
 vs=[];fs=[]
 for i in range(91):
  a=a0+(a1-a0)*i/90
  for j in range(32):
   q=j*pi/16;v=t*cos(q)
   vs.append(((rx+v)*sin(a),depth*sin(q),(rz+v)*cos(a)+.2))
   k=i*32+j;l=i*32+(j+1)%32
   if i:fs.append((k-32,l-32,l,k))
 mesh(p,vs,fs,m)
def headphones():
 root=group(rot=(0,0,-.28))
 band(root,-1.56,1.56,1.12,1.19,.159,.045,silver)
 band(root,-1.26,1.26,1.13,1.2,.19,.063,body)
 band(root,-1.17,1.17,1.058,1.12,.17,.085,pad)
 for s in (-1,1):
  cyl(root,(s*1.12,0,.22),.082,.47,silver)
  cyl(root,(s*1.12,0,.325),.095,.05,black)
  for i in range(4):cyl(root,(s*1.12,0,.145+.03*i),.083,.007,rubber)
  p=group((s*.986,0,-.465),(0,s*.22,0 if s==1 else pi),root)
  if s<0:p.rotation_euler.y=.22
  ring(p,[(-.135,0),(-.135,.91),(-.111,.98),(-.06,1),(.084,1),(.12,.95),(.13,0)],rubber)
  ring(p,[(.06,.974),(.08,1.004),(.125,1.003),(.19,.967),(.24,.905),(.275,.8),(.292,.68),(.296,0)],body)
  ring(p,[(.124,1.004),(.137,1)],silver)
  ring(p,[(.285,.70),(.295,.7),(.305,.675),(.305,0)],black)
  ring(p,[(.302,.668),(.315,.655),(.32,.62),(.325,.43),(.326,0)],body)
  ring(p,[(.31,.66),(.32,.648)],silver)
  ring(p,[(-.132,.98),(-.18,1.01),(-.275,1.024),(-.362,.985),(-.413,.9),(-.432,.76),(-.407,.64),(-.37,.58),(-.28,.53),(-.16,.52),(-.13,.55)],pad,.014)
  ring(p,[(-.18,0),(-.18,.57)],hole)
  ring(p,[(-.304,1.021),(-.312,1.02)],rubber)
  for i,h in enumerate([.045,.093,.144,.083,.042]):box(p,(.328,(i-2)*.031,0),(.009,.015,h),.004,rubber)
  for i in range(6):ball(p,(.21,.056*(i-2.5),.542-.002*(i-2.5)**2),(.013,.016,.023),hole)
  box(p,(.021,-.487,.012),(.064,.029,.212),.014,black)
  box(p,(.021,-.504,.012),(.045,.012,.178),.005,silver)
  ball(p,(.022,-.466,-.185),(.016,.011,.016),led)
names=['headphones','in-ear','speaker','sound','buds','hooks','xm5','xm4','xm6','wf5','pro','air','max','qc','d32','ch720','ch520','studio','wf4','linkbuds','openrun']
palette=[(.47,.55,.62),(.054,.065,.084),(.88,.712,.485),(.08,.54,.34),(.11,.31,.78),(.46,.26,.74),(.86,.24,.35),(.95,.37,.055)]
def render(i,cols):
 for o in list(sc.objects):
  if o.type not in ('LIGHT','CAMERA'):b.data.objects.remove(o,do_unlink=True)
 sc.world.color=(.38,.42,.5);cam.location=(5,-12,3.5);aim(cam)
 [headphones,lambda:apple(True,True),speaker,sound,sonybud,hooks,lambda:wh(5),lambda:wh(4),lambda:wh(6),sonybud,lambda:apple(True),lambda:apple(False),maxphones,qc,d32,lambda:overear(0),lambda:overear(1),lambda:overear(2),wf4,linkbuds,openrun][i]()
 b.context.view_layer.update()
 pts=[cam.matrix_world.inverted()@o.matrix_world@Vector(v) for o in sc.objects if o.type in ('MESH','CURVE') for v in o.bound_box]
 lo=[min(p[j] for p in pts) for j in range(2)];hi=[max(p[j] for p in pts) for j in range(2)]
 cam.location+=cam.matrix_world.to_quaternion()@Vector(((hi[0]+lo[0])/2,(hi[1]+lo[1])/2,0))
 cam.data.ortho_scale=max(hi[j]-lo[j] for j in range(2))*1.01
 if i in (10,11,1):cam.data.ortho_scale*=1.06
 for c in cols:
  for material,rgb in [(body,palette[c]),(gloss,(.925,.955,.99) if c==0 else palette[c])]:
   material.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(*rgb,1)
  if i==14:
   b.data.materials.get('Walnut').node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(*(palette[c] if c else (.206,.076,.027)),1)
   b.data.materials.get('Woven').node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(*(palette[c] if c else (.244,.156,.081)),1)
  if i==9 and not c:body.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(.026,.028,.032,1)
  for m in [surface,shell]:
   rgb=palette[c] if c else ((.022,.025,.032) if i in (6,7,8,9,4,13,15,16,17,18,20) else (.61,.654,.698))
   m.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(*(v*(.67 if m==surface else 1) for v in rgb),1)
  if turn:
   from mathutils import Matrix
   sc.render.resolution_x=sc.render.resolution_y=320
   sc.cycles.samples=10
   pivot=cam.matrix_world.to_quaternion()@Vector(((hi[0]+lo[0])/2,(hi[1]+lo[1])/2,0))
   b.context.view_layer.update()
   base=cam.matrix_world.copy()
   for j in range(-6,7):
    yaw=j*(.032 if i in (10,11,1,2,14) else .055)
    cam.matrix_world=Matrix.Translation(pivot)@Matrix.Rotation(yaw,4,'Z')@Matrix.Translation(-pivot)@base
    sc.render.filepath=os.path.abspath('Spin/%s-%02d.png'%(names[i],j+6))
    b.ops.render.render(write_still=True)
  else:
   sc.render.filepath=os.path.abspath('Icons/%s-%d.png'%(names[i],c))
   b.ops.render.render(write_still=True)
def hooks():
 for s in (-1,1):
  p=group((s*.61,0,0),(.06,-s*.17,.22*s))
  path=[(s*.436*cos(i*.055),0,.04+.648*sin(i*.055)) for i in range(-20,65)]
  tube(p,path,.083,rubber);ball(p,path[0],(.084,.084,.084),rubber)
  q=group((-s*.336,-.01,-.34),(.08,s*-.23,0),p)
  cyl(q,(0,0,.09),.126,.53,body,radius=.044)
  cyl(q,(0,0,.255),.127,.042,silver)
  ball(q,(0,0,-.106),(.275,.242,.382),gloss)
  cyl(q,(0,-.175,-.12),.217,.113,silver,(pi/2,0,0))
  cyl(q,(0,-.233,-.12),.194,.023,black,(pi/2,0,0))
  cyl(q,(0,-.249,-.12),.146,.023,body,(pi/2,0,0))
  for j in range(5):ball(q,((j-2)*.033,-.262,-.12),(.009,.006,.009),hole)
def speaker():
 box(None,(0,0,0),(2.56,.97,1.42),.196,body)
 box(None,(0,-.423,0),(2.46,.174,1.32),.087,silver)
 box(None,(0,-.47,0),(2.415,.149,1.277),.074,rubber)
 for s in (-1,1):
  q=group((s*.596,-.538,0),(pi/2,0,0))
  for z,r,m in [(0,.551,black),(.027,.516,silver),(.043,.5,hole),(.05,.426,rubber),(.054,.355,hole),(.063,.217,silver),(.074,.201,body)]:cyl(q,(0,0,z),r,.04,m)
  ball(q,(0,0,.091),(.191,.191,.062),body)
  for i in range(6):cyl(q,(.47*cos(pi*i/3),.47*sin(pi*i/3),.064),.016,.016,rubber)
  box(None,(s*.85,0,-.72),(.48,.57,.095),.044,black)
 for i in range(5):cyl(None,((i-2)*.22,0,.704),.081,.049,black)
 ball(None,(0,-.554,-.425),(.031,.016,.031),led)
def sound():
 q=group(rot=(1.15,0,-.12))
 for z,r,h,m in [(0,1,.42,body),(.205,.933,.044,silver),(.226,.905,.044,black),(.252,.827,.034,rubber),(.277,.78,.028,black)]:cyl(q,(0,0,z),r,h,m,radius=min(.09,h*.4))
 for i,h in enumerate([.24,.52,.94,.59,.294]):box(q,((i-2)*.201,0,.334),(.115,h,.096),.046,gloss)
 for i in range(40):cyl(q,(.859*sin(i*pi/20),.859*cos(i*pi/20),.25),.014,.012,silver)

def colorMat(name,rough,metal):
 return mat(name,(.1,.1,.1),metal,rough,.04)
shell=colorMat('Satin',.46,.17)
surface=colorMat('Touch surface',.52,.03)
gold=mat('Copper',(.84,.49,.19),.83,.25)
def wh(ver):
 root=group(rot=(.12,.12,-.66))
 band(root,-1.35,1.35,1.04,1.12,.132 if ver!=4 else .207,.096 if ver!=4 else .128,shell)
 if ver==4:band(root,-.97,.97,.95,1.04,.202,.104,surface)
 for s in [-1,1]:
  cyl(root,(s*1.021,0,.271),.068 if ver!=4 else .109,.53,shell)
  cyl(root,(s*1.025,0,.459),.093,.036,surface)
  if ver==6:
   cyl(root,(s*1.025,0,.334),.088,.053,silver)
   cyl(root,(s*1.025,0,.365),.09,.015,black)
  p=group((s*.91,0,-.556),(.12,.222,0 if s==1 else pi),root)
  p.scale=(1.04,1.25,1.19)
  ring(p,[(-.155,.01),(-.154,.945),(-.133,1),(.045,1.01),(.09,.988),(.135,.942),(.18,.859),(.22,.758),(.234,.663),(.236,0)],shell)
  ring(p,[(.23,.70),(.237,.694),(.242,.67),(.245,0)],surface)
  ring(p,[(-.146,.94),(-.18,1.02),(-.29,1.042),(-.374,1),(-.421,.91),(-.431,.75),(-.397,.628),(-.29,.562),(-.15,.55)],pad,.009)
  ring(p,[(-.17,0),(-.17,.577)],hole)
  ring(p,[(-.16,.97),(-.171,.995)],black)
  if ver==4:
   tube(p,[(.079,.485*cos(t*.022),.64*sin(t*.022)) for t in range(15,130)],.047,shell)
   box(p,(.174,0,.541),(.026,.149,.036),.012,gold)
   box(p,(.191,0,.541),(.012,.128,.025),.005,hole)
  else:
   box(p,(.067,0,.598),(.14,.155,.285),.065,shell)
   box(p,(.071,0,.51),(.143,.157,.024),.012,black)
   if s==1:
    for j in range(4):box(p,(.14,0,.645+j*.02),(.008,.053,.009),.004,gold)
  box(p,(-.031,-.032,-.632),(.044,.131,.016),.008,hole)
def maxphones():
 root=group(rot=(.06,-.03,-.21))
 for y in [-.12,.12]:
  tube(root,[(1.072*sin(i*.015),y,1.13*cos(i*.015)+.21) for i in range(-93,94)],.051,gloss)
 for j in range(-8,9):
  tube(root,[(1.071*sin(i*.015),j*.014,1.13*cos(i*.015)+.21-.065*cos(i*.015)*(1-(j/9)**2)) for i in range(-92,93)],.007,shell)
 for s in (-1,1):
  cyl(root,(1.055*s,0,.236),.057,.43,silver)
  p=group((.95*s,0,-.48),(.08,.39,0 if s==1 else pi),root)
  box(p,(.036,0,0),(.511,1.01,1.37),.252,body)
  box(p,(-.17,0,0),(.33,.945,1.28),.164,rubber)
  ring(p,[(-.21,.9),(-.222,.99),(-.32,1),(-.406,.94),(-.436,.75),(-.4,.62),(-.22,.59)],surface,.006)
  if s==1:cyl(p,(.04,-.189,.693),.083,.061,silver)
def apple(pro,generic=False):
 cam.location=(0,-12,.14);aim(cam)
 porcelain=mat('Ear tip',(.816,.846,.884),0,.51,0)
 port=mat('Acoustic mesh',(.008,.009,.01),0,.84,0)
 sc.world.color=(.91,.94,1)
 root=group();root.scale=(.014,)*3
 # Each silhouette is lofted from horizontal elliptical sections.
 def loft(p,sections,material):
  vs=[];fs=[];n=64
  for j,(z,x,y,r,d) in enumerate(sections):
   for k in range(n):
    t=2*pi*k/n;vs.append((x+r*cos(t),y+d*sin(t),-z));a=j*n+k;f=j*n+(k+1)%n
    if j:fs.append((a-n,a,f,f-n))
  o=mesh(p,vs,fs,material);o.modifiers.new('Porcelain','SUBSURF').levels=2
  return o
 from mathutils.bvhtree import BVHTree
 def patch(p,l,scale,rot=(0,0,0),m=port):
  if m!=port:return
  x,y,z=l;rx,_,rz=scale
  b.context.view_layer.update()
  dg=b.context.evaluated_depsgraph_get()
  trees=[BVHTree.FromObject(o,dg) for o in p.children if o.type=='MESH' and len(o.modifiers)]
  vs=[];fs=[]
  for i in range(15):
   for j in range(64):
    a=j*pi/32;f=i/14
    dx=rx*cos(a)*f;dz=rz*sin(a)*f
    u=x+dx*cos(rot[1])+dz*sin(rot[1]);v=z-dx*sin(rot[1])+dz*cos(rot[1])
    hits=[tree.ray_cast(Vector((u,-100,v)),Vector((0,1,0)))[0] for tree in trees]
    yy=min([h.y for h in hits if h is not None]+[99])
    vs.append((u,yy-.93,v))
    k=i*64+j;kk=i*64+(j+1)%64
    if i:fs.append((k-64,k,kk,kk-64))
  mesh(p,vs,[face for face in fs if max(vs[n][1] for n in face)<90],port)

 for s in (-1,1):
  p=group((0,0,67),parent=root);p.scale.x=s
  if pro:
   if generic:p.rotation_euler.y=.19
   v=[(0,37,0,0,0),(0,37,0,8,9),(3,38,0,16,17),(10,42,0,24,25),(21,46,0,32,32),(33,48,0,35,35),(48,49,1,35,32),(61,51,2,30,27),(71,53,4,20,17),(75,53,5,9,9),(75,53,5,0,0)]
   loft(p,v,gloss)
   # Flared silicone sleeve behind the housing.
   tip=group((71,5,-46),(0,-.83,0),p)
   loft(tip,[(-5,0,0,0,0),(-3,0,0,24,24),(2,0,0,29,29),(7,0,0,29,29),(17,0,0,27,27),(24,0,0,21,21),(27,0,0,14,14),(27,0,0,0,0)],porcelain)
   stem=[(1,34,0,0,0),(2,34,0,8,12),(9,30,-2,14,19),(21,27,-5,17,23),(36,26,-10,17,21),(54,26,-10,15.5,17),(69,26,-10,15.5,15.5),(114,26,-10,15.5,15.5),(121,26,-10,14,14),(125,26,-10,9,10),(125,26,-10,0,0)]
   loft(p,stem,gloss)
   patch(p,(24,-23,-17),(7.1,4.2,12),(-.65,.34,0))
   patch(p,(65,-18,-50),(4.1,5.1,12),(.44,.48,.27))
   patch(p,(20,-22,-115),(6,2.7,2.4),(0,.09,0))
   patch(p,(24,-11,-124),(9,9,1.5),m=silver)
  else:
   x=38
   v=[(0,34,0,0,0),(0,34,0,11,12),(6,35,0,22,24),(17,34,0,34,32),(32,33,0,40,37),(49,33,0,40,37),(65,33,0,31,30),(77,34,0,17,19),(81,35,0,0,0)]
   if s<0:
    p.location.y=23
    loft(p,v,gloss)
    loft(p,[(1,x,0,0,0),(7,x,-13,10,17),(19,x,-20,15,20),(32,x,-24,16,17),(52,x,-24,15,16),(72,x,-24,14.7,15),(129,x,-24,14.7,15),(139,x,-24,13,14),(141,x,-24,8,9),(141,x,-24,0,0)],gloss)
    patch(p,(x,-38,-29),(7.5,2,15))
    patch(p,(x,-37,-134),(5.4,2.4,2.1))
   else:
    p.location.y=-22
    loft(p,[(29,x,7,0,0),(42,x,7,16,16),(74,x,7,14.7,15),(130,x,7,14.7,15),(139,x,7,13,14),(141,x,7,7,9),(141,x,7,0,0)],gloss)
    loft(p,v,gloss)
    patch(p,(9,-25,-51),(8,5.4,19),(.29,-.30,-.55))
    patch(p,(39,-36,-39),(8,2.7,6),(.1,.73,.04))
    patch(p,(48,-12,-9),(14,4,3.5),(.3,-.36,0))
    patch(p,(x,-6,-134),(5.4,2.4,2.1))

def sonybud():
 for s in (-1,1):
  p=group((s*.67,0,s*.335),(.08,s*.45,.22*s))
  cyl(p,(-.42*s,0,-.17),.235,.449,rubber,(0,s*1.14,0),.058)
  ball(p,(0,0,0),(.46,.423,.542),body)
  ball(p,(0,-.258,0),(.437,.204,.49),shell)
  cyl(p,(0,-.438,-.255),.083,.026,gold,(pi/2,0,0))
  for i in range(5):ball(p,((i-2)*.021,-.455,-.255),(.006,.005,.008),black)
def qc():
 cam.location=(2,-12,2);aim(cam)
 for s in (-1,1):
  p=group((s*.729,0,s*.29),(.025,s*.46,-s*.25))
  cyl(p,(-.48*s,0,0),.238,.315,rubber,(0,pi/2,0),.092)
  ball(p,(0,0,0),(.416,.355,.461),rubber)
  ball(p,(0,-.135,.06),(.39,.335,.466),black)
  box(p,(0,-.313,-.126),(.431,.38,1.14),.188,black)
  box(p,(0,-.399,-.142),(.383,.314,1.061),.155,body)
  box(p,(0,-.442,-.14),(.328,.25,.948),.123,shell)
  for j in range(4):box(p,(0,-.568,-.19+j*.048),(.092,.012,.018),.006,silver)
def d32():
 cam.location=(4,-13,2.7);aim(cam)
 wood=mat('Walnut',(.206,.076,.027),.04,.39)
 weave=mat('Woven',(.244,.156,.081),.15,.54)
 box(None,(0,0,0),(2.81,1.35,1.38),.14,wood)
 box(None,(0,-.603,0),(2.764,.194,1.342),.091,gold)
 box(None,(0,-.67,.087),(2.68,.115,1.097),.055,rubber)
 for j in range(97):box(None,((j-48)*.027,-.739,.087),(.011,.013,1.03),.005,weave)
 for j in range(32):box(None,(0,-.744,.087+(j-15.5)*.032), (2.596,.009,.009),.004,weave)
 box(None,(0,-.709,-.537),(1.721,.115,.142),.05,black)
 for j in range(6):box(None,((j-2.5)*.26,-.77,-.537),(.243,.13,.085),.021,gold)
 for s in [-1,1]:box(None,(s*1.04,0,-.728),(.31,.73,.125),.033,rubber)

def overear(model):
 root=group(rot=(.08,.11,-.46 if model!=2 else -.36))
 band(root,-1.64,1.64,1.04,1.17,.218,.077,shell)
 band(root,-.93,.93,.98,1.1,.196,.079,pad)
 for s in (-1,1):
  p=group((s*.942,0,-.49),(.08,.235,0 if s==1 else pi),root)
  p.scale=(1,1.19 if model==0 else 1.15,1.13 if model==0 else .94)
  ring(p,[(-.14,0),(-.145,.86),(-.126,.97),(-.09,1),(.051,1),(.116,.97),(.162,.91),(.197,.82),(.218,.78),(.218,0)],shell)
  ring(p,[(-.139,.91),(-.195,1),(-.282,1),(-.362,.932),(-.394,.76),(-.385,.65),(-.302,.56),(-.14,.51)],pad,.008)
  ring(p,[(-.169,0),(-.17,.558)],hole)
  ring(p,[(.214,.8),(.229,.78)],black)
  ring(p,[(.225,.775),(.25,.744),(.262,.715),(.27,0)],surface)
  box(root,(1.037*s,0,.115),(.155,.397,.594),.072,shell)
  box(root,(1.037*s,0,.295),(.157,.399,.018),.008,black)
  if model==2:
   cyl(p,(.275,0,0),.292,.036,body,(0,pi/2,0))
   cyl(p,(.293,0,0),.271,.016,shell,(0,pi/2,0))
   tube(p,[(.305,.116*cos(j*pi/24),.116*sin(j*pi/24)-.035) for j in range(49)],.023,silver)
   tube(p,[(.305,-.116,-.028),(.305,-.116,.191)],.024,silver)
  else:
   tube(p,[(.092,.438*cos(t*.022),.571*sin(t*.022)) for t in range(16,128)],.045,shell)
   if model==0:box(p,(.256,0,.367),(.026,.063,.13),.012,rubber)
   for j in range(3):box(p,(0,-.197+j*.106,-.579),(.061,.075,.07),.023,rubber)
def wf4():
 for s in (-1,1):
  p=group((.69*s,0,.16*s),(.02,.38*s,-s*.45))
  cyl(p,(-s*.43,0,-.11),.223,.344,rubber,(0,pi/2,0),.053)
  ball(p,(0,0,0),(.452,.43,.524),shell)
  cyl(p,(0,-.269,.072),.404,.249,shell,(pi/2,0,0),.095)
  cyl(p,(0,-.397,.072),.365,.047,rubber,(pi/2,0,0),.022)
  cyl(p,(0,-.42,.072),.35,.036,surface,(pi/2,0,0),.017)
  for rad,depth,material in [(.128,.0,gold),(.089,.024,hole),(.049,.042,gold)]:
   cyl(p,(-s*.227,-.314-depth,-.329),rad,.114,material,(pi/2,0,0),.012)
def linkbuds():
 cam.location=(1,-12,1);aim(cam)
 for s in (-1,1):
  p=group((s*.647,0,0))
  ball(p,(.208*s,-.076,.171),(.388,.315,.388),gloss)
  tube(p,[(.208*s+.163*cos(a*.1),0,.437+.176*sin(a*.1)) for a in range(32)],.032,body)
  for rad,thick,y,m in [(.252,.126,.033,shell),(.171,.044,-.065,silver),(.129,.019,-.062,black)]:
   tube(p,[(-.194*s+rad*cos(a*pi/40),y,-.188+rad*sin(a*pi/40)) for a in range(81)],thick,m)
  ball(p,(.12*s,-.38,.078),(.033,.025,.03),hole)
def openrun():
 cam.location=(6,-10,6);aim(cam)
 tube(None,[(1.12*cos(a*pi/74),1.414*sin(a*pi/74),.057) for a in range(75)],.044,surface)
 for s in (-1,1):
  p=group((s*1.12,0,0))
  box(p,(0,-.31,.052),(.181,.735,.321),.09,shell)
  tube(p,[(0,-.968+.44*cos(a*pi/70),.028+.562*sin(a*pi/70)) for a in range(76)],.074,shell)
  box(p,(-s*.038,-1.375,-.092),(.219,.326,.522),.109,shell)
  cyl(p,(.103*s,-1.375,-.087),.107,.079,rubber,(0,pi/2,0))
  for j in range(5):box(p,(.092*s,-.368+j*.036,.054),(.006,.017,.059),.003,silver)

for x in sys.argv[sys.argv.index('--')+1:]:
 i,c=x.split(':');turn=c=='spin';c='0' if turn else c;render(int(i),range(8) if c=='all' else map(int,c))
