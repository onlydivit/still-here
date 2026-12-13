"""Collect the measured phase checks and authoring controls into one handoff."""
from pathlib import Path
import ast
import re

root=Path(__file__).resolve().parents[2]
verify=root/'Verify'
lines=['# Still Here hallway encounter', '',
       'Open **Still Here → Open Reference Hallway** and enter Play Mode. Click the Game view to look around. WASD moves, Shift runs, Escape releases the cursor, F1 toggles the reference and the bracket keys change its opacity.', '',
       '[Play Mode image](phase_5_play.png) · [Reference comparison](phase_5_compare.png) · [Shadow-off capture](phase_5_unshadowed.png) · [Silhouette](phase_5_mask.png)', '',
       '## Measured checks','', '| Phase | Check | Result | Measurement |','|---|---|---|---|']
for phase in ['1','1.5','2','3','4','5']:
    for row in (verify/f'phase_{phase}_report.md').read_text(encoding='utf-8').splitlines():
        if re.search(r'\| (PASS|FAIL|BLOCKED) \|',row):
            lines.append('| '+phase+' '+row)
lines += ['','The earlier phases record the state of their own deliverables. Phase 5 measures the refined Unity camera still. Its Play Mode image was captured separately with the idle and focus systems running.', '',
          '## Tunable settings','',
          'Edit the look profile in Assets/Hallway/Settings and run **Still Here → Build Reference Hallway** to apply its settings to the saved scene. The builder regenerates the reference scene. Capture the active camera with **Still Here → Capture 1920x1080 Still**.', '',
          '| Control | Saved value |','|---|---|']
profile=root/'Assets/Hallway/Settings/StillHereLookProfile.asset'
scene=(root/'Assets/Scenes/Hallway_Reference.unity').read_text()
for key,value in re.findall(r'^  (\w+): ([^\n]+)',profile.read_text(),re.M):
    if not key.startswith('m_'):
        lines.append(f'| {key} | {value} |')
lines+=['','Additional controls in the scene Inspector and build sources follow.','',
        '| Location | Controls |','|---|---|']
groups={
'HallwayView':['walkSpeed','runSpeed','acceleration','sensitivity'],
'FlashlightRig':['lag','breathFrequency','breathDegrees','focusTime','defaultFocus','bounceEdge','bounceOffset','bounceTowardLens','bounceDrop'],
'TrespasserIdle':['headRoll','neckPitch','breathingHz','breathingDegrees','twitchInterval','twitchDegrees','gazeLimit','gripOffset','gripEuler'],
'ReferenceOverlay':['opacity','visible']}
for group,keys in groups.items():
    entries=[]
    for key in keys:
        found=re.search(r'^  '+key+r': (.*)$',scene,re.M)
        if found:entries.append(key+' '+found[1])
    lines.append('| '+group+' component | '+', '.join(entries)+' |')
lines+=['| PP_HorrorGrade.asset | Tonemapping, color adjustments, lift/gamma/gain, split toning, bloom, vignette, film grain, chromatic aberration, bokeh focus and motion blur. Active override values appear below. |',
        '| PC_RPAsset.asset and PC_Renderer.asset | Forward+, HDR, TAA on the camera, additional shadows with a 4096 atlas and 512/1024/2048 tiers, soft shadows High, SSAO intensity 0.9, radius 0.25, direct lighting 0.3, decals. |',
        '| HallwayTorch.cs and TorchScatter.shadergraph | Cookie resolution, rings, smudge and falloff, lens placement, cone length, depth fade, noise and scattering (12 samples, axial falloff 7.5, density 0.035 x 56), particle count, size, lifetime, noise and emission. The generated cookie and materials are in Assets/Hallway/Generated. |',
        '| HallwayBuilder.cs and HallwaySurfaces.cs | Colliders, probe positions and projection bounds, scene ambient, decal positions, normal strength, texture tiling, material and volume defaults. |',
        '| HallwayTrespasser.cs | Anatomical bone assignments, shoulder slump, arm and finger angles, eye pivots, socket and prop mounting direction, skin and coat surface settings, mask clear coat. The optional humanoid clip path is Assets/Art/Characters/Trespasser/Anim/Idle.fbx. |',
        '| Tools/Blender/hallway_layout.json | Per-module positions in Blender metres and yaw in degrees. The Unity builder converts the axes. |',
        '| Tools/Blender/bake_hallway_surfaces.py and Assets/Hallway/Surfaces | Procedural surface colors, grain, stain density, roughness, normal, AO and decal maps. |',
        '| Tools/Verify/ref_metrics.py and compare.py | Reference sampling, silhouette bounds, Hough vote, edge tolerance, luminance bands, shadow region and pass thresholds. |','','### Volume overrides','']
for part in (root/'Assets/Hallway/Generated/PP_HorrorGrade.asset').read_text().split('--- !u!'):
    name=re.search(r'^  m_Name: (.+)$',part,re.M)
    parameters=re.findall(r'^  (\w+):\n    m_OverrideState: 1\n    m_Value: (.+)$',part,re.M)
    if name and parameters:
        lines.append('- **'+name[1]+'** — '+', '.join(k+' '+v for k,v in parameters)+'.')
lines+=['','### Blender source parameters','']
for path in sorted((root/'Tools/Blender').glob('*.py')):
    code=path.read_text(encoding='utf-8-sig')
    for stmt in ast.parse(code).body:
        if isinstance(stmt,ast.Assign) and any(isinstance(t,ast.Name) and t.id=='CONFIG' for t in stmt.targets):
            config=ast.unparse(stmt.value)
            if config.startswith('dict('):
                config=config[5:-1]
            lines.append('- **'+path.name+'** — '+config+'.')
lines+=['','## Visual review and hand work','']
review=(verify/'phase_5_review.md').read_text(encoding='utf-8')
summary=review.split('## Remaining differences')[0].split('\n\n')
lines.extend(paragraph+'\n' for paragraph in summary if paragraph.startswith(('The comparison','Unity’s editor',"Unity's editor")))
lines+=review.split('## Remaining differences')[-1].strip().splitlines()
(verify/'Still_Here_Final_Report.md').write_text('\n'.join(lines)+'\n',encoding='utf-8')
