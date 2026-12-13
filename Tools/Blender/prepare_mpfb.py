"""Run in Blender with the MPFB extension and system CC0 library enabled."""
from pathlib import Path
import importlib
import bpy

CONFIG = dict(age=.5, gender=1.0, weight=.35, muscle=.33, rig="game_engine",
              outfit="male_casualsuit05", footwear="shoes01", skin="young_caucasian_male")
mpfb = next(a.module for a in bpy.context.preferences.addons if a.module.endswith(".mpfb"))
services=importlib.import_module(mpfb+".services")
H=services.HumanService
base=Path(services.LocationService.get_user_data())
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=True)
p=services.TargetService.get_default_macro_info_dict()
p.update({k:CONFIG[k] for k in ('age','gender','weight','muscle')})
body=H.create_human(macro_detail_dict=p)
H.set_character_skin(str(base/'skins'/CONFIG['skin']/(CONFIG['skin']+'.mhmat')),body,skin_type='GAMEENGINE')
H.add_builtin_rig(body,CONFIG['rig'])
rig=body.parent
rig.name='TrespasserRig'
def fit(file,kind):
    return H.add_mhclo_asset(str(base/file),body,asset_type=kind,subdiv_levels=0,material_type='GAMEENGINE')
eyes=fit('eyes/low-poly/low-poly.mhclo','Eyes')
for key in ['outfit','footwear']:
    name=CONFIG[key]
    fit(f'clothes/{name}/{name}.mhclo','Clothes').name=key
body.name='Base'
eyes.name='Eyes'
for ob in (body,eyes,bpy.data.objects['outfit'],bpy.data.objects['footwear']):
    for m in ob.modifiers: m.show_viewport=False
bpy.context.view_layer.update()
deps=bpy.context.evaluated_depsgraph_get()
for ob in (body,eyes,bpy.data.objects['outfit'],bpy.data.objects['footwear']):
    mesh=bpy.data.meshes.new_from_object(ob.evaluated_get(deps),preserve_all_data_layers=True,depsgraph=deps)
    ob.modifiers.clear()
    ob.data=mesh
    print('FITTED',ob.name,len(mesh.vertices),[round(min(v.co[i] for v in mesh.vertices),3) for i in range(3)],[round(max(v.co[i] for v in mesh.vertices),3) for i in range(3)])
    for mat in ob.data.materials:
        for node in mat.node_tree.nodes:
            if node.type=='TEX_IMAGE' and node.image: print('MAP',node.image.filepath)
    ob.data.materials.clear()
for im in list(bpy.data.images):
    if im.type=='IMAGE' and im.filepath:
        print('IMAGE',im.name,im.filepath)
        im.pack()
        im.use_fake_user=True
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(Path('Library/MPFB_Fitted.blend').resolve()))
