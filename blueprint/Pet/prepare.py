"""Build clean Q sprites and bind textures from the local reference sheets."""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as nd

here=Path(__file__).parent
out=here/'Models'
out.mkdir(exist_ok=True)
# Left, right, top, bottom, in the original sheet's pixels.
boxes=[
 [(0,193,20,267),(194,332,20,267),(342,512,20,267)],
 [(0,193,76,298),(193,330,76,298),(332,512,76,298)],
 [(0,182,80,310),(182,335,80,310),(335,512,80,310)],
 [(0,183,72,310),(188,340,80,308),(343,512,75,310)],
 [(0,191,78,293),(192,334,80,293),(334,512,80,293)],
 [(126,530,68,611),(545,910,25,611),(940,1310,30,611)],
 [(0,192,62,328),(192,340,58,328),(340,512,60,328)],
 [(193,724,0,724),(816,1400,0,724),(1420,2020,0,724)],
 [(0,193,85,308),(193,338,85,308),(338,512,85,308)]]
def cut(pic,i,j):
 a=np.array(pic.convert('RGB')).astype('int16')
 white=(a.min(2)>231)&(np.ptp(a,2)<24)
 if i==0:white=(a.min(2)>244)&(np.ptp(a,2)<10)
 if i in (1,4):white[-14:]=a[-14:].min(2)>200
 if i==5:
  # Exclude the cast shadow, including the dark part touching each shoe.
  y,x=np.indices(white.shape)
  left,top=boxes[i][j][0],boxes[i][j][2]
  x=x+left
  y=y+top
  feet=[[(235,310),(341,420)],[(618,741)],[(1043,1116),(1159,1233)]][j]
  inside=np.zeros_like(white)
  for start,stop in feet:inside|=(x>=start)&(x<=stop)
  white|=(y>=580)&~inside
  white|=(y>583)&(a[:,:,0]-a[:,:,1]<22)&(a[:,:,2]>a[:,:,1])&(a.min(2)>157)
  if j==0:white|=(x<163)&(y<300)
  if j==1:white|=(y>=586)&(x>738)
  if j==2:white|=(y>=582)&(x>1227)
  if j==2:white|=(x>1281)&(y<163)
 src=np.zeros_like(white)
 src[0,:]=src[-1,:]=src[:,0]=src[:,-1]=True
 mask=~nd.binary_propagation(src&white,mask=white)
 ids,n=nd.label(mask,np.ones((3,3)))
 area=np.bincount(ids.ravel());area[0]=0
 mask=np.isin(ids,np.where(area>max(7,area.max()*.0018))[0])
 # Only remove white paper in the open loops in the source illustrations.
 # The coordinates here are in a centred 240-unit reference, not the atlas.
 box=Image.fromarray(mask).getbbox()
 l,t,r,b=box
 Y,X=np.indices(mask.shape)
 X=(X-(l+r)*.5)*240/(b-t)
 Y=(Y-t)*240/(b-t)
 gaps={
  (0,0):[(80,138,11,10),(70,113,8,9)],(0,1):[(53,138,9,9),(59,157,6,6)],
  (1,0):[(71,110,15,12),(80,137,15,9),(89,171,10,10)],
  (1,1):[(-31,15,17,13),(65,132,11,10),(65,154,11,12),(62,181,12,12)],
  (2,0):[(78,138,19,15),(85,158,11,10),(84,182,13,14),(70,203,12,11),(-72,140,17,16),(-84,155,12,17),(-78,180,12,12),(-68,203,12,12),(-78,81,8,12)],
  (2,1):[(66,97,10,17),(76,128,10,13),(76,157,9,16),(70,185,11,13)],
  (3,0):[(62,123,9,9),(48,147,8,12)],(3,1):[(50,113,10,13),(59,134,13,12),(38,174,13,13)],
  (4,0):[(76,93,12,11),(-74,117,10,12),(84,151,12,16),(84,183,14,13)],
  (4,1):[(63,117,12,15),(72,149,13,13),(72,174,14,12)],
  (5,0):[(70,58,9,9)],(5,1):[(38,98,8,9)],
  (6,0):[(68,115,8,12),(78,145,11,13)],
  (6,1):[(44,114,12,13),(53,144,11,15)],
  (7,0):[(56,41,11,11),(70,105,12,12),(67,131,9,8)],
  (7,1):[(59,108,12,13)],
  (8,0):[(62,117,9,11),(76,145,12,12),(84,165,11,10),(87,189,12,9),(78,198,12,10)],
  (8,1):[(57,123,10,11),(62,151,11,11),(66,174,11,13)]
 }
 regions=gaps.get((i,j),[])
 if i==5:regions=[]
 if j==2 and i!=5:regions=gaps.get((i,0),[])
 if j!=1:regions=regions+[(-x,y,rx,ry) for x,y,rx,ry in regions]
 if i==5:
  # Explicit paper pockets in the HD sheet. Protect the white hat,
  # eye whites, sleeves and other painted highlights.
  pockets=[
   [(450,211),(465,250),(456,270),(460,285),(194,295),(432,445),(452,471)],
   [(564,215),(823,272),(786,345),(814,348),(830,327)],
   [(971,251),(991,254),(1010,307),(980,326),(1265,285),(1262,342),(984,477)]
  ][j]
  paper=(a.min(2)>228)&(np.ptp(a,2)<21)&mask
  ids,n=nd.label(paper)
  for px,py in pockets:
   k=ids[py-top,px-left]
   if k:mask[ids==k]=False
 paper=(a.min(2)>223)&(np.ptp(a,2)<25)&mask
 parts,count=nd.label(paper)
 for x,y,rx,ry in regions:
  region=((X-x)/rx)**2+((Y-y)/ry)**2<1
  for label in np.unique(parts[region&paper]):
   bit=parts==label
   if bit.sum()<3 or (bit&region).sum()<bit.sum()*.55:continue
   if a[bit].min(1).mean()>235: mask[bit]=False
 inside=nd.distance_transform_edt(np.pad(mask,1))[1:-1,1:-1]
 rim=mask&(inside<1.9)
 core=mask&~rim
 near=nd.distance_transform_edt(~core,return_distances=False,return_indices=True)
 color=a[near[0],near[1]].astype(float)
 dark=a.astype(float)
 matte=255-dark
 pigment=255-color
 bleed=np.clip((matte*pigment).sum(2)/((pigment*pigment).sum(2)+1),0,1)
 faded=rim&(a.min(2)>118)&(color.min(2)<209)
 coverage=mask.astype(float)
 coverage[faded]=bleed[faded]
 recovered=255-matte/np.maximum(.23,coverage[:,:,None])
 dark[faded]=np.clip(.35*recovered[faded]+.65*color[faded],0,255)
 dark[~mask]=color[~mask]
 alpha=nd.gaussian_filter(coverage,.37)
 result=Image.fromarray(np.dstack((dark,np.round(255*alpha))).astype('uint8'))
 return result.crop(box)

# Lower-body landmarks on a 240-high reference, relative to (centre-80,144).
# Preserve skirts and overlapping hair. Profile calf is drawn twice, behind the hem.
shoes=[
 [(68,78,20,0),(94,78,20,0)],[(64,51,26,0),(95,51,27,0)],
 [(62,81,20,0),(92,81,20,0)],[(58,68,22,0),(83,68,22,0)],
 [(69,65,22,0),(94,65,23,0)],[(56,46,31,11),(105,46,33,-2)],
 [(69,57,21,0),(94,57,22,0)],[(57,33,22,0),(79,33,20,0)],
 [(65,80,23,0),(92,81,22,0)]]
profiles=[(56,79,30,0),(55,52,35,0),(60,80,36,0),(48,65,29,0),
 (59,79,41,0),(68,57,29,0),(57,58,32,0),(60,35,38,0),(56,82,36,0)]
# Contact masks are traced along the overlapping silhouettes, not rectangles
# cutting through both calves. Skirt-only views have one partially hidden shoe.
traces={
 (0,1):[[(49,68),(69,68),(71,94),(40,96),(40,80)]],
 (1,1):[[(43,52),(72,52),(77,96),(33,96),(33,77),(48,73)]],
 (5,1):[[(57,55),(80,55),(80,72),(88,82),(88,96),(32,96),(32,80),(55,71)]],
 (7,1):[[(46,32),(76,32),(79,96),(40,96),(40,72)]]
}
def rig_parts(pic,i,j):
 h=512 if i==5 else 256
 w=round(pic.width*h/pic.height)
 pic=pic.resize((w,h),Image.Resampling.LANCZOS)
 data=np.array(pic)
 Y,X=np.indices((h,w))
 offset=h*144/240
 unit=h/240
 px=(X-w*.5)/unit+80
 py=(Y-offset)/unit
 entries=shoes[i] if j==0 else [profiles[i]] if j==1 else []
 parts=[]
 for k,row in enumerate(entries):
  center,top,width,slant=row[:4]
  bottom=row[4] if len(row)>4 else 97
  mid=center+slant*(bottom-py)/(bottom-top)
  region=(np.abs(px-mid)<width*.5)&(py>=top)&(py<=bottom)
  if j==1 and i==7:region&=(px>41)&(px<78)
  if i==5 and j==1:region&=(py<96)
  if i==5 and j==0:
   # Follow the actual skew of the two calves.
   mid=80+np.interp(py,[46,64,80,95],[-16,-21,-25,-26] if k==0 else [24,26,25,24])
   region=(np.abs(px-mid)<18)&(py>=top)
   region|=(py>78)&(np.abs(px-mid)<20)
  if (i,j) in traces:
   contour=traces[i,j][k]
   boundary=Image.new('L',(w,h))
   ImageDraw.Draw(boundary).polygon([(round((x-80)*unit+w*.5),round(offset+unit*y)) for x,y in contour],fill=255)
   region=np.array(boundary)>0
   top=min(y for x,y in contour)
  patch=data.copy()
  patch[~region]=0
  # Extend the shin upwards under the skirt to cover the swinging leg.
  start=int(np.ceil(offset+unit*top))
  stop=start+max(1,round(h*.009))
  # Fill the hidden top from a narrow band of stocking, never from a horizontal slice of skirt.
  shaft=patch[stop:stop+1].copy()
  shaft[:,np.abs(px[stop]-mid[stop])>width*.36]=0
  # Only continue the shin itself above the cut; use the original seam as a mask.
  hidden=max(0,start-round(h*.052))
  patch[hidden:start]=shaft
  patch[hidden:start,:,3]=np.minimum(patch[hidden:start,:,3],data[hidden:start,:,3])
  if j==1 and i==1:patch[:start]=0
  if j==1 and i==5:patch[:start]=0
  ids,count=nd.label(patch[:,:,3]>50,np.ones((3,3)))
  sizes=np.bincount(ids.ravel())
  patch[(ids>0)&(sizes[ids]<max(8,h*.06))]=0
  occupied=np.where(patch[:,:,3]>90)
  if occupied[0].size<8:raise ValueError((i,j,k))
  xmin,xmax=occupied[1].min(),occupied[1].max()+1
  ymin,ymax=occupied[0].min(),occupied[0].max()+1
  parts.append((patch[ymin:ymax,xmin:xmax],xmin,ymin,int(round((center-80)*unit+w*.5)),start))
  data[region]=0
  # Remove cast-shadow crumbs and the extra line at the outside of the overlapping boot.
  if j==1 and i==5:data[py>78]=0
  if j==1 and i==1:data[(py>62)&(px>43)&(px<80)]=0
  if j==0 and i==7:data[(py>top+5)&(np.abs(px-mid)<width*.5+2)]=0

 if i==5 and j==0:
  data[py>81]=0
 base=out/('%d-%d.rig'%(i,j))
 import struct
 with open(base,'wb') as f:
  f.write(struct.pack('<3i',w,h,len(parts)))
  f.write(data[:,:,[2,1,0,3]].tobytes())
  for patch,x,y,cx,top in parts:
   f.write(struct.pack('<6i',patch.shape[1],patch.shape[0],x,y,cx,top))
   f.write(patch[:,:,[2,1,0,3]].tobytes())

sheet=Image.new('RGB',(834,9*204),'#1a2338')
import sys
for i,views in enumerate(boxes):
 if len(sys.argv)>1 and i!=int(sys.argv[1]):continue
 art=Image.open(here/'Art'/('%d.%s'%(i*2,'webp' if i==5 else 'png')))
 for j,(l,r,t,b) in enumerate(views):
  sprite=cut(art.crop((l,t,r,b)),i,j)
  rig_parts(sprite,i,j)
  sprite.save(out/('%d-%d.png'%(i,j)))
  print(i,j,sprite.size)
  sprite.thumbnail((255,194),Image.Resampling.LANCZOS)
  sheet.paste(sprite,(j*278+(278-sprite.width)//2,204*i+5),sprite)
if len(sys.argv)==1:sheet.save(here.parent/'qa'/'pets-mask.png')