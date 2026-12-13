"""Bake seamless hallway surface maps and transparent grime decals using the project's artwork."""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT/'Assets/Hallway/Surfaces'
OUT.mkdir(parents=True, exist_ok=True)
N = 2048
rng = np.random.default_rng(207)
y,x = np.mgrid[:N,:N].astype('float32')/N

def field(w,h):
    data = rng.integers(0,256,(h,w),dtype='uint8')
    return np.asarray(Image.fromarray(data).resize((N,N),Image.Resampling.BICUBIC),dtype='float32')/255

def source(name):
    return np.asarray(Image.open(ROOT/'Assets/Textures'/f'{name}.png').convert('RGB').resize((N,N),Image.Resampling.LANCZOS),dtype='float32')

def save(name,values):
    Image.fromarray(np.clip(values,0,255).astype('uint8')).save(OUT/(name+'.png'),compress_level=2)

def maps(name,rgb,height,smooth,metal=0):
    save(name+'_Base',rgb)
    dx=(np.roll(height,-1,1)-np.roll(height,1,1))*1.75
    dy=(np.roll(height,-1,0)-np.roll(height,1,0))*1.75
    nz=1/np.sqrt(dx*dx+dy*dy+1)
    save(name+'_Normal',np.stack((-dx*nz,dy*nz,nz),2)*127.5+127.5)
    mask=np.empty((N,N,4),'uint8')
    mask[:,:,0]=metal
    mask[:,:,1]=np.clip(197+height*43,170,255)
    mask[:,:,2]=255
    mask[:,:,3]=np.clip(smooth*255,0,255)
    save(name+'_Mask',mask)

fine=field(768,768)
grain=field(17,512)
wear=field(18,18)
noise=field(75,75)
paper=source('FloralPaper')
streak=np.maximum(field(185,3)-.58,0)*(.35+.65*np.cos(np.pi*y)**4)
maps('Floral',paper*(.94-streak[:,:,None]*.28),paper.mean(2)/255*.34+fine*.13,.10+wear*.10)
wood=source('OldWalnut')
wood_l=wood.mean(2)/90
maps('Walnut',wood*np.array([.89,.84,.78]),wood_l*.42+grain*.16,.35+wear*.2)
maps('Floor',wood*np.array([.72,.70,.64]),wood_l*.52+fine*.09,.15+.35*np.exp(-((x-.5)/.22)**2)*(.7+.3*wear))
chipped=np.clip((noise*.35+grain*.30+wear*.35-.64)*11,0,1)
paint=np.array([207,201,187])*(.74+.25*wear[:,:,None])*(1-chipped[:,:,None])+wood*chipped[:,:,None]
maps('OldPaint',paint,grain*.16+chipped*.65,.20+wear*.09)
radius=np.sqrt(((x-.56)/.66)**2+((y-.54)/.36)**2)+noise*.035
stain=np.exp(-((radius-.58)/.035)**2)
maps('Plaster',np.array([107,101,90])*(.71+wear*.35-stain*.19)[:,:,None],fine*.35+noise*.12,.035+wear*.035)
for name,tint,rough,metal in [('Bronze',[58,46,36],.55,255),('Backing',[164,144,112],.10,0),('Paper',[174,159,136],.12,0),('Torch',[34,35,32],.37,220)]:
    maps(name,np.array(tint)*(.72+.32*noise+.13*grain)[:,:,None],fine*.19,rough+wear*.05,metal)
for name,tone in [('Damp',[55,42,30]),('Scuff',[146,126,97]),('Scrap',[187,177,150])]:
    edge=np.maximum(0,1-((x-.5)/.5)**2-((y-.5)/.5)**2)
    if name=='Damp': alpha=edge**1.3*np.clip((wear*.6+grain*.4-.25)*1.5,0,1)*170
    elif name=='Scuff': alpha=edge*np.maximum(field(30,650)-.72,0)*550
    else: alpha=((abs(x-.5)<(.37+noise*.035))&(abs(y-.5)<(.39+noise*.025)))*210
    rgb=np.array(tone)*(.8+.26*noise)[:,:,None]
    decal=np.dstack((rgb,alpha))
    Image.fromarray(np.clip(decal,0,255).astype('uint8')).resize((512,512),Image.Resampling.LANCZOS).save(OUT/(name+'_Decal.png'))
