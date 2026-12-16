"""Run with Blender in background from the project root. Builds source and staging FBXs."""
import bpy,bmesh,math,sys,runpy
from pathlib import Path
from math import sin,cos,tau
from mathutils import Vector
root=Path.cwd()
out=root/'Design/Characters/Citizens'
stage=root/'Temp/CitizenBuild'
stage.mkdir(exist_ok=True)
lib=runpy.run_path(str(root/'Design/Fellow Officer/generate_fellow_officer.py'))
O=lib['Officer']
names=['CitizenMale01','CitizenMale02','CitizenFemale01','CitizenFemale02']
def mix(a,b,t):
 t=max(0,min(1,t))
 return {a:1-t,b:t}
def body(z):
 return mix('Hips','Spine',(z-.96)/.18) if z<1.14 else mix('Spine','Chest',(z-1.14)/.17)
def build(i):
 global rig,model
 name=names[i]; woman=i>=2
 src='Female Policewoman/Policewoman' if woman else 'Male Policeman/PatrolOfficer'
 bpy.ops.wm.open_mainfile(filepath=str(root/('Design/'+src+'.blend')))
 sc=bpy.context.scene
 rig=next(o for o in sc.objects if o.type=='ARMATURE')
 old=rig.name
 bpy.data.collections[old].name=name
 rig.name=rig.data.name=sc.name=name
 model=O.__new__(O);model.meshes=[];model.materials={}
 col=bpy.data.collections['03  Pockets, watch and seams'];col.name='03  Tailoring and details'
 bpy.data.collections['01  Patrol uniform and body'].name='01  Body and garments'
 def mat(k,h):model.materials[k]=lib['make_material'](name+'_'+k,h)
 for k,h in dict(Cloth=['155650','DE9129','F5E2BE','A6452E'][i],Pants=['BEA27B','303346','184B4D','354970'][i],Skin=['CE8853','955639','DC9664','E6A16C'][i],Hair=['201C1D','403739','362125','201D26'][i],Accent=['9AD9B9','B16A1C','AE515D','EEE4CD'][i],Trim=['F3EDDC','EEA943','D78085','CB6444'][i],Shoe=['F5F1E6','50332C','82492E','F6EAD6'][i],Sole=['DADBD8','231C21','473028','E5CFB0'][i],Metal=['34343B','786D65','893942','FFC958'][i],Seam=['10413D','C77D20','DECAA9','536589'][i]).items():mat(k,h)
 def vert(n,rows,k,b='Head',ns=12,p=.83):
  return model.vertical(n,rows,k,b,col,ns,p)
 def plate(n,pts,k,b='Chest',th=.005):
  return model.slab(n,pts,th,k,b,col)
 def box(n,xyz,sz,k,b):
  return model.box(n,xyz,sz,k,b,col,bevel=.001)
 def bead(n,x,y,z,r,k,b='Head'):
  return vert(n,[(z-r,x,y,r*.35,r*.35),(z,x,y,r,r*.7),(z+r,x,y,r*.35,r*.35)],k,b,8)
 keep=('Angular face','Ear','Eye','Iris','Pupil','Natural eyelid','Thick angled eyebrow','Nose','Short broad nose','Smile','Lip colour','Neck','Hand.','Thumb.','Forearm.','Trousers','Patrol vest','Laced work boot','Treaded work sole','Work boot lace')
 for o in list(sc.objects):
  if o.type!='MESH' or o.name=='Studio floor':continue
  n=o.name
  if not (n.startswith(keep) or i==0 and n.startswith(('Watch','Sideburn')) or i!=2 and n=='Hair') or (i in (1,2) and n.startswith('Work boot lace')):
   bpy.data.objects.remove(o,do_unlink=True);continue
  model.meshes.append(o)
  def paint(k):
   o.data.materials.clear();o.data.materials.append(model.materials[k])
   for f in o.data.polygons:f.material_index=0
  if o.active_material.name=='Skin':paint('Skin')
  if n.startswith(('Hair','Sideburn','Thick angled')):paint('Hair')
  if n.startswith(('Ear','Angular face','Eye','Pupil','Iris','Natural','Short broad','Thick angled','Smile','Lip colour','Nose','Hair','Sideburn')):
   for v in o.data.vertices:
    p=v.co;p.x*=[.95,1.1,1.025,1.02][i];p.z=1.59+(p.z-1.59)*[.96,.95,1,.98][i]
    if n.startswith('Thick angled'):p.z+=.003
    if n=='Hair' and i==1:p.y+=.021;p.z-=.015
  if n=='Trousers':
   paint('Pants')
   for v in o.data.vertices:
    p=v.co;s=1 if p.x>0 else -1
    if p.z<.88:
     cx=s*(.114-(p.z-.23)*.038)
     t=max(0,min(1,(.85-p.z)/.62))
     w=[1+.26*t,1.04+.57*t,1+.83*t,1+.38*t][i]
     if p.z>.28:
      w=[.945,1.045,1.025,.97][i]
      if p.z<.49:w*=[.91,.99,1.02,.91][i]
     p.x=cx+(p.x-cx)*w;p.y*=w
     if p.z<.36:p.z-=[.045,.102,.066,.041][i]*(.36-p.z)/.134
    if i==2 and .7<p.z<.88:
     p.x=.097*s+(p.x-.097*s)*.52;p.y*=.48
    if i==2 and .87<p.z<.94:p.x*=.89;p.y*=.83
    if i==1:p.x*=1.07;p.y*=1.14
    if i==3 and p.z>.94:p.z+=.052*(p.z-.94)/.067
   if i==3:
    o.data.materials.append(model.materials['Seam'])
    for f in o.data.polygons:
     if f.center.z<.213:f.material_index=1
  if n.startswith('Laced'):
   paint('Shoe');o.name=n.replace('Laced work boot','Footwear')
   o.data.materials.append(model.materials['Skin'])
   for v in o.data.vertices:
    p=v.co
    if p.z>.14:
     p.z=.116 if p.z<.2 else (.128 if p.z<.24 else .222)
     p.x=(.114 if p.x>0 else -.114)*.28+p.x*.72;p.y*=.72
   o.data.update()
   for f in o.data.polygons:
    if f.center.z>.129:f.material_index=1
  if n.startswith('Treaded'):paint('Sole');o.name=n.replace('Treaded work sole','Outsole')
  if n.startswith('Work boot lace'):paint('Shoe');o.name=n.replace('Work boot lace','Lace')
  if n.startswith('Forearm') and i!=2:
   for v in o.data.vertices[:8]:v.co.x*=.936
  if n.startswith('Forearm') and i==2:
   paint('Cloth')
   for v in o.data.vertices:
    p=v.co;p.y*=1.28;p.z=1.44+(p.z-1.44)*1.28
  if n.startswith('Patrol vest'):
   shirt=o;o.name='Tailored shirt and sleeves';paint('Cloth')
   levels=[
    [(.91,1.22,1.22),(1.01,1.19,1.22),(1.09,1.1,1.02),(1.2,1.14,1.05),(1.276,1,1),(1.305,.96,1)],
    [(.855,1.51,1.64),(.98,1.5,1.73),(1.08,1.46,1.66),(1.2,1.46,1.58),(1.28,1.18,1.31),(1.332,1.04,1.15)],
    [(.737,1.6,1.68),(.91,1.48,1.56),(1.02,1.25,1.15),(1.155,1.23,1.09),(1.28,1.03,.9),(1.332,1,.87)],
    [(1.011,1.25,1.24),(1.06,1.31,1.25),(1.107,1.12,1.02),(1.2,1.24,1.09),(1.28,1.04,.92),(1.332,1,.91)]][i]
   for v in o.data.vertices:
    p=v.co
    if v.index<72:
     z,w,d=levels[v.index//12];p.z=z;p.x*=w;p.y*=d
     for group in o.vertex_groups:group.remove([v.index])
     weights=body(z)
     if z<.89:
      leg='UpperLeg.'+('L' if p.x>0 else 'R')
      weights=mix('Hips',leg,.93 if abs(p.x)>.04 else .24)
     for key,val in weights.items():
      if val:(o.vertex_groups.get(key) or o.vertex_groups.new(name=key)).add([v.index],val,'REPLACE')
    if v.index>=106 and i!=2 and abs(p.x)>(.36 if woman else .4):
     p.y*=1.12;p.z=1.441+(p.z-1.441)*1.12
    if v.index>=106 and i==2:p.y*=1.14;p.z=1.44+(p.z-1.44)*1.13
   o.data.update()
   if i==0:
    o.data.materials.append(model.materials['Accent'])
    for f in o.data.polygons:
     if all(48<=a<72 for a in f.vertices):f.material_index=1
 def front(z):
  rows=[shirt.data.vertices[j].co for j in [0,12,24,36,48,60,72,82,94]]
  for a,b in zip(rows,rows[1:]):
   if a.z<=z<=b.z:return a.y+(b.y-a.y)*(z-a.z)/(b.z-a.z)-.005
  return -.07
 def strip(n,zs,width,k):
  pts=[(s*width,front(z),z) for z in zs for s in [-1,1]]
  faces=[(j,j+1,j+3,j+2) for j in range(0,len(pts)-2,2)]
  model.mesh(n,pts,faces,k,[body(z) for x,y,z in pts],col)
 if i==0:
  strip('Polo placket',[1.351,1.422,1.483],.016,'Seam')
  for z in [1.38,1.418]:bead('Shell button',0,front(z)-.005,z,.007,'Trim','Chest')
  vert('Polo stand',[(1.475,0,.008,.088,.093),(1.535,0,.008,.074,.077)],'Cloth','Chest')
  vert('Ivory piping',[(1.52,0,.008,.081,.084),(1.53,0,.008,.078,.081)],'Trim','Chest')
  vert('Textured crop',[(1.771,0,.015,.109,.114),(1.796,0,0,.121,.128),(1.843,0,0,.111,.116),(1.871,-.013,-.012,.06,.073)],'Hair',ns=10)
  for j in range(5):
   x=.043*(j-2);z=1.857-.018*abs(j-2)
   vert('Quiff',[(1.792,x*.84,-.085,.032,.032),(z-.026,x,-.088,.048,.055),(z+.012*(j%2),x-.025,-.067,.022,.028)],'Hair',ns=6)
 if i==1:
  strip('Button seam',[.859,.98,1.08,1.2,1.28,1.332,1.422],.009,'Seam')
  for z in [.919,1.013,1.111,1.207,1.304,1.398]:bead('Button',0,front(z)-.006,z,.011,'Accent','Chest' if z>1.25 else 'Spine' if z>1.02 else 'Hips')
  plate('Patch pocket',[(.048,-.14,1.34),(.144,-.108,1.34),(.144,-.142,1.244),(.098,-.161,1.226),(.048,-.169,1.244)],'Trim',th=.014)
  for s in [-1,1]:
   bead('Grey temple',s*.107,-.012,1.734,.031,'Metal')
   vert('Receding hair',[(1.71,s*.099,.017,.026,.052),(1.773,s*.091,.024,.03,.074),(1.804,s*.072,.036,.024,.053)],'Hair',ns=8)
   plate('Moustache',[(0,-.122,1.65),(s*.024,-.117,1.648),(s*.05,-.103,1.631),(s*.053,-.101,1.623),(s*.014,-.116,1.63),(0,-.122,1.627)],'Hair','Head',.014)
 if i==3:
  strip('Ivory tee',[1.01,1.06,1.107,1.2,1.28,1.332,1.422,1.483],.064,'Accent')
  box('Waist tab',(0,-.117,1.037),(.128,.014,.047),'Pants','Hips')
  bead('Jean stud',0,-.127,1.04,.008,'Metal','Hips')
  vert('Bob crown',[(1.73,0,.025,.11,.108),(1.79,0,.005,.121,.122),(1.84,0,.006,.09,.1),(1.866,.011,0,.044,.051)],'Hair')
  plate('Side fringe',[(-.109,-.059,1.69),(-.106,-.085,1.784),(-.046,-.114,1.836),(.042,-.112,1.842),(.011,-.124,1.79),(-.058,-.103,1.739)],'Hair','Head',.049)
  for s in [-1,1]:
   vert('Bob sides',[(1.57,s*.093,.045,.031,.078),(1.61,s*.104,.035,.038,.099),(1.74,s*.09,.038,.033,.112),(1.806,s*.072,.034,.039,.113)],'Hair',ns=8)
   bead('Gold stud',s*.104,-.061,1.668,.01,'Metal')
   plate('Denim pocket',[(s*.047,.112,.942),(s*.133,.093,.942),(s*.13,.1,.852),(s*.085,.124,.824),(s*.045,.117,.848)],'Pants','Hips',.006)
  vert('Bob back',[(1.587,0,.096,.101,.046),(1.653,0,.094,.119,.057),(1.795,0,.079,.096,.056)],'Hair')

 if i==2:
  # Concentric loops from the opening at the face over the crown to the nape.
  loops=[]
  for rx,rz,cy,cz in [(.081,.121,-.107,1.697),(.102,.132,-.118,1.697),(.129,.168,-.077,1.701),(.137,.181,.005,1.693),(.113,.146,.112,1.69),(.068,.086,.146,1.69),(.001,.001,.156,1.69)]:
   loops.append([(rx*sin(t),cy+.021*abs(sin(t)),cz+rz*cos(t)) for t in [tau*j/16 for j in range(16)]])
  hood=model.mesh('Hijab framing',sum(loops,[]),lib['ring_faces'](len(loops),16,False),'Accent','Head',col)
  bm=bmesh.new();bm.from_mesh(hood.data);bm.verts.ensure_lookup_table()
  bm.faces.new([bm.verts[k] for k in range(96,112)])
  bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(hood.data);bm.free()
  hood.data.materials.append(model.materials['Trim'])
  for f in hood.data.polygons:
   if max(f.vertices)<32:f.material_index=1
  loops=[];weights=[]
  for j,(rx,ry,z,drop) in enumerate([(.113,.118,1.659,.091),(.122,.123,1.574,.02),(.158,.143,1.515,.055),(.19,.165,1.494,.124),(.204,.172,1.466,.235),(.211,.164,1.433,.286)]):
   ring=[]
   for l in range(16):
    t=l*tau/16;d=abs(cos(t))**3
    ring.append((rx*sin(t),.012-ry*cos(t)+(0 if l%2 else .006),z-drop*d+.019*sin(t*2)))
    weights.append(mix('Chest','Head',[.96,.62,.22,.05,0,0][j]))
   loops.append(ring)
  model.mesh('Folded shawl',sum(loops,[]),lib['ring_faces'](6,16,False),'Accent',weights,col)
  plate('Draped fold',[(-.142,-.089,1.492),(-.039,-.158,1.423),(.145,-.111,1.509),(.098,-.153,1.401),(-.012,-.174,1.325),(-.102,-.145,1.403)],'Accent','Chest',.021)
 if i!=2:
  for s in [-1,1]:
   pts=[(.003,-.119,1.434),(.054,-.084,1.526),(.121,-.066,1.463),(.072,-.12,1.392)]
   if i==3:pts=[(.064,-.123,1.417),(.055,-.084,1.521),(.138,-.057,1.469),(.109,-.1,1.415)]
   plate('Folded collar',[(x*s,y,z) for x,y,z in pts],'Cloth' if i!=1 else 'Trim','Chest',.018)
   if i==0:plate('Piped edge',[(x*s,y-.004,z) for x,y,z in [(.004,-.119,1.434),(.072,-.12,1.392),(.077,-.117,1.4),(.008,-.119,1.442)]],'Trim')
   if i==3:lapel=plate('Rolled lapel',[(s*.064,front(z)-.003,z) for z in [1.015,1.2,1.332,1.423]]+[(s*.077,front(z),z) for z in [1.423,1.332,1.2,1.015]],'Cloth','Chest')
   if i==3:
    lapel.vertex_groups.clear()
    for v in lapel.data.vertices:
     for bn,wt in body(v.co.z).items():
      if wt:(lapel.vertex_groups.get(bn) or lapel.vertex_groups.new(name=bn)).add([v.index],wt,'REPLACE')
 if i in (0,3):
  for s,side in [(1,'L'),(-1,'R')]:
   box('Heel patch',(.114*s,.061 if i==0 else .056,.063),(.064,.01,.055),'Cloth','Foot.'+side)
 for obj in model.meshes:
  if obj.name.startswith(('Angular face','Ear','Eye','Iris','Pupil','Natural','Thick angled','Nose','Short broad','Smile','Lip colour','Hair','Sideburn','Quiff','Textured crop','Grey temple','Receding','Moustache','Bob','Side fringe','Gold stud','Hijab')):
   for v in obj.data.vertices:
    p=v.co;p.x*=[1.06,1.105,1.02,1.06][i];p.z=1.72+(p.z-1.72)*[1.035,1.08,1,1.035][i]-.012
  if not obj.parent:
   obj.parent=rig;obj.modifiers.new('Deform','ARMATURE').object=rig
  if not all(v.groups for v in obj.data.vertices):raise ValueError(obj.name)
  obj.data.update()
 bpy.context.view_layer.update()
 rig.hide_set(False)
 bpy.ops.object.select_all(action='DESELECT')
 sc.render.filepath='//'+name+'.png';sc.camera=bpy.data.objects['Full character'];sc.view_settings.exposure-=.53
 bpy.context.preferences.filepaths.save_version=0
 bpy.ops.wm.save_as_mainfile(filepath=str(out/(name+'.blend')))
 for obj in model.meshes:obj.select_set(True)
 bpy.context.view_layer.objects.active=shirt
 bpy.ops.object.join()
 shirt.name=name+' Body'
 rig.select_set(True)
 print('BUILT',name,len(shirt.data.vertices),len(shirt.data.loop_triangles),len(shirt.data.materials))
 bpy.ops.export_scene.fbx(filepath=str(stage/(name+'.fbx')),use_selection=True,object_types={'ARMATURE','MESH'},apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',mesh_smooth_type='FACE',use_triangles=True,add_leaf_bones=False,bake_anim=False)
 for side,s in [('L',1),('R',-1)]:
  lib['rotate_bone'](rig,'UpperArm.'+side,(0,1,0),s*67)
 sc.camera=bpy.data.objects['Full character'];cam=sc.camera
 cam.location=(.6,-6,1.11);lib['aim_at'](cam,Vector((0,0,.94)));cam.data.type='ORTHO';cam.data.ortho_scale=2.03
 sc.render.resolution_percentage=100;sc.render.resolution_x=380;sc.render.resolution_y=700
 sc.cycles.samples=12;sc.cycles.use_denoising=True;sc.render.image_settings.file_format='PNG';sc.render.filepath=str(stage/(name+'.png'))
 bpy.ops.render.render(write_still=True)
if __name__=='__main__':
 for i in range(4):build(i)

