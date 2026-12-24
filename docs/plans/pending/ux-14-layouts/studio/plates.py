# Scenery without cars, cut from the five upright Home paintings, for the mode tiles.
from PIL import Image, ImageFilter
import numpy as np
from scipy.ndimage import gaussian_filter
import os
os.chdir(os.path.dirname(os.path.abspath(__file__))); os.makedirs('plates',exist_ok=True)
R='../../../../../public/assets/hero/'
def load(k): return np.asarray(Image.open(R+k+'-tall.webp').convert('RGB')).astype(np.float32)
def clone(a,x0,x1,y0,y1,dx,f=9):
    m=np.zeros(a.shape[:2],np.float32); m[y0:y1,x0:x1]=1; m=gaussian_filter(m,f/2)[...,None]; b=np.roll(a,-dx,axis=1); return a*(1-m)+b*m
def bridge(a,x0,x1,y0,y1,f=10): # carry each row across a plume, with the grain of its neighbour
    L=gaussian_filter(a[:,x0-14:x0].mean(1),(1.2,0)); Q=gaussian_filter(a[:,x1:x1+14].mean(1),(1.2,0)); t=np.linspace(0,1,x1-x0)[None,:,None]; t=t*t*(3-2*t)
    b=a.copy(); fine=a-np.stack([gaussian_filter(a[...,c],(1,16)) for c in range(3)],-1); w=x1-x0; b[:,x0:x1]=L[:,None]*(1-t)+Q[:,None]*t+np.random.default_rng(3).normal(0,2.2,(a.shape[0],w,1))
    m=np.zeros(a.shape[:2],np.float32); m[y0:y1,x0+4:x1-4]=1; m=gaussian_filter(m,f/2)[...,None]; return a*(1-m)+b*m
out={}
a=load('drivers-grid'); a=clone(a,82,166,732,830,88); a=clone(a,712,846,700,830,-140); out['drivers-grid']=a[60:800]
out['door-to-door']=load('door-to-door')[120:742]
a=load('water-jump'); m=np.zeros(a.shape[:2],np.float32); m[446:474,768:866]=1; m=gaussian_filter(m,3)[...,None]; a=a*(1-m)+np.roll(a,-30,axis=0)*m; out['water-jump']=a[60:676]
out['canyon-jump']=load('canyon-jump')[20:604]
a=load('thruster-hop')
for x0,x1 in [(172,280),(318,408),(498,586),(652,746)]: a=bridge(a,x0,x1,775,985)
sky=a[130:480]; low=a[790:1062]; n=70; k=np.linspace(0,1,n)[:,None,None]; k=k*k*(3-2*k)
tone=low[:12].mean((0,1))/sky[-90:].mean((0,1)); ramp=np.linspace(0,1,len(sky))[:,None,None]**2; sky=np.clip(sky*(1+(tone-1)*ramp),0,255)
out['thruster-hop']=np.concatenate([sky[:-n],sky[-n:]*(1-k)+low[:n]*k,low[n:]])
for k,v in out.items():
    im=Image.fromarray(np.clip(v,0,255).astype(np.uint8)); h=round(im.height*2048/im.width); im.resize((2048,h),Image.LANCZOS).filter(ImageFilter.GaussianBlur(1.6)).save(f'plates/{k}.png'); print(k,im.size)
