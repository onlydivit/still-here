"""Verify the rest-pose FBX, source material images and posed anchor independently."""
import bpy,json,math
from pathlib import Path
from mathutils import Vector
root=Path.cwd()
out=root/'Assets/Art/Characters/Trespasser'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(out/'Trespasser.fbx'),use_anim=False)
objects=bpy.context.selected_objects
meshes=[o for o in objects if o.type=='MESH']
arm=next(o for o in objects if o.type=='ARMATURE')
def worldpoints(obj):
    return [obj.matrix_world@v.co for v in obj.data.vertices]
points=[p for o in meshes for p in worldpoints(o)]
counts={}
for o in meshes:
    o.data.calc_loop_triangles()
    counts[o.name]=len(o.data.loop_triangles)
socket=next(o for o in objects if o.name.startswith('Socket_RightHand_Crowbar'))
data=dict(height=max(p.z for p in points)-min(p.z for p in points),triangles=counts,total=sum(counts.values()),
          socket=socket.parent_bone,bones=len(arm.data.bones),has_smirk=any(o.data.shape_keys and 'Closed mouth' in o.data.shape_keys.key_blocks for o in meshes))
bpy.ops.wm.open_mainfile(filepath=str(out/'Trespasser.blend'))
maps={}
for o in bpy.context.scene.objects:
    if o.type!='MESH':continue
    for m in o.data.materials:
        if not m or m.name in maps:continue
        vals=[]
        for n in m.node_tree.nodes:
            if n.type=='TEX_IMAGE':
                file=Path(bpy.path.abspath(n.image.filepath))
                vals.append(dict(name=file.name,exists=file.exists(),size=list(n.image.size)))
        maps[m.name]=vals
data['materials']=maps
bpy.ops.wm.open_mainfile(filepath=str(root/'Verify/Trespasser_Encounter.blend'))
arm=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
head=arm.pose.bones['head']
q=head.rotation_quaternion
data['head_rotation_degrees']=math.degrees(q.angle)
data['posed_anchor']=list(arm.location)
scene=bpy.context.scene
data['camera_position']=list(scene.camera.location)
data['vertical_fov']=math.degrees(scene.camera.data.angle_y)
data['unity_avatar']=(root/'Library/TrespasserAvatarCheck/avatar-check.txt').read_text() if (root/'Library/TrespasserAvatarCheck/avatar-check.txt').exists() else 'Unverified'
(root/'Verify/phase_1.5_import.json').write_text(json.dumps(data,indent=2))
print('VERIFIED',data['height'],data['total'],counts['Mask'],data['socket'],data['head_rotation_degrees'],data['unity_avatar'],flush=True)
