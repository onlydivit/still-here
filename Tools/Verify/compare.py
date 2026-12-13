"""Compare a still to the reference. Optional auxiliary passes live beside the still."""
import argparse,json
from pathlib import Path
import numpy as np
from PIL import Image,ImageFilter,ImageDraw
from ref_metrics import REF,OUT,SIZE,ROOT,LUMA,measure

parser=argparse.ArgumentParser()
parser.add_argument('render',type=Path)
parser.add_argument('--phase',choices=['1','1.5','2','3','4','5'],required=True)
args=parser.parse_args()
phase=args.phase
prefix=OUT/f'phase_{phase}'
ref=json.loads(Path(__file__).with_name('ref_metrics.json').read_text())
image=Image.open(args.render).convert('RGB')
stats,edge=measure(image)
refedge=np.array(Image.open(OUT/'reference_edges.png'))>0
def dilate(e):
    return np.array(Image.fromarray(e.astype('uint8')).filter(ImageFilter.MaxFilter(7)))>0
def coverage(a,b):
    return np.count_nonzero(a&dilate(b))/max(1,np.count_nonzero(a))
p=coverage(edge,refedge)
r=coverage(refedge,edge)
stats['edge_f1']=2*p*r/max(1e-10,p+r)
stats['histogram_correlation']=float(np.corrcoef(ref['histogram'],stats['histogram'])[0,1])
vp=stats['vanishing_point']
if vp and ref['vanishing_point']:
    stats['vp_error']=float(np.max(np.abs(np.subtract(vp,ref['vanishing_point']))/SIZE))
Path(str(prefix)+'_metrics.json').write_text(json.dumps(stats,indent=2))
a=Image.open(REF).convert('RGB').resize(SIZE,Image.Resampling.LANCZOS)
b=image.resize(SIZE,Image.Resampling.LANCZOS)
overlay=Image.fromarray(np.stack([refedge,edge,edge],axis=2).astype('uint8')*255)
result=Image.new('RGB',(2*SIZE[0],2*SIZE[1]))
for i,im in enumerate((a,b,Image.blend(a,b,.5),overlay)):
    result.paste(im,((i%2)*SIZE[0],(i//2)*SIZE[1]))
result.save(str(prefix)+'_compare.png')
lines=[f'# Still Here · Phase {phase}','','| Check | Result | Measurement |','|---|---|---|']
def check(label,ok,value):
    state='BLOCKED' if ok is None else 'PASS' if ok else 'FAIL'
    lines.append(f'| {label} | {state} | {value} |')
check('Resolution',image.size==(1920,1080),str(image.size))
err=stats.get('vp_error')
check('Vanishing point',err<=.04 if err is not None else None,
      f"{vp} vs {ref['vanishing_point']} at 512 × 288, max axis error {err:.2%}" if err!=None else 'Insufficient Hough lines')
check('Edges',stats['edge_f1']>=.35,f"3 px tolerance F1 {stats['edge_f1']:.3f}, precision {p:.3f}, recall {r:.3f}")
if phase=='1':
    modules=json.loads((OUT/'phase_1_import.json').read_text())
    slots={'M_'+s for s in 'Wallpaper PaperBacking Plaster Wainscot PaintedTrim Door Floor Metal_DarkBronze Props_Wood Paper Flashlight FlashlightLens Crowbar'.split()}
    valid=[n for n,v in modules.items() if (ROOT/v['file']).is_file() and v['import_tris']==v['tris']]
    check('FBX round trip',len(valid)==len(modules)==29,f'{len(valid)} of 29 modules')
    actual=set().union(*(v['import_slots'] for v in modules.values()))
    check('Material names',slots==actual,f'{len(actual)} unique names, differences {sorted(slots^actual)}')
    bad=[n for n,v in modules.items() if v['overlap_loops'] or v['uv_layers']!=['UV0','UV1']]
    check('Lightmap UVs',not bad,f'Blender overlap selection flagged {len(bad)} modules {bad}')
    bad=[n for n,v in modules.items() if not np.allclose(v['import_scale'],1) or not np.allclose(v['size'],v['import_size'],atol=.0001)]
    check('Blender FBX import scale',not bad,f'Unit scale and size, exceptions {bad}')
    for name,budget in [('Crowbar',2000),('Flashlight',3000)]:
        count=modules[name]['import_tris']
        check(name,count<=budget,f'{count} / {budget} triangles, {max(modules[name]["import_size"]):.3f} m')
    textures=[ROOT/'Assets/Art/Props'/f'Crowbar_{s}.png' for s in ['BaseColor','Normal','Mask']]
    check('Baked prop maps',all(t.is_file() and Image.open(t).size==(1024,1024) for t in textures),'Base color, tangent normal, packed mask · 1024²')
if phase in ['2','3','4','5']:
    for key,limit in [('mean',.15),('std',.15),('saturation',.2),('midtone_rb',.1)]:
        val=stats[key]
        check(key,abs(val/ref[key]-1)<=limit if val!=None else None,f'{val} vs {ref[key]}')
    check('Crushed blacks',abs(stats['black_pct']-ref['black_pct'])<=10,f"{stats['black_pct']:.2f}%")
    check('Histogram',stats['histogram_correlation']>=.8,str(stats['histogram_correlation']))
if phase in ['1.5','3','4','5']:
    mask=args.render.with_name(args.render.stem+'_mask.png')
    off=args.render.with_name(args.render.stem+'_unshadowed.png')
    if mask.exists() and np.asarray(Image.open(mask).convert('L')).max()>127:
        y,x=np.where(np.asarray(Image.open(mask).convert('L'))>127)
        top=y.min()/image.height
        center=(x.min()+x.max())/(2*image.width)
        check('Framing',.03<=top<=.08 and .45<=center<=.55 and y.max()==image.height-1,f'top {top:.2%}, center {center:.2%}, bottom {y.max()}')
    else:check('Framing',None,'Mask pass missing or empty')
    if off.exists():
        region=(round(.58*image.width),0,round(.8*image.width),round(.55*image.height))
        base=np.asarray(Image.open(off).convert('RGB').crop(region))@LUMA
        dark=np.asarray(image.crop(region))@LUMA
        fraction=np.mean((base>0)&(dark<=.7*base))
        check('Shadow',fraction>=.12,f'{fraction:.2%} darkened')
    else:check('Shadow',None,'Missing unshadowed pass')
print('\n'.join(lines))
if phase=='1':
    lines+=['','## Imported triangle counts','','| Module | Triangles |','|---|---:|']
    for name,v in modules.items():lines.append(f'| {name} | {v["import_tris"]} |')
    lines+=['','The edge check uses a symmetric F1 score with a three-pixel tolerance. The reference includes the intruder. Phase 1 contains the empty clay hallway.','']
notes=Path(str(prefix)+'_review.md')
if notes.exists():lines.append(notes.read_text(encoding='utf-8'))
Path(str(prefix)+'_report.md').write_text('\n'.join(lines),encoding='utf-8')
