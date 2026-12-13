"""Reference measurements in display-referred sRGB, using Pillow and NumPy."""
import json
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

ROOT=Path(__file__).resolve().parents[2]
REF=ROOT/'Assets/Reference/ref_trespasser.png'
OUT=ROOT/'Verify'
OUT.mkdir(exist_ok=True)
SIZE=(512,288)
LUMA=np.array([.2126,.7152,.0722])

def canny(image):
    gray=np.asarray(image.resize(SIZE,Image.Resampling.LANCZOS).convert('L').filter(ImageFilter.GaussianBlur(.85)),float)
    a=np.pad(gray,1,mode='edge')
    gx=a[:-2,2:]+2*a[1:-1,2:]+a[2:,2:]-a[:-2,:-2]-2*a[1:-1,:-2]-a[2:,:-2]
    gy=a[2:,:-2]+2*a[2:,1:-1]+a[2:,2:]-a[:-2,:-2]-2*a[:-2,1:-1]-a[:-2,2:]
    mag=np.hypot(gx,gy)
    direction=np.rint(np.arctan2(gy,gx)*4/np.pi).astype(int)%4
    keep=np.zeros_like(gray,dtype=bool)
    for i,(y,x) in enumerate([(0,1),(1,1),(1,0),(1,-1)]):
        keep|=(direction==i)&(mag>=np.roll(mag,(y,x),(0,1)))&(mag>np.roll(mag,(-y,-x),(0,1)))
    keep[[0,-1],:]=False
    keep[:,[0,-1]]=False
    weak=keep&(mag>=17)
    strong=keep&(mag>=44)
    while True:
        connected=weak & (np.asarray(Image.fromarray(strong.astype('uint8')).filter(ImageFilter.MaxFilter(3)))>0)
        if np.array_equal(connected,strong):return strong
        strong=connected

def vanishing(edges):
    # Hough vote for diagonal structural lines. Prefer intersections supported by both slopes.
    y,x=np.where(edges)
    lines=[]
    for angle in range(19,162):
        if abs(angle-90)<12:continue
        a,b=np.cos(np.deg2rad(angle)),np.sin(np.deg2rad(angle))
        rho=np.rint(x*a+y*b).astype(int)+600
        votes=np.bincount(rho,minlength=1201)
        for k in votes.argsort()[-3:]:
            if votes[k]<12: continue
            on=rho==k
            along=np.sort((x[on]*b-y[on]*a))
            runs=np.split(along,np.where(np.diff(along)>6)[0]+1)
            span=max(r[-1]-r[0] for r in runs)
            if span>=19:lines.append((span,angle,k-600,a,b))
    chosen=[]
    for l in sorted(lines,reverse=True):
        if all(abs(l[1]-o[1])>4 or abs(l[2]-o[2])>14 for o in chosen):
            chosen.append(l)
        if len(chosen)>=24: break
    if len(chosen)<2:return None
    length,_,rho,a,b=np.array(chosen).T
    if min(a)*max(a)>=0:return None
    yy,xx=np.mgrid[40:249:2,100:413:2]
    score=np.zeros_like(xx,float)
    for sign in (-1,1):
        group=np.zeros_like(score)
        for u,v,d,w in zip(a,b,rho,length):
            if sign*u>0:group+=w*np.exp(-.5*((u*xx+v*yy-d)/7)**2)
        score=group if sign==-1 else score*group
    idx=np.unravel_index(score.argmax(),score.shape)
    return [int(xx[idx]),int(yy[idx])]

def measure(image):
    rgb=np.asarray(image.convert('RGB'),dtype=np.float32)/255
    lum=rgb@LUMA
    mid=rgb[(lum>.15)&(lum<.75)]
    edge=canny(image)
    result=dict(mean=float(lum.mean()),black_pct=float(100*(lum<.05).mean()),
                white_pct=float(100*(lum>.85).mean()),std=float(lum.std()),
                saturation=float((np.ptp(rgb,axis=2)/np.maximum(rgb.max(axis=2),1e-6)).mean()),
                midtone_rb=float(mid[:,0].mean()/max(mid[:,2].mean(),1e-6)) if len(mid) else None,
                histogram=np.histogram(lum,32,(0,1))[0].tolist(),vanishing_point=vanishing(edge))
    return result,edge

if __name__=='__main__':
    stats,edges=measure(Image.open(REF))
    Image.fromarray(edges.astype('uint8')*255).save(OUT/'reference_edges.png')
    stats['edge_map']='Verify/reference_edges.png'
    Path(__file__).with_name('ref_metrics.json').write_text(json.dumps(stats,indent=2))
    print(stats)
