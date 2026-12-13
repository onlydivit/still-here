"""Round-trip the exported kit, assemble the reference camera, and render Eevee clay."""
import bpy, bmesh, json, math
from pathlib import Path
from mathutils import Vector
from math import radians, sin,cos

CONFIG=dict(camera=(.10,0,1.55),pitch=-6,yaw=-2,fov=60,near=.03,
            lens=(-.338,.42,-.107),kelvin=4300,outer=58,inner=26,
            watts=143,spill=7.5,exposure=0,clay=.34,ambient=.001,samples=24)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.render.engine='BLENDER_EEVEE'
scene.eevee.taa_render_samples=CONFIG['samples']
scene.render.resolution_x=1920
scene.render.resolution_y=1080
scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG'
scene.view_settings.view_transform='AgX'
scene.view_settings.look='AgX - Medium High Contrast'
scene.view_settings.exposure=CONFIG['exposure']
scene.world=bpy.data.worlds.new('Dark room')
scene.world.color=(CONFIG['ambient'],)*3
inventory=json.loads(Path('Verify/phase_1_modules.json').read_text())
models={}
for name,item in inventory.items():
    bpy.ops.import_scene.fbx(filepath=str(Path(item['file']).resolve()),use_anim=False,use_image_search=False,
                             bake_space_transform=True)
    obj=bpy.context.selected_objects[0]
    obj.name=name
    models[name]=obj
    data=obj.data
    item['import_scale']=list(obj.scale)
    item['import_size']=list(obj.dimensions)
    item['import_tris']=len(data.loop_triangles)
    item['import_slots']=[m.name.split('.')[0] for m in data.materials]
    item['uv_layers']=[layer.name for layer in data.uv_layers]
    data.uv_layers.active_index=1
    bpy.context.view_layer.objects.active=obj
    bpy.context.scene.tool_settings.use_uv_select_sync=False
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.select_all(action='DESELECT')
    bpy.ops.uv.select_overlap(extend=False)
    bm=bmesh.from_edit_mesh(data)
    item['overlap_loops']=sum(int(q.uv_select_vert) for face in bm.faces for q in face.loops)
    bpy.ops.object.mode_set(mode='OBJECT')
    data.uv_layers.active_index=0
    for mat in data.materials:
        shader=mat.node_tree.nodes.get('Principled BSDF')
        for link in list(mat.node_tree.links): 
            if link.to_node==shader:mat.node_tree.links.remove(link)
        shade=CONFIG['clay']
        if name=='Flashlight':shade=.075
        shader.inputs['Base Color'].default_value=(shade,shade,shade,1)
        shader.inputs['Roughness'].default_value=.68
    obj.hide_render=True
    obj.hide_set(True)
    obj.select_set(False)
Path('Verify/phase_1_import.json').write_text(json.dumps(inventory,indent=2))
camera=bpy.data.cameras.new('Reference camera')
camera.sensor_fit='VERTICAL'
camera.sensor_height=24
camera.lens=12/math.tan(radians(CONFIG['fov']/2))
camera.clip_start=CONFIG['near']
cam=bpy.data.objects.new('Camera',camera)
scene.collection.objects.link(cam)
scene.camera=cam
cam.location=CONFIG['camera']
cam.rotation_euler=(radians(90-CONFIG['pitch']),0,radians(-CONFIG['yaw']))
rot=cam.rotation_euler.to_quaternion()
x,y,z=CONFIG['lens']
lens=cam.location+rot@Vector((x,z,-y))
direction=(cam.location+rot@Vector((0,0,-2))-lens).normalized()
for spec in json.loads(Path('Tools/Blender/hallway_layout.json').read_text()):
    obj=models[spec['module']].copy()
    scene.collection.objects.link(obj)
    obj.hide_render=False
    obj.hide_set(False)
    obj.location=spec['xyz']
    obj.rotation_euler=(0,0,radians(spec['yaw']))
    if spec['module']=='Flashlight':
        obj.location=lens
        obj.rotation_euler=direction.to_track_quat('Y','Z').to_euler()
light=bpy.data.lights.new('4300 K flashlight','SPOT')
light.energy=CONFIG['watts']
light.use_temperature=True
light.temperature=CONFIG['kelvin']
light.shadow_soft_size=.014
light.spot_size=radians(CONFIG['outer'])
light.spot_blend=1-(math.cos(radians(CONFIG['inner']/2))-1)/(math.cos(radians(CONFIG['outer']/2))-1)
torch=bpy.data.objects.new('Flashlight source',light)
scene.collection.objects.link(torch)
torch.location=lens+direction*.015
torch.rotation_euler=direction.to_track_quat('-Z','Y').to_euler()
spill=bpy.data.lights.new('Diffuse lens spill','POINT')
spill.energy=CONFIG['spill']
spill.use_temperature=True
spill.temperature=CONFIG['kelvin']
spill.shadow_soft_size=.12
fill=bpy.data.objects.new('Lens scatter',spill)
scene.collection.objects.link(fill)
fill.location=lens+direction*.28+Vector((.21,0,-.31))
scene.render.filepath=str(Path('Verify/phase_1.png').resolve())
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(Path('Verify/Hallway_Clay.blend').resolve()))
bpy.ops.render.render(write_still=True)
