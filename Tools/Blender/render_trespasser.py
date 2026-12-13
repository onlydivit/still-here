"""Assemble a staged encounter using the rigged FBX and exported baked textures."""
import bpy,math,json
from pathlib import Path
from mathutils import Vector,Matrix,Quaternion
from math import radians
CONFIG=dict(anchor=(-.05,1.45,0),yaw=3,head_roll=13,neck_pitch=6,pitch=2.45,fov=43,height=1.23,samples=12)
root=Path.cwd()
out=root/'Assets/Art/Characters/Trespasser'
bpy.ops.wm.open_mainfile(filepath=str(root/'Verify/Hallway_Clay.blend'))
scene=bpy.context.scene
cam=scene.camera
scene.eevee.taa_render_samples=CONFIG['samples']
cam.data.lens=12/math.tan(radians(CONFIG['fov']/2))
cam.rotation_euler.x=radians(90+CONFIG['pitch'])
cam.location.z=CONFIG['height']
cam.location.x=-.02
cam.rotation_euler.z=radians(-1.2)
rotation=cam.rotation_euler.to_quaternion()
lens=cam.location+rotation@Vector((-.268,-.087,-.42))
aim=(Vector((-.02,1.45,1.51))-lens).normalized()
shell=next(o for o in scene.objects if o.name.startswith('Flashlight') and o.type=='MESH' and not o.hide_render)
shell.location=lens
shell.rotation_euler=aim.to_track_quat('Y','Z').to_euler()
torch=scene.objects['Flashlight source']
torch.location=lens+aim*.019
torch.rotation_euler=aim.to_track_quat('-Z','Y').to_euler()
torch.data.energy=49
torch.data.temperature=4650
spill=scene.objects['Lens scatter']
spill.location=lens+aim*.25+Vector((.1,0,-.15))
spill.data.energy=5.5
bpy.ops.import_scene.fbx(filepath=str(out/'Trespasser.fbx'),use_anim=False)
members=list(bpy.context.selected_objects)
rig=next(o for o in members if o.type=='ARMATURE')
meshes=[o for o in members if o.type=='MESH']
with bpy.data.libraries.load(str(out/'Trespasser.blend'),link=False) as (data,targets):
    targets.materials=[m for m in data.materials if m.startswith('Trespasser_')]
mats={m.name.split('.')[0]:m for m in targets.materials}
for o in meshes:
    for index,old in enumerate(o.data.materials):
        key=old.name.split('.')[0]
        material=next((m for n,m in mats.items() if n==key or n.replace('Trespasser_','')==key),None)
        if material is None:raise RuntimeError((key,list(mats)))
        o.data.materials[index]=material
    # The FBX importer and the blend library can receive numeric ID suffixes.
    for node in material.node_tree.nodes:
        if node.type=='TEX_IMAGE':
            node.image.filepath=str(out/'Textures'/(Path(node.image.filepath).name))
            if not Path(node.image.filepath).exists():raise FileNotFoundError(node.image.filepath)
def rotate_world(name,axis,degrees):
    b=rig.pose.bones[name]
    prev=b.matrix.to_quaternion()
    b.rotation_mode='QUATERNION'
    b.rotation_quaternion=b.rotation_quaternion@Quaternion(prev.inverted()@Vector(axis),radians(degrees))
    bpy.context.view_layer.update()
def point(name,direction):
    b=rig.pose.bones[name]
    d=Vector(direction).normalized()
    q=(b.tail-b.head).normalized().rotation_difference(d)
    basis=b.matrix.to_quaternion()
    b.rotation_mode='QUATERNION'
    b.rotation_quaternion=b.rotation_quaternion@basis.inverted()@q@basis
    bpy.context.view_layer.update()
for side,sign in [('l',1),('r',-1)]:
    point('upperarm_'+side,(sign*.19,.022,-1))
    point('lowerarm_'+side,(sign*.012,-.17,-1))
    point('hand_'+side,(sign*.06,-.13,-1))
rotate_world('spine_02',(1,0,0),4)
rotate_world('neck_01',(1,0,0),CONFIG['neck_pitch'])
rotate_world('head',(0,1,0),CONFIG['head_roll'])
rotate_world('pelvis',(0,1,0),2)
rig.location=CONFIG['anchor'];rig.rotation_euler.z+=radians(CONFIG['yaw'])
bpy.context.view_layer.update()
socket=next(o for o in members if o.name.startswith('Socket_RightHand_Crowbar'))
grip=socket.matrix_world.translation.copy()
bpy.ops.import_scene.fbx(filepath=str(root/'Assets/Art/Props/Crowbar.fbx'),bake_space_transform=True,use_anim=False)
bar=bpy.context.selected_objects[0]
bar.parent=socket
bar.matrix_world=Matrix.Translation(grip)@Matrix.Rotation(radians(30),4,'Y')@Matrix.Rotation(radians(-23),4,'X')
meshes.append(bar)
for o in meshes:
    o.hide_set(False);o.hide_render=False
scene.render.image_settings.color_mode='RGB'
def shot(suffix):
    scene.render.filepath=str(root/'Verify'/('phase_1.5'+suffix+'.png'))
    bpy.ops.render.render(write_still=True)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(root/'Verify/Trespasser_Encounter.blend'))
shot('')
for light in scene.objects:
    if light.type=='LIGHT':
        # Eevee light linking keeps the actor visible and removes only its shadow.
        blockers=bpy.data.collections.new('Environment blockers')
        for ob in scene.objects:
            if ob.type=='MESH' and ob not in meshes and not ob.hide_render:blockers.objects.link(ob)
        light.light_linking.blocker_collection=blockers
shot('_unshadowed')
w=bpy.data.materials.new('Coverage white')
w.use_nodes=True
tree=w.node_tree
emit=tree.nodes.new('ShaderNodeEmission')
tree.links.new(emit.outputs[0],tree.nodes.get('Material Output').inputs[0])
for obj in scene.objects:
    if obj.type=='MESH':
        if obj not in meshes:obj.hide_render=True
        else:
            obj.data.materials.clear()
            obj.data.materials.append(w)
scene.world.use_nodes=False
scene.world.color=(0,0,0)
scene.view_settings.view_transform='Standard'
scene.view_settings.look='None'
scene.view_settings.exposure=0
shot('_mask')
