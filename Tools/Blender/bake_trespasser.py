"""Bake CC0 material variants in UV space. Requires NumPy and Pillow."""
from pathlib import Path
from PIL import Image
from io import BytesIO
from zipfile import ZipFile
import os
import numpy as np

CONFIG=dict(size=2048,seed=136,mask='#D8C9A3',coat='#4E4232',hood='#5E574C',shirt='#4A4436',pants='#4B4535')
dest=Path(os.environ.get('STILL_HERE_MODEL','Assets/Art/Characters/Trespasser'))/'Textures'
dest.mkdir(exist_ok=True,parents=True)
pack=ZipFile('Library/makehuman_system_assets_cc0.zip')
N=CONFIG['size']
rng=np.random.default_rng(CONFIG['seed'])
def source(name):
    pic=Image.open(BytesIO(pack.read(name))).convert('RGB').resize((N,N),Image.Resampling.LANCZOS)
    return np.asarray(pic,dtype='f')/255
def noise(scale):
    a=rng.random((scale,scale),dtype='f')
    return np.asarray(Image.fromarray(a).resize((N,N),Image.Resampling.BICUBIC))
def save(name,kind,a):
    Image.fromarray((np.clip(a,0,1)*255+.5).astype('uint8')).save(dest/f'{name}_{kind}.png',compress_level=2)
def tint(hexcolor):return np.array(list(bytes.fromhex(hexcolor[1:])),dtype='f')/255
def maps(name,base,height,ao,gloss,norm=None):
    dy,dx=np.gradient(height)
    n=np.stack([-dx,dy,np.ones_like(dx)],axis=-1)
    if norm is not None:n[:,:,:2]+=norm[:,:,:2]*2-1
    n/=np.linalg.norm(n,axis=-1,keepdims=True)
    save(name,'BaseColor',base)
    save(name,'Normal',n*.5+.5)
    save(name,'Mask',np.stack([np.zeros_like(dx),ao,np.ones_like(dx),np.broadcast_to(gloss,dx.shape)],axis=-1))
    print('BAKED',name,flush=True)
u,v=np.meshgrid(np.arange(N,dtype='f')/N,1-np.arange(N,dtype='f')/N)
grit=noise(1100)-.5
dirt=noise(19)*.55+noise(92)*.35+grit*.25
wear=np.clip((dirt-.49)*3.7,0,1)
eyes=source('eyes/materials/brown_eye.png')
maps('Eyes',eyes,grit*.003,np.ones_like(u),.95)
skin=source('skins/young_caucasian_male/young_lightskinned_male_diffuse.png')
maps('Skin',skin*np.array([.95,.99,.98],dtype='f')*(1-.53*wear[:,:,None]),grit*.1,1-.34*wear,.29)
del eyes,skin
# Domain-warped Voronoi borders trace the chips in the shell.
x=(u+.014*noise(17)+.002*noise(140))*17
y=(v+.017*noise(21)+.002*noise(170))*23
ix=np.floor(x).astype('i');iy=np.floor(y).astype('i')
jitter=rng.random((32,32,2),dtype='f')
near=np.full_like(x,100);second=near.copy()
for i in [-1,0,1]:
    for j in [-1,0,1]:
        sx=ix+i;sy=iy+j
        a=(sx+jitter[sx,sy,0]-x)**2+(sy+jitter[sx,sy,1]-y)**2
        second=np.minimum(second,np.maximum(near,a))
        near=np.minimum(near,a)
crack=np.clip(1-(np.sqrt(second)-np.sqrt(near))/.026,0,1)*(.26+.74*noise(11))
sockets=np.exp(-((np.abs(u-.5)-.154)/.107)**2-((v-.536)/.073)**2)
grime=.70*crack+.20*wear+.11*dirt
shell=tint(CONFIG['mask'])*(1-grime[:,:,None])
shell+=(tint('#2A211C')-shell)*np.clip(sockets[:,:,None]*1.65,0,1)
lip_y=.196+.023*(np.abs(u-.5)/.145)**1.6+.003*np.cos(u*57)
mouth=np.exp(-((v-lip_y)/.009)**2)*np.clip(1-(np.abs(u-.5)/.164)**6,0,1)
nostrils=np.exp(-((np.abs(u-.5)-.052)/.024)**2-((v-.300)/.013)**2)
shell*=1-.92*mouth[:,:,None]-.67*nostrils[:,:,None]
# Project an irregular rim, under-eye staining and asymmetric hairline fractures onto the facial UVs.
ridge=np.exp(-((v-lip_y+.026)/.017)**2)*np.clip(1-(np.abs(u-.5)/.13)**4,0,1)
rim=np.exp(-((np.sqrt(((u-.5)/.407)**2+((v-.52)/.494)**2)-.93)/.095)**2)
stains=np.exp(-((np.abs(u-.5)-.157)/.121)**2-((v-.469)/.052)**2)
fracture=np.zeros_like(u)
for seed_x,low,high,slope in [(.29,.48,.91,-.21),(.685,.18,.54,.33),(.57,.65,.995,.19),(.405,.04,.21,-.22),(.755,.52,.79,-.38)]:
    line=seed_x+(v-low)*slope+.013*np.sin(v*41+seed_x*73)+.003*np.sin(v*173)+.0016*grit
    envelope=np.clip((v-low)*46,0,1)*np.clip((high-v)*52,0,1)
    fracture=np.maximum(fracture,envelope*np.exp(-((u-line)/.0028)**2))
shell*=((1-.57*fracture-.19*rim-.28*stains+.09*ridge)*.91)[:,:,None]
maps('Mask',shell,grit*.18-crack*2.3-fracture*3.6-mouth*4+ridge*3,
     1-.55*crack-.32*sockets-.24*rim,.32-.15*wear)
del shell,near,second,x,y,ix,iy,crack,sockets
folder='clothes/male_casualsuit05/male_casualsuit05_'
diff=source(folder+'diffuse.png').mean(axis=2)
ao=source(folder+'ao.png').mean(axis=2)
norm=source(folder+'normal.png')
wrinkle=np.abs(noise(45)-.52)
for name in ['Coat','Shirt','Pants','Hood']:
    leather=name=='Coat'
    relief=grit*.16+wrinkle*1.5+noise(190)*.48
    base=tint(CONFIG[name.lower()])*(.6+1.18*diff+.32*grit-.37*wear)[:,:,None]
    if leather:
        # The garment's original creases and seams guide wear on the leather.
        gy,gx=np.gradient(ao)
        seam=np.clip((abs(gx)+abs(gy))*9,0,1)
        patina=noise(180)*.43+noise(38)*.37+noise(12)*.2
        scuffs=np.clip((patina+grit*.3-.68)*5,0,1)
        base*=np.array([.82,.87,.94],dtype='f')
        base+=np.clip((diff-.42)*.46,0,.16)[:,:,None]
        base+=(.11*seam+.18*scuffs)[:,:,None]*tint('#C3B69B')
        relief+=scuffs*.75+grit*.48+seam*.33
    if name=='Hood':
        base*=1.29
        relief+=.15*np.sin(1550*u)*np.sin(1700*v)
    maps(name,base,relief,ao*(1-.32*wear),(.39 if leather else .24)-.16*wear,norm)
hair=tint('#82735C')*(.72+.52*np.sin(530*u+noise(6)*4)+.36*grit)[:,:,None]
maps('Hair',hair,grit*.09,1-.3*wear,.4)
