import numpy as np, sys
from PIL import Image
A="/tmp/npm/e/package/asset/"
sol=np.asarray(Image.open("assets/textures/sol.png"),np.float32)/255
n=1024;out=[]
def P(f,g=False): return np.asarray(Image.open(A+f).convert("L" if g else "RGB").resize((n,n),Image.LANCZOS),np.float32)/255
src=[None,("forrest_ground_03_2k_jpg/forrest_ground_03_nor_2k.jpg","forrest_ground_03_2k_jpg/forrest_ground_03_rough_2k.jpg","forrest_ground_03_2k_jpg/forrest_ground_03_AO_2k.jpg"),
("rock_05_2k_jpg/rock_05_nor_2k.jpg","rock_05_2k_jpg/rock_05_rough_2k.jpg","rock_05_2k_jpg/rock_05_ao_2k.jpg"),
None,("Snow003_2K-JPG/Snow003_2K_Normal.jpg","Snow003_2K-JPG/Snow003_2K_Roughness.jpg",None)]
for i in range(5):
    h=sol[i*n:(i+1)*n,:,3]
    k={0:9,1:5,2:10,3:7,4:4}[i]
    nx=-(np.roll(h,-1,1)-np.roll(h,1,1))*k; ny=-(np.roll(h,-1,0)-np.roll(h,1,0))*k
    r=np.full((n,n),[.9,.95,.8,.85,.6][i]); ao=np.clip(.45+h*.75,0,1)
    if src[i]:
        a=P(src[i][0])*2-1; nx=nx*.5+a[...,0]*1.4; ny=ny*.5-a[...,1]*1.4
        r=P(src[i][1],True)
        if src[i][2]: ao=ao*P(src[i][2],True)
    l=np.sqrt(nx*nx+ny*ny+1)
    out.append(np.dstack([nx/l*.5+.5,ny/l*.5+.5,r,ao]))
Image.fromarray((np.clip(np.concatenate(out),0,1)*255).astype(np.uint8),"RGBA").save("assets/textures/sol_relief.png")
