"""Build the modular greybox and export Unity-ready FBXs from Blender."""
import argparse, json, math, random, sys
from pathlib import Path
import bpy, bmesh
import numpy as np
from mathutils import Vector, Matrix
from math import pi, sin, cos, radians

CONFIG = dict(seed=157, width=1.25, height=2.45, start=-1., end=9.5,
              plank=.09, bevel=.002, board=.12, paper_gap=.0005,
              lightmap=1024, padding=4, bake_size=1024, bend=(60,200))
SLOTS = "Wallpaper PaperBacking Plaster Wainscot PaintedTrim Door Floor Metal_DarkBronze Props_Wood Paper Flashlight FlashlightLens Crowbar".split()
rng=random.Random(CONFIG['seed'])
materials={}
parts=[]
placements=[]
inventory={}

def material(name):
    if name not in materials:
        m=bpy.data.materials.new("M_"+name)
        m.use_nodes=True
        materials[name]=m
    return materials[name]

def mesh(label,verts,faces,slot,bevel=0):
    data=bpy.data.meshes.new(label)
    data.from_pydata(verts,[],faces)
    data.update()
    bm=bmesh.new()
    bm.from_mesh(data)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    if bevel:
        bmesh.ops.bevel(bm,geom=list(bm.edges),offset=bevel,segments=1 if slot=='Crowbar' else 2,affect='EDGES',clamp_overlap=True)
    bm.to_mesh(data)
    bm.free()
    data.materials.append(material(slot))
    obj=bpy.data.objects.new(label,data)
    bpy.context.collection.objects.link(obj)
    parts.append(obj)
    return obj

def extrude(profile,axis,a,b,slot,bevel=0):
    verts=[]
    for depth in (a,b):
        for u,v in profile:
            p=[u,v]
            p.insert(axis,depth)
            verts.append(p)
    n=len(profile)
    faces=[tuple(range(n)),tuple(range(n,2*n))]
    faces.extend((i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n))
    return mesh(slot,verts,faces,slot,bevel)

def box(p,size,slot='Props_Wood',bevel=.002):
    x,y,z=p
    a,b,c=[s/2 for s in size]
    return extrude([(x-a,y-b),(x+a,y-b),(x+a,y+b),(x-a,y+b)],2,z-c,z+c,slot,bevel)

def turn(profile,p,slot,sides=24,axis=2,knurl=0):
    verts=[]
    for h,r in profile:
        for j in range(sides):
            angle=2*pi*j/sides
            radius=r+knurl*(j%2)
            v=[cos(angle)*radius,sin(angle)*radius]
            v.insert(axis,h)
            verts.append(Vector(v)+Vector(p))
    faces=[tuple(range(sides)),tuple(range(len(verts)-sides,len(verts)))]
    for i in range(len(profile)-1):
        for j in range(sides):
            k=i*sides+j
            l=i*sides+(j+1)%sides
            faces.append((k,l,l+sides,k+sides))
    return mesh(slot,verts,faces,slot)

def activate(o):
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.context.view_layer.objects.active=o

def place(name,x=0,y=0,z=0,angle=0):
    placements.append(dict(module=name,xyz=[x,y,z],yaw=angle))

def finish(name,unique=False,prop=False):
    bpy.ops.object.select_all(action='DESELECT')
    for ob in parts: ob.select_set(True)
    bpy.context.view_layer.objects.active=parts[0]
    if len(parts)>1: bpy.ops.object.join()
    parts.clear()
    obj=bpy.context.object
    obj.name=name
    data=obj.data
    data.name=name
    bm=bmesh.new()
    bm.from_mesh(data)
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    bm.to_mesh(data)
    bm.free()
    data.update()
    base=data.uv_layers.new(name='UV0')
    for face in data.polygons:
        axis=max(range(3),key=lambda i:abs(face.normal[i]))
        axes=[i for i in range(3) if i!=axis]
        for idx in face.loop_indices:
            co=data.vertices[data.loops[idx].vertex_index].co
            base.data[idx].uv=(co[axes[0]],co[axes[1]])
    light=data.uv_layers.new(name='UV1')
    data.uv_layers.active_index=1
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=radians(44),margin_method='FRACTION',
        island_margin=CONFIG['padding']/CONFIG['lightmap'],rotate_method='AXIS_ALIGNED')
    bpy.ops.uv.select_all(action='DESELECT')
    bpy.ops.uv.select_overlap(extend=False)
    bm=bmesh.from_edit_mesh(data)
    conflicts=[f for f in bm.faces if any(l.uv_select_vert for l in f.loops)]
    if conflicts:
        # Separate folded bevels before the final exact chart pack.
        layer=bm.loops.layers.uv.active
        for index,face in enumerate(conflicts):
            for loop in face.loops:
                loop[layer].uv.x+=2+index*2
        bmesh.update_edit_mesh(data)
        bpy.ops.uv.select_all(action='SELECT')
        bpy.ops.uv.pack_islands(rotate=False,margin_method='FRACTION',margin=CONFIG['padding']/CONFIG['lightmap'],shape_method='AABB')
    bpy.ops.object.mode_set(mode='OBJECT')
    # Repeated narrow bevels can fold onto adjacent faces after FBX quantisation.
    # A balanced binary atlas reserves an isolated cell for every wall face,
    # with the requested gutter even on the longest run of planks.
    if 'Wall' in name:
        atlas=data.uv_layers[1].data
        faces=sorted(data.polygons,key=lambda face:face.area,reverse=True)
        padding=CONFIG['padding']/CONFIG['lightmap']
        def pack(faces,x,y,w,h):
            if len(faces)==1:
                margin=padding*.5
                corners=((x+margin,y+margin),(x+w-margin,y+margin),(x+margin,y+h-margin))
                for idx,uv in zip(faces[0].loop_indices,corners):
                    atlas[idx].uv=uv
                return
            first,second=faces[::2],faces[1::2]
            if w>=h:
                pack(first,x,y,w/2,h)
                pack(second,x+w/2,y,w/2,h)
            else:
                pack(first,x,y,w,h/2)
                pack(second,x,y+h/2,w,h/2)
        pack(faces,0,0,1,1)
    if unique:
        for a,b in zip(data.uv_layers[0].data,data.uv_layers[1].data): a.uv=b.uv
    data.uv_layers.active_index=0
    data.uv_layers[0].active_render=True
    dest=(props if prop else out)/(name+'.fbx')
    if name=='Crowbar': bake_rust(obj,dest.parent)
    bpy.ops.export_scene.fbx(filepath=str(dest),use_selection=True,axis_forward='-Z',axis_up='Y',
        apply_scale_options='FBX_SCALE_ALL',mesh_smooth_type='FACE',use_tspace=True,
        bake_anim=False,add_leaf_bones=False,path_mode='RELATIVE',bake_space_transform=True)
    inventory[name]=dict(tris=len(data.polygons),slots=[m.name for m in data.materials],
                         size=list(obj.dimensions),scale=list(obj.scale),file=dest.as_posix())
    print('MODULE',name,len(data.polygons),flush=True)

def bake_rust(obj,dest):
    # Sample the chipped enamel field into the unique atlas. Encode a tangent-space relief normal.
    n=CONFIG['bake_size']
    y,x=np.mgrid[:n,:n]/n
    gen=np.random.default_rng(CONFIG['seed'])
    noise=np.zeros((n,n))
    for freq,weight in [(19,.41),(47,.28),(117,.19),(290,.12)]:
        tile=gen.normal(size=(freq+1,freq+1))
        u,v=x*freq,y*freq
        i,j=u.astype(int),v.astype(int)
        u-=i;v-=j
        noise+=weight*((1-v)*((1-u)*tile[j,i]+u*tile[j,i+1])+v*((1-u)*tile[j+1,i]+u*tile[j+1,i+1]))
    chip=np.clip((noise-.12)*8,0,1)
    paint=np.array([110,47,34])/255
    color=paint+(np.array([.24,.134,.062])-paint)*chip[:,:,None]+noise[:,:,None]*.104
    dy,dx=np.gradient(chip*.47+noise*.27)
    normal=np.stack((-dx,-dy,np.ones_like(dx)),axis=2)
    normal=.5+.5*normal/np.linalg.norm(normal,axis=2,keepdims=True)
    mask=np.stack((.09+.48*chip,1-.2*chip,np.ones_like(x),.46-.27*chip),axis=2)
    mat=material('Crowbar')
    tree=mat.node_tree
    bsdf=tree.nodes.get('Principled BSDF')
    for suffix,pixels in [('BaseColor',color),('Normal',normal),('Mask',mask)]:
        image=bpy.data.images.new('Crowbar_'+suffix,n,n,alpha=True)
        image.colorspace_settings.name='Non-Color' if suffix!='BaseColor' else 'sRGB'
        image.alpha_mode='CHANNEL_PACKED'
        rgba=np.ones((n,n,4),np.float32)
        rgba[:,:,:pixels.shape[2]]=np.clip(pixels,0,1)
        image.pixels.foreach_set(rgba.ravel())
        image.filepath_raw=str((dest/('Crowbar_'+suffix+'.png')).resolve())
        image.file_format='PNG'
        image.save()
        node=tree.nodes.new('ShaderNodeTexImage')
        node.image=image
        if suffix=='BaseColor':tree.links.new(node.outputs[0],bsdf.inputs['Base Color'])
        if suffix=='Normal':
            bump=tree.nodes.new('ShaderNodeNormalMap')
            tree.links.new(node.outputs[0],bump.inputs['Color'])
            tree.links.new(bump.outputs[0],bsdf.inputs['Normal'])
        if suffix=='Mask':
            split=tree.nodes.new('ShaderNodeSeparateColor')
            tree.links.new(node.outputs[0],split.inputs[0])
            tree.links.new(split.outputs[0],bsdf.inputs['Metallic'])
            inv=tree.nodes.new('ShaderNodeMath')
            inv.operation='SUBTRACT'
            inv.inputs[0].default_value=1
            tree.links.new(node.outputs[1],inv.inputs[1])
            tree.links.new(inv.outputs[0],bsdf.inputs['Roughness'])

def wall(name,length):
    box((.0105,length/2,1.225),(.02,length,2.45),'Plaster',0)
    count=math.ceil(length/CONFIG['plank'])
    for i in range(count):
        a=i*.09
        b=min(length,a+.09)
        if b-a<.004:continue
        face=-.018+rng.uniform(-.001,.001)
        section=[(face+.0015,a),(face,a+.0015),(face,b-.0015),(face+.0015,b),(face+.018,b),(face+.018,a)]
        extrude(section,2,.12,.92,'Wainscot',.002)
    profiles=[
      [(0,0),(-.02,0),(-.02,.126),(-.023,.13),(-.023,.136),(-.018,.14),(-.016,.15),(0,.15)],
      [(0,.89),(-.021,.89),(-.022,.898),(-.018,.905),(-.018,.916),(-.022,.923),(-.029,.927),(-.03,.936),(-.028,.943),(-.03,.95),(0,.95)],
      [(0,2.39),(-.012,2.39),(-.017,2.406),(-.037,2.429),(-.053,2.434),(-.06,2.45),(0,2.45)]]
    for profile in profiles:extrude(profile,1,0,length,'PaintedTrim',.001)
    # Two jagged selvages leave patches of the underlying plaster visible.
    for i in range(math.ceil(length/.54)):
        a=i*.54;b=min(length,a+.54)
        rows=[]
        for j in range(31):
            z=.94+j*.05
            gap=rng.uniform(.003,.029) if j in (8,9,10,23,24,25,26) else .0006
            rows.extend([(0,a,z),(0,b-min(gap,(b-a)/2),z)])
        mesh('Paper',rows,[(k,k+2,k+3,k+1) for k in range(0,60,2)],'Wallpaper')
    finish(name)

def paper_position(n,side):
    left=[(5.23,1.95),(1.94,1.45),(2.12,2.04),(2.03,1.05),(3.88,1.11),(4.06,1.65),(3.79,2.09),(5.36,1.31)]
    right=[(1.29,1.69),(4.61,2.05),(4.81,1.30),(1.53,2.04),(2.62,1.75),(1.44,1.02),(3.57,2.10),(2.03,1.37)]
    return (right if side>0 else left)[n]

def peel(n):
    local=random.Random(CONFIG['seed']+n*73)
    width=local.uniform(.055,.124)
    length=local.uniform(.125,.29)
    sweep=radians(local.uniform(72,134))
    twist=local.uniform(-.25,.25)
    x=z=0
    verts=[];faces=[]
    for i in range(25):
        t=i/24
        if i:
            tilt=sweep*((i-.5)/24)**2.5
            x+=length/24*sin(tilt)
            z+=length/24*cos(tilt)
        for j in range(5):
            y=width*(j/4-.5)*(1-.51*t*t)+local.uniform(-.0016,.0016)
            curl=x+y*twist*t*t+.0016*t*sin(j*1.5+i*.29)
            jagged=local.uniform(-.014,.009)*t**9
            verts.append((max(.0004,curl),y+width*.15*t*t,z+jagged))
            if i*j:
                k=i*5+j
                faces.append((k-6,k-5,k,k-1))
    obj=mesh('Peel',verts,faces,'Wallpaper')
    obj.data.materials.append(material('PaperBacking'))
    activate(obj)
    for f in obj.data.polygons:f.use_smooth=True
    mod=obj.modifiers.new('Paper thickness','SOLIDIFY')
    mod.thickness=.0004;mod.material_offset=1
    bpy.ops.object.modifier_apply(modifier=mod.name)
    finish('Curl%02d'%n)

def doors():
    for sign in (-1,1):
        extrude([(sign*.40,0),(sign*.49,0),(sign*.49,2.14),(sign*.40,2.05)],0,-.039,.081,'PaintedTrim',.003)
        for offset in (.412,.468,.482):
            box((-.044,sign*offset,1.035),(.012,.009,2.07),'PaintedTrim',.002)
        box((-.031,sign*.445,.092),(.052,.096,.184),'PaintedTrim',.002)
    for z in (2.062,2.118,2.132):
        box((-.044,0,z),(.012,.96,.009),'PaintedTrim',.002)
    extrude([(-.49,2.14),(-.40,2.05),(.40,2.05),(.49,2.14)],0,-.039,.081,'PaintedTrim',.003)
    box((.012,0,2.25),(.026,.8,.4),'Plaster')
    finish('Casing')
    box((0,.4,1.015),(.04,.8,2.03),'Door',.003)
    for s in (-1,1):
        for y in (.224,.576):
            for z,h in ((.48,.72),(1.483,.87)):
                for offset,w,dh in ((.021,.302,0),(.026,.28,.024),(.031,.246,.058)):
                    box((s*offset,y,z),(.007,w,h-dh),'Door',.002)
        def hardware(profile):
            turn([(s*x,r) for x,r in profile],(0,.733,.94),'Metal_DarkBronze',24,0)
        hardware([(.02,.0325),(.027,.0325),(.03,.025),(.033,.011),(.052,.011),(.059,.02),(.07,.0275),(.084,.024),(.094,.011),(.095,.003)])
        box((s*.024,.733,.855),(.01,.038,.066),'Metal_DarkBronze')
    finish('Door',True)

def floor_and_ceiling():
    for i in range(11):
        x=-.66+i*.12
        y=-1.
        while y<9.499:
            end=min(9.5,y+rng.uniform(.9,2.4))
            if 9.5-end<.9:end=9.5
            z=rng.uniform(-.0015,.0015)
            extrude([(x,-.026),(x+.1185,-.026),(x+.1185,z),(x+.059,z-.001),(x,z)],1,y,end-.0015,'Floor',.0007)
            y=end
    finish('PlankFloor')
    place('PlankFloor')
    box((0,4.25,2.48),(1.33,10.5,.06),'Plaster')
    for y in (.6,2.4,4.4,7.55):
        x=rng.uniform(-.28,.28)
        verts=[(x,y,2.433)]
        for j in range(23):
            a=j*2*pi/23
            verts.append((x+.21*cos(a)*rng.uniform(.6,1.3),y+.36*sin(a)*rng.uniform(.6,1.3),2.449))
        mesh('Sag',verts,[(0,1+j,1+(j+1)%23) for j in range(23)],'Plaster')
        for j in range(12):
            u=x+rng.uniform(-.22,.22);v=y+rng.uniform(-.4,.4)
            mesh('Flake',[(u,v,2.449),(u+.041,v+.024,2.442),(u+.015,v+.065,2.449)],[(0,1,2)],'Plaster')
    turn([(0,.065),(-.025,.065),(-.032,.022),(-.091,.02)],(0,3.1,2.45),'Metal_DarkBronze')
    turn([(0,.016),(-.03,.034),(-.056,.031),(-.075,.013),(-.076,.001)],(0,3.1,2.36),'Plaster')
    finish('Ceiling')
    place('Ceiling')

def furniture():
    for name,w,d,h in [('Dresser',1.1,.49,.91),('SideTable',.36,.26,.72),('Chair',.46,.46,.46)]:
        box((0,0,h-.023),(w,d,.046),bevel=.005)
        for s in (-1,1):
            for t in (-1,1):
                turn([(0,.019),(.035,.024),(.058,.017),(h-.09,.027),(h-.043,.03)],(s*(w/2-.045),t*(d/2-.045),0),'Props_Wood',12)
        if name=='Chair':
            for i in range(6):box((-.195+i*.078,.197,.673),(.029,.032,.46))
            box((0,.197,.9),(.46,.047,.1))
        else:
            for j in range(4 if name=='Dresser' else 1):
                z=h-.137-.181*j
                box((0,0,z),(w-.035,d-.025,.176))
                box((0,-d/2,z),(w-.063,.028,.154))
                turn([(0,.019),(-.02,.013),(-.032,.018)],(0,-d/2,z),'Metal_DarkBronze',12,1)
        finish(name,True)
    for z in (-.277,.277):box((0,0,z),(.04,.45,.036))
    for y in (-.207,.207):box((0,y,0),(.04,.036,.525))
    box((0,0,0),(.012,.38,.52),'Paper')
    finish('Picture',True)
    box((0,0,0),(.03,.81,.11))
    for y in (-.31,-.1,.1,.31):
        extrude([(0,.015),(-.074,-.055),(-.094,-.019),(-.086,-.017),(-.073,-.038),(0,.032)],1,y-.008,y+.008,'Metal_DarkBronze')
    finish('Hooks',True)
    for k in range(3):
        verts=[];faces=[]
        for i in range(9):
            for j in range(7):
                verts.append((j*.034,i*.035,rng.random()*.007*k))
                n=i*7+j
                if i*j:faces.append((n-8,n-7,n,n-1))
        mesh('Letter',verts,faces,'Paper')
        finish('Letter%d'%k,True)
    for i in range(30):
        x=rng.uniform(-.13,.13);y=rng.uniform(-.21,.21)
        mesh('Chip',[(x,y,0),(x+.016,y+.014,.002),(x+.007,y+.034,.006),(x-.009,y+.01,.001)],[(0,1,2),(0,2,3)],'Plaster')
    finish('Debris',True)

def handheld():
    turn([(-.26,.016),(-.257,.019),(-.246,.018),(-.24,.016),(-.106,.016),(-.095,.018),(-.072,.019),(-.046,.0275),(-.009,.0275),(-.005,.025),(-.033,.005)],(0,0,0),'Flashlight',24,1)
    for y in (-.232,-.098,-.034):
        turn([(y,.017 if y<-.05 else .027),(y+.011,.017 if y<-.05 else .027)],(0,0,0),'Flashlight',72,1,.0005)
    turn([(-.005,.024),(0,.024)],(0,0,0),'FlashlightLens',24,1)
    finish('Flashlight',True,True)
    # A continuous swept hexagonal section, with its local origin at the grip.
    path=[(0,-.771,.018,.001),(0,-.65,.011,.009),(0,.08,.011,.01)]
    for j in range(1,17):
        a=pi*j/16
        path.append((.049*(1-cos(a)),.08+.049*sin(a),.011,.01))
    path.extend([(.098,.04,.015,.005),(.096,.012,.017,.002)])
    verts=[];faces=[]
    for i,(x,z,r,t) in enumerate(path):
        a=path[max(0,i-1)];b=path[min(len(path)-1,i+1)]
        angle=math.atan2(b[0]-a[0],b[1]-a[1])
        for j in range(6):
            q=j*pi/3
            verts.append((x+t*cos(q)*cos(angle),r*sin(q),z-t*cos(q)*sin(angle)))
            if i:
                k=i*6+j;l=i*6+(j+1)%6
                faces.append((k-6,l-6,l,k))
    faces.extend([tuple(range(6)),tuple(range(len(verts)-6,len(verts)))])
    mesh('Forged bar',verts,faces,'Crowbar',.0006)
    for s in (-1,1):
        extrude([(s*.003,.015),(s*.015,.015),(s*.018,-.022),(s*.006,-.022)],0,.094,.098,'Crowbar',.00045)
    finish('Crowbar',True,True)

def layout():
    half=CONFIG['width']/2
    for side,openings in [(-1,[(.95,1.75),(4.2,5)]),(1,[(.25,1.05)])]:
        start=-1.
        for i,(lo,hi) in enumerate(openings+[(9.5,9.5)]):
            name=('Left' if side<0 else 'Right')+'Wall'+str(i)
            wall(name,lo-start)
            place(name,side*half,start if side>0 else lo,0,0 if side>0 else 180)
            if hi>lo:
                place('Casing',side*half,(lo+hi)/2,0,0 if side>0 else 180)
                place('Door',side*(half+.034),lo,.01,70 if side<0 and i==0 else 0)
            start=hi
    place('Casing',0,9.5,0,90)
    place('Door',.4,9.534,.01,90)
    for s in (-1,1):box((s*.515,9.523,1.225),(.23,.04,2.45),'Plaster')
    box((-2.125,1.35,-.035),(3,3,.065),'Floor')
    box((-2.125,1.35,2.47),(3,3,.04),'Plaster')
    for y in (-.15,2.85):box((-2.125,y,1.225),(3,.06,2.45),'Plaster')
    box((-3.625,1.35,1.225),(.065,3,2.45),'Plaster')
    finish('SideRoom')
    place('SideRoom')
    place('Dresser',-2.4,2.52,0,-7)
    place('Chair',-1.61,2.17,0,22)
    place('Picture',-.598,3.2,1.6,180)
    place('Hooks',.601,2.5,1.72)
    place('Hooks',-3.56,1.61,1.73,180)
    place('SideTable',.461,6,0,-90)
    for i in range(12):
        place('Letter%d'%(i%3),rng.choice([-.42,.19]),rng.uniform(1.2,8),.004+i*.0008,rng.uniform(-18,32))
    for i in range(13):place('Debris',rng.choice([-.44,.45]),rng.uniform(.4,9),.003)
    for i in range(8):
        peel(i)
        for j in range(2):
            side=1 if (i+j)%2 else -1
            y,height=paper_position(i,side)
            place('Curl%02d'%i,.624*side,y,height,180 if side>0 else 0)
    place('Flashlight',-.2,.42,1.31)

if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('--out',type=Path,required=True)
    args=parser.parse_args(sys.argv[sys.argv.index('--')+1:])
    out=args.out
    props=out.parents[1]/'Props'
    for directory in (out,props,Path('Verify')):directory.mkdir(parents=True,exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    doors()
    floor_and_ceiling()
    furniture()
    handheld()
    layout()
    Path('Tools/Blender/hallway_layout.json').write_text(json.dumps(placements,indent=2))
    Path('Verify/phase_1_modules.json').write_text(json.dumps(inventory,indent=2))
    assert set(materials)==set(SLOTS)
