using System;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media.Media3D;
namespace BlueprintPet {
 // Rest-space mesh. Bone references and weights are calculated once when loaded.
 sealed class SkinMesh {
  sealed class Vertex {
   public Point3D Rest;
   public Bone Main,Other;
   public double Blend;
   public double X,Y;
   public int U,V;
   public void Bind(Bone a,Bone b,double t){
    Main=a;Other=b;Blend=Math.Max(0,Math.Min(1,t));
   }
   public Point3D Skin(){
    var a=Main.Skin.Transform(Rest);
    if(Blend==0)return a;
    return a+(Other.Skin.Transform(Rest)-a)*Blend;
   }
  }
  public readonly int Width,Height;
  public readonly int[] Pixels,Original;
  readonly int ox,oy;
  readonly double unit;
  readonly Vertex[] verts;
  readonly int[] faces;
  readonly double foot,ankle,hip;
  public SkinMesh(BinaryReader stream,int w,int h,int left,int top,int center,int cut,int fullWidth,int fullHeight,Skeleton rig,bool changing=false){
   Width=w;Height=h;ox=left;oy=top;unit=fullHeight/240d;
   Pixels=new int[w*h];
   Buffer.BlockCopy(stream.ReadBytes(w*h*4),0,Pixels,0,w*h*4);
   // The renderer blends premultiplied channels directly into WPF's surface.
   for(int i=0;i<Pixels.Length;i++){
    int c=Pixels[i],a=(int)((uint)c>>24);
    if(a==255)continue;
    Pixels[i]=(a<<24)|(((c>>16)&255)*a/255<<16)|(((c>>8)&255)*a/255<<8)|(c&255)*a/255;
   }
   Original=(int[])Pixels.Clone();
   foot=(center-fullWidth*.5)/unit;
   ankle=(oy+h)/unit-Math.Min((oy+h-cut)*.30/unit,8);
   hip=Math.Min(cut/unit-3,rig.HipLine);
   int cell=fullHeight>300?9:6;
   int cols=(w+cell-1)/cell,rows=(h+cell-1)/cell;
   verts=new Vertex[(cols+1)*(rows+1)];
   var indices=new List<int>();
   for(int y=0;y<=rows;y++)for(int x=0;x<=cols;x++){
    int ix=Math.Min(x*cell,w),iy=Math.Min(y*cell,h);
    int index=y*(cols+1)+x;
    double rx=(ix+ox-fullWidth*.5)/unit,ry=(iy+oy)/unit;
    var p=new Vertex{U=ix,V=iy,Rest=new Point3D(rx,ry,0)};
    verts[index]=p;
    if(cut==0)BindBody(p,rig);
    if(y==0||x==0)continue;
    bool visible=changing;
    for(int v=(y-1)*cell;v<iy&&!visible;v++)
     for(int u=(x-1)*cell;u<ix;u++)if(Pixels[v*w+u]!=0){visible=true;break;}
    if(!visible)continue;
    int a=index-cols-2,b=a+1,c=index-1;
    indices.Add(a);indices.Add(b);indices.Add(index);
    indices.Add(a);indices.Add(index);indices.Add(c);
   }
   faces=indices.ToArray();
  }
  static double Smooth(double a,double b,double x){double t=Math.Max(0,Math.Min(1,(x-a)/(b-a)));return t*t*(3-2*t);}
  static void BindBody(Vertex p,Skeleton rig){
   double y=p.Rest.Y,x=p.Rest.X-rig.Mid,dist=Math.Abs(x),neck=rig.HeadLine;
   double half=27;
   int side=x<0?0:1;
   if(y<neck+5){
    p.Rest.Z=Math.Max(0,1-x*x/(half*half*2.9))*Math.Max(0,1-Math.Pow((y-neck*.66)/(neck*.55),2))*20;
    p.Bind(rig.head,rig.neck,Smooth(neck-16,neck+6,y));
   }else if(dist>half+20&&y<rig.HipLine+33&&!rig.Profile){
    p.Bind(rig.spine,rig.hair,Smooth(half+20,half+53,dist));
   }else if(y<rig.HipLine+8){
    double arm=rig.Profile?Smooth(15,3,Math.Abs(x-4)):Smooth(half-13,half+8,dist);
    arm*=Smooth(neck+5,neck+20,y);
    if(y>rig.HipLine-12)arm*=Smooth(rig.HipLine+8,rig.HipLine-12,y);
    p.Bind(rig.spine,rig.upper[side],arm);
    if(arm>.85&&y>neck+21){
     p.Bind(rig.upper[side],rig.fore[side],Smooth(neck+21,neck+34,y));
     if(y>neck+34)p.Bind(rig.fore[side],rig.hand[side],Smooth(neck+34,neck+42,y));
    }
   }else p.Bind(rig.hips,rig.hem,Smooth(rig.HipLine+8,rig.HipLine+48,y));
  }
  public void Body(Skeleton rig,double angle,double flutter){
   double radians=angle*Math.PI/180;
   double cs=Math.Cos(radians),sn=Math.Sin(radians);
   for(int i=0;i<verts.Length;i++){
    var p=verts[i];Point3D q=p.Skin();
    double outer=Math.Abs(p.Rest.X-rig.Mid);
    double height=p.Rest.Y;
    double strand=Smooth(26,58,outer)*Smooth(45,143,height)*Smooth(218,173,height);
    if(rig.Profile)strand=Math.Max(strand,Smooth(8,48,p.Rest.X-rig.Mid)*Smooth(52,156,height)*Smooth(224,179,height));
    double fringe=Smooth(78,28,height)*Smooth(70,35,outer);
    double sway=1.95*Math.Sin(rig.Time*2.27-height*.037)+rig.Walk*3.2*Math.Sin(rig.Phase-.8-height*.016)+flutter;
    q.X+=strand*sway+fringe*(.67*sway+1.1*Math.Sin(rig.Time*3.3));
    q.Y+=strand*(.8*Math.Cos(rig.Time*2.4-height*.045)+rig.Walk*1.6*Math.Sin(rig.Phase-1.26));
    double turn=Smooth(159,100,height);
    q.X+=turn*(rig.Profile?1.12:.69)*angle;
    double z=q.Z*cs-q.X*sn;
    q.X=q.X*cs+q.Z*sn;
    double lens=760/(760-z);
    p.X=135+q.X*lens;p.Y=16+125+(q.Y-125)*lens;
   }
  }
  public void Foot(Skeleton rig,int side,double stride,double depthOffset){
   rig.Leg(side,foot,ankle,hip,stride);
   var knee=rig.Knee[side];var end=rig.Ankle[side];
   double lens=rig.Profile?1:.31;
   double bend=rig.Roll[side],cx=Math.Cos(bend),sx=Math.Sin(bend);
   double kneeAt=(ankle+hip)*.5;
   for(int i=0;i<verts.Length;i++){
    var v=verts[i];
    double x=v.Rest.X-foot,y=v.Rest.Y;
    double mix=Smooth(kneeAt-5,ankle,y);
    double dx=(knee.Z*(1-mix)+end.Z*mix)*lens;
    double dy=(knee.Y-kneeAt)*(1-mix)+(end.Y-ankle)*mix;
    double under=Smooth(hip-1,kneeAt,y);
    double scale=1+depthOffset;
    double offY=y-ankle;
    v.X=135+foot+x*scale+dx*under-sx*offY*mix;
    v.Y=16+y+dy*under+(rig.Bounce+rig.Walk*(1.2*Math.Cos(rig.Phase*2)-1.45))*(1-under)+(sx*x+(cx-1)*offY)*mix;
   }
  }
  // Rasterize only occupied triangles. Subpixel coordinates keep thin linework stable.
  public void Draw(int[] dst,int width,int height,bool flip,int opacity=256){
   for(int i=0;i<faces.Length;i+=3){
    var a=verts[faces[i]];var b=verts[faces[i+1]];var c=verts[faces[i+2]];
    if(a.Y>b.Y){var t=a;a=b;b=t;}
    if(b.Y>c.Y){var t=b;b=c;c=t;}
    if(a.Y>b.Y){var t=a;a=b;b=t;}
    double dx1=b.X-a.X,dx2=c.X-a.X,dy1=b.Y-a.Y,dy2=c.Y-a.Y;
    double det=dx1*dy2-dx2*dy1;
    if(Math.Abs(det)<1e-5)continue;
    double du=((b.U-a.U)*dy2-(c.U-a.U)*dy1)/det;
    double dv=((b.V-a.V)*dy2-(c.V-a.V)*dy1)/det;
    double eu=((c.U-a.U)*dx1-(b.U-a.U)*dx2)/det;
    double ev=((c.V-a.V)*dx1-(b.V-a.V)*dx2)/det;
    int top=Math.Max(0,(int)Math.Ceiling(a.Y*height/270-.5)),bottom=Math.Min(height,(int)Math.Ceiling(c.Y*height/270-.5));
    double inc=270d/height;
    for(int y=top;y<bottom;y++){
     double row=(y+.5)*inc;
     double l=a.X+dx2*(row-a.Y)/dy2;
     double r=row<b.Y?a.X+dx1*(row-a.Y)/dy1:b.X+(c.X-b.X)*(row-b.Y)/(c.Y-b.Y);
     if(r<l){double tmp=l;l=r;r=tmp;}
     int x0=Math.Max(0,(int)Math.Ceiling(l/inc-.5)),x1=Math.Min(width,(int)Math.Ceiling(r/inc-.5));
     int idx=y*width+(flip?width-1-x0:x0),advance=flip?-1:1;
     double px=(x0+.5)*inc-a.X;
     double u=a.U+px*du+(row-a.Y)*eu-.5,v=a.V+px*dv+(row-a.Y)*ev-.5;
     for(int x=x0;x<x1;x++,idx+=advance,u+=du*inc,v+=dv*inc){
      int xx=(int)u,yy=(int)v;
      if((uint)xx>=Width||(uint)yy>=Height)continue;
      int start=yy*Width+xx;
      int right=xx==Width-1?0:1,down=yy==Height-1?0:Width;
      int a0=Pixels[start],a1=Pixels[start+right],a2=Pixels[start+down],a3=Pixels[start+down+right];
      if((a0|a1|a2|a3)==0)continue;
      int fx=Math.Max(0,(int)((u-xx)*256)),fy=Math.Max(0,(int)((v-yy)*256));
      int color=Mix(Mix(a0,a1,fx),Mix(a2,a3,fx),fy);
      if(opacity!=256)color=Mix(0,color,opacity);
      int alpha=(int)((uint)color>>24);
      if(alpha>0)dst[idx]=alpha==255?color:color+Mix(0,dst[idx],255-alpha);
     }
    }
   }
  }
  static int Mix(int a,int b,int amount){
   const uint mask=0x00ff00ff;
   uint n=(uint)amount,m=256-n;
   uint lo=(((uint)a&mask)*m+((uint)b&mask)*n)>>8;
   uint hi=(((uint)a>>8&mask)*m+((uint)b>>8&mask)*n);
   return (int)((lo&mask)|(hi&0xff00ff00));
  }
 }
}