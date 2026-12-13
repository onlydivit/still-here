"""Tailor the fitted MPFB mesh; export in rest pose before posing the hallway test."""
import bpy, bmesh, math, json, random, os
from mathutils import Vector, Quaternion
from pathlib import Path
from math import sin, cos, pi, radians

CONFIG=dict(height=1.80, shell=.003, face_offset=.002, roll=13, neck=6, seed=49)
root=Path.cwd()
out=root/os.environ.get('STILL_HERE_MODEL','Assets/Art/Characters/Trespasser')
bpy.ops.wm.open_mainfile(filepath=str(root/'Library/MPFB_Fitted.blend'))
bpy.context.preferences.filepaths.save_version=0
rig=bpy.data.objects['TrespasserRig']
base=bpy.data.objects['Base']
outfit=bpy.data.objects['outfit']
eyes=bpy.data.objects['Eyes']
boots=bpy.data.objects['footwear']
materials={}
parts=[]
def active(o):
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.context.view_layer.objects.active=o
def mat(name):
    if name in materials:return materials[name]
    m=bpy.data.materials.new('Trespasser_'+name)
    m.use_nodes=True
    tree=m.node_tree
    bs=tree.nodes.get('Principled BSDF')
    for kind in ('BaseColor','Normal','Mask'):
        t=tree.nodes.new('ShaderNodeTexImage')
        t.image=bpy.data.images.load(str(out/'Textures'/f'{name}_{kind}.png'),check_existing=True)
        if kind=='BaseColor':tree.links.new(t.outputs[0],bs.inputs['Base Color'])
        else:
            t.image.colorspace_settings.name='Non-Color'
            if kind=='Normal':
                n=tree.nodes.new('ShaderNodeNormalMap')
                tree.links.new(t.outputs[0],n.inputs['Color'])
                tree.links.new(n.outputs[0],bs.inputs['Normal'])
            else:
                sep=tree.nodes.new('ShaderNodeSeparateColor')
                tree.links.new(t.outputs[0],sep.inputs[0])
                tree.links.new(sep.outputs[0],bs.inputs['Metallic'])
                inv=tree.nodes.new('ShaderNodeMath')
                inv.operation='SUBTRACT';inv.inputs[0].default_value=1
                tree.links.new(t.outputs[1],inv.inputs[1])
                tree.links.new(inv.outputs[0],bs.inputs['Roughness'])
    materials[name]=m
    return m
def finish(o,name,material):
    o.name=name
    o.data.materials.clear()
    o.data.materials.append(mat(material))
    for f in o.data.polygons:f.use_smooth=True
    o.parent=rig
    a=o.modifiers.new('Skinning','ARMATURE');a.object=rig
    parts.append(o)
    return o
def cut(src,keep,name,material):
    o=src.copy()
    o.data=src.data.copy()
    bpy.context.collection.objects.link(o)
    bm=bmesh.new();bm.from_mesh(o.data)
    bmesh.ops.delete(bm,geom=[v for v in bm.verts if not keep(v.index,v.co)],context='VERTS')
    bm.to_mesh(o.data);bm.free();o.data.update()
    return finish(o,name,material)
def apply(o,kind,**props):
    active(o)
    m=o.modifiers.new(kind,kind)
    for k,v in props.items():setattr(m,k,v)
    bpy.ops.object.modifier_move_to_index(modifier=m.name,index=0)
    bpy.ops.object.modifier_apply(modifier=m.name)
def islands(o):
    bm=bmesh.new();bm.from_mesh(o.data)
    pool=set(bm.verts);result=[]
    while pool:
        stack=[pool.pop()];indices=set()
        while stack:
            v=stack.pop();indices.add(v.index)
            for e in v.link_edges:
                other=e.other_vert(v)
                if other in pool:pool.remove(other);stack.append(other)
        result.append(indices)
    bm.free()
    return sorted(result,key=len,reverse=True)
coat_ids,pants_ids,shirt_ids,collar_ids=islands(outfit)
coat=cut(outfit,lambda i,p:i in coat_ids|collar_ids,'Coat','Coat')
for v in coat.data.vertices:
    x,y,z=v.co
    v.co.z-=.196*max(0,1-(z-.85)/.25)**2
    if z<1.03:
        w=max(0,(1.03-z)/.18)
        v.co.x*=1+.095*w
        v.co.y+=.008*sin(x*103)*w
        v.co.z+=.011*sin(x*147+y*89)*w
coat.data.update()
# Blend the clavicle transition across connected sleeve vertices without bleeding
# weights from the arm onto the chest or through the front of the coat.
links=[set() for _ in coat.data.vertices]
for edge in coat.data.edges:
    a,b=edge.vertices
    links[a].add(b)
    links[b].add(a)
weights=[{g.group:g.weight for g in v.groups} for v in coat.data.vertices]
for _ in range(3):
    blended=[]
    for i,v in enumerate(coat.data.vertices):
        x,y,z=v.co
        blend=.45 if z>1.23 and abs(x)>.095 else .12
        if not links[i] or z<1.1:
            blended.append(weights[i])
            continue
        row={key:w*(1-blend) for key,w in weights[i].items()}
        for j in links[i]:
            for key,w in weights[j].items():
                row[key]=row.get(key,0)+w*blend/len(links[i])
        blended.append(row)
    weights=blended
for i,row in enumerate(weights):
    if not row:continue
    for g in list(row):
        if coat.vertex_groups[g].name.startswith('upperarm') and abs(coat.data.vertices[i].co.x)<.155:
            row[g]*=.16
    keep=sorted(row.items(),key=lambda pair:-pair[1])[:4]
    total=sum(w for _,w in keep)
    for g in row:coat.vertex_groups[g].remove([i])
    for g,w in keep:
        if w>0:coat.vertex_groups[g].add([i],w/total,'REPLACE')
apply(coat,'SUBSURF',levels=1,render_levels=1)
for v in coat.data.vertices:
    x,y,z=v.co
    sleeve=math.exp(-((abs(x)-.37)/.106)**2-((z-1.18)/.175)**2)
    seam=abs(x)*.61-z*.73+.23*y
    compression=sin(seam*127+sin(y*39)+x*13)+.42*sin(seam*211+z*14)
    fall=math.exp(-((z-1.01)/.24)**2)*max(0,1-abs(x)/.2)
    drape=.0036*fall*sin(76*x+7*z+sin(17*z))
    v.co+=v.normal*(.0058*sleeve*compression+drape+.0019)
# Only bridge the garment's open edges. Two coincident skins cause dark facets
# where compressed sleeves fold back across the torso in the idle pose.
apply(coat,'SOLIDIFY',thickness=.003,use_rim_only=True,offset=-1)
for f in coat.data.polygons:f.use_smooth=True
pants=cut(outfit,lambda i,p:i in pants_ids,'Pants','Pants')
shirt=cut(outfit,lambda i,p:i in shirt_ids,'Shirt','Shirt')
finish(boots,'Boots','Coat')
finish(eyes,'Eyes','Eyes')
surface=islands(base)[0]
def at_hand(i):
    return any(base.vertex_groups[g.group].name.startswith(('hand_','index_','middle_','ring_','pinky_','thumb_')) and g.weight>.07 for g in base.data.vertices[i].groups)
hand_ids={i for i in surface if at_hand(i)}
hands=cut(base,lambda i,p:i in hand_ids,'Hands','Skin')
body=cut(base,lambda i,p:i in surface and i not in hand_ids and (p.z>1.398 or abs(p.x)>.437),'Body','Skin')
eye_z=sum(v.co.z for v in eyes.data.vertices)/len(eyes.data.vertices)
# Shade the exposed eyelids with the shell's dark socket material.
body.data.materials.append(mat('Mask'))
for face_poly in body.data.polygons:
    x,y,z=face_poly.center
    if y<-.097 and ((abs(x)-.030)/.031)**2+((z-eye_z)/.022)**2 < 1:
        face_poly.material_index=1
        for idx in face_poly.loop_indices:
            p=body.data.vertices[body.data.loops[idx].vertex_index].co
            body.data.uv_layers.active.data[idx].uv=(.5+p.x/.191,.536+(p.z-eye_z)/.220)
def face(i,p):
    x,y,z=p
    if i not in surface or z<eye_z-.118 or z>eye_z+.096 or y>-.080:return False
    if abs(x)>.089:return False
    return ((abs(x)-.030)/.015)**2+((z-eye_z)/.0074)**2>1
mask=cut(base,face,'Mask','Mask')
for v in mask.data.vertices:
    v.co+=v.normal*CONFIG['face_offset']
    v.co.y-=.001
def mask_uv(o):
    uv=o.data.uv_layers.active.data
    for l in o.data.loops:
        x,y,z=o.data.vertices[l.vertex_index].co
        uv[l.index].uv=(.5+x/.191,.536+(z-eye_z)/.220)
mask_uv(mask)
apply(mask,'SOLIDIFY',thickness=CONFIG['shell'],offset=1)
apply(mask,'DECIMATE',ratio=.812)
mask.shape_key_add(name='Basis')
smirk=mask.shape_key_add(name='Closed mouth')
for v in smirk.data:
    x,y,z=v.co
    v.co.z+=.0023*math.exp(-((abs(x)-.022)/.011)**2-((z-(eye_z-.064))/.010)**2)
smirk.value=.65
# Derive the hood around the actual occiput and cheek line, opening the front.
hood=cut(base,lambda i,p:i in surface and p.z>eye_z-.159 and (p.y>-.093 or p.z>eye_z+.064 or (abs(p.x)>.063 and p.z>eye_z-.081)),'Hoodie','Hood')
for v in hood.data.vertices:
    x,y,z=v.co
    h=max(0,min(1,(eye_z+.05-z)/.21))
    v.co.x=x*1.37+(.012*h if x>0 else -.012*h)
    v.co.y=(y+.052)*1.38-.061+.009*h+.005*sin(93*x+21*z)
    v.co.z=z+.023-.048*h
apply(hood,'SOLIDIFY',thickness=.003)
# Tailor a folded, irregular seam along the open hood. The profile doubles
# back behind the temples and continues down to the base of the collar.
rim_points=[];rim_uv=[];rim_faces=[]
profile=[(0,0),(.002,-.0035),(.006,-.005),(.009,-.003),(.012,.001),(.016,.010),(.02,.022),(.019,.043)]
for i in range(85):
    theta=(i/84-.5)*4.71
    s,c=sin(theta),cos(theta)
    for k,(width,depth) in enumerate(profile):
        x=(.083+width)*s*(1+.14*max(0,-c))
        z=eye_z-.015+(.112+width)*c-.104*max(0,-c)**1.4
        y=-.127+depth+.016*s*s+.0045*sin(5*theta+1)+.002*sin(17*theta+depth*21)
        rim_points.append((x,y,z))
        rim_uv.append((i/84,k/42))
        if i and k:
            n=len(rim_points)-1
            rim_faces.append((n-9,n-1,n,n-8))
rim_mesh=bpy.data.meshes.new('Folded hood seam')
rim_mesh.from_pydata(rim_points,[],rim_faces);rim_mesh.update()
rim=bpy.data.objects.new('Folded hood seam',rim_mesh)
bpy.context.collection.objects.link(rim)
rim.data.materials.append(mat('Hood'))
rim_uvs=rim_mesh.uv_layers.new(name=hood.data.uv_layers.active.name)
for l in rim_mesh.loops:rim_uvs.data[l.index].uv=rim_uv[l.vertex_index]
for f in rim_mesh.polygons:f.use_smooth=True
rim.vertex_groups.new(name='head').add(list(range(len(rim_points))),1,'REPLACE')
active(hood)
rim.select_set(True)
bpy.ops.object.join()
# Hair cards follow the fall of the fabric and taper to isolated strands.
rng=random.Random(CONFIG['seed'])
vs=[];fs=[];uvs=[]
for sign in (-1,1):
    for j in range(43):
        z=eye_z+rng.uniform(.057,.090);x=sign*rng.uniform(.043,.074)
        y=rng.uniform(-.124,-.105);length=rng.uniform(.067,.154);w=rng.uniform(.0005,.0018)
        start=len(vs)
        for k in range(9):
            t=k/8
            cx=x+sign*(.018*t+.003*sin(j+t*5));cy=y+.025*t*t
            for side in (0,1):
                vs.append((cx+(side-.5)*w*(1-.98*t),cy,z-length*t))
                uvs.append((side,t))
            if k:
                n=start+2*k;fs.append((n-2,n-1,n+1,n))
mesh=bpy.data.meshes.new('Temple cards');mesh.from_pydata(vs,[],fs);mesh.update()
hair=bpy.data.objects.new('Hair',mesh);bpy.context.collection.objects.link(hair)
uv=mesh.uv_layers.new()
for l in mesh.loops:uv.data[l.index].uv=uvs[l.vertex_index]
group=hair.vertex_groups.new(name='head');group.add(list(range(len(vs))),1,'REPLACE')
finish(hair,'Hair','Hair')
for o in (base,outfit):bpy.data.objects.remove(o,do_unlink=True)
# Normalize in mesh and armature space so the FBX root retains unit scale.
from mathutils import Matrix
lowest=min(v.co.z for v in boots.data.vertices)
highest=max(v.co.z for v in hood.data.vertices)
scale=CONFIG['height']/(highest-lowest)
M=Matrix.Scale(scale,4) @ Matrix.Translation((0,0,-lowest))
rig.data.transform(M)
for o in parts:o.data.transform(M,shape_keys=True)
socket=bpy.data.objects.new('Socket_RightHand_Crowbar',None)
bpy.context.collection.objects.link(socket)
socket.parent=rig;socket.parent_type='BONE';socket.parent_bone='hand_r'
bpy.context.view_layer.update()
hand=rig.data.bones['hand_r']
socket.matrix_world=Matrix.Translation(hand.tail_local+Vector((.008,-.018,-.026)))
for o in bpy.context.selected_objects:o.select_set(False)
for o in [rig,socket]+parts:o.select_set(True)
bpy.context.view_layer.objects.active=rig
tris={}
for o in parts:o.data.calc_loop_triangles();tris[o.name]=len(o.data.loop_triangles)
print('TRIS',tris,flush=True)
bpy.ops.export_scene.fbx(filepath=str(out/'Trespasser.fbx'),use_selection=True,axis_forward='-Z',axis_up='Y',
 apply_scale_options='FBX_SCALE_ALL',add_leaf_bones=False,bake_anim=False,use_mesh_modifiers=False,
 use_tspace=True,mesh_smooth_type='FACE',path_mode='RELATIVE')
for m in materials.values():
    for n in m.node_tree.nodes:
        if n.type=='TEX_IMAGE': n.image.filepath=bpy.path.relpath(n.image.filepath,start=str(out))
# Saving with relative_remap disabled preserves paths relative to the output blend.
bpy.ops.wm.save_as_mainfile(filepath=str(out/'Trespasser.blend'),relative_remap=False)
Path('Verify/phase_4_character.json').write_text(json.dumps(dict(triangles=tris,height=CONFIG['height'],bones=[b.name for b in rig.data.bones],socket=socket.parent_bone),indent=2))
