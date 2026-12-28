using System;
namespace BlueprintPet {
 sealed class Expression {
  // Trace the OUTER eyelash, eye opening, lower lid and corner tips in
  // the actual bind texture. Some characters have much longer upper lashes.
  // Coordinates are 256px high, x=0 is the centre of the trimmed drawing.
  static readonly double[,] Front={
   {-44,114,-23,107,-14,112,130,  13,111,25,105,46,113,130},
   {-40,103,-25,92,-11,101,116,  11,101,24,92,40,103,116},
   {-51,104,-35,92,-20,99,114,   2,95,18,82,36,86,106},
   {-45,105,-31,91,-20,101,112,  0,100,12,91,28,105,112},
   {-44,107,-30,93,-17,99,116, 12,91,23,82,40,92,108},
   {-25,95,-13,82,-4,93,101,   16,82,27,74,40,83,94},
   {-38,98,-23,92,-10,98,114,   11,98,26,92,42,98,114},
   {-51,102,-37,92,-26,100,110, -3,95,7,87,23,96,105},
   {-50,116,-34,100,-21,106,121, 4,99,18,91,36,101,115}};
  static readonly double[,] Profile={
   {-51,107,-44,100,-24,109,128},{-57,99,-50,92,-33,102,116},
   {-53,92,-43,85,-28,93,109},{-59,94,-51,87,-39,99,108},
   {-58,85,-51,81,-37,92,106},{-55,86,-44,80,-32,88,102},
   {-51,107,-43,102,-30,108,120},{-47,93,-38,86,-22,98,108},
   {-54,103,-46,97,-30,107,115}};
  readonly int id,w;
  readonly double unit;
  readonly bool profile;
  readonly int[] original,pixels;
  readonly Eye[] eyes;
  sealed class Eye {
   public double Left,TopLeft,Peak,Top,Right,TopRight,Bottom;
   public int[] Skin;
   public double[] Mask;
   public int X,Y,Width,Height,Ink;
  }
  public Expression(int number,int view,SkinMesh mesh,int height){
   id=number;profile=view==1;w=mesh.Width;original=mesh.Original;pixels=mesh.Pixels;
   unit=height/256d;
   var dots=profile?Profile:Front;
   eyes=new Eye[profile?1:2];
   for(int i=0;i<eyes.Length;i++){
    int k=7*i;
    var e=new Eye{Left=w*.5+dots[id,k]*unit,TopLeft=dots[id,k+1]*unit,Peak=w*.5+dots[id,k+2]*unit,Top=dots[id,k+3]*unit,Right=w*.5+dots[id,k+4]*unit,TopRight=dots[id,k+5]*unit,Bottom=dots[id,k+6]*unit};
    e.X=(int)(e.Left-5*unit);e.Y=(int)(e.Top-3*unit);
    e.Width=(int)(e.Right-e.Left+11*unit);e.Height=(int)(e.Bottom-e.Top+10*unit);

    e.Skin=new int[e.Width*e.Height];e.Mask=new double[e.Skin.Length];
    eyes[i]=e;
    PrepareLid(e,i);
   }
  }
  static double Ease(double a,double b,double f){double u=Clamp((f-a)/(b-a));return u*u*(3-2*u);}
  // Sample each cheek and the bridge of the nose. Rebuild the gradient once at
  // load time, weighting nearby pixels more than distant samples. Reject hair/ink.
  void PrepareLid(Eye eye,int side){
   double darkest=1000;eye.Ink=unchecked((int)0xff473444);
   int center=(int)((eye.Left+eye.Right)*.5);
   for(int y=eye.Y;y<=eye.Top+7;y++)for(int x=(int)eye.Left;x<=eye.Right;x++){
    int c=original[y*w+x];double value=R(c)+G(c)+B(c);
    if(c>>24==-1&&value<darkest){eye.Ink=c;darkest=value;}
   }
   double centerX=(eye.Left+eye.Right)*.5,half=(eye.Right-eye.Left)*.5;
   double depth=eye.Bottom-eye.Top;
   for(int row=0;row<eye.Height;row++)for(int col=0;col<eye.Width;col++){
    double x=eye.X+col+.5,y=eye.Y+row+.5;
    double u=(x-centerX)/half;
    double t=(x-eye.Peak)/(x<eye.Peak?eye.Left-eye.Peak:eye.Right-eye.Peak);
    double upper=eye.Top+t*t*((x<eye.Peak?eye.TopLeft:eye.TopRight)-eye.Top);
    double lower=eye.Bottom-Math.Max(0,u*u-.09)*depth*.29;
    double m=Ease(upper-2.9,upper-.1,y)*Ease(lower+3.7,lower+.62,y)*Ease(1.14,.95,Math.Abs(u));
    double remnant=Corner(side,x-w*.5,y);
    if(id==5&&!profile){
     double extra=Ease(upper-5*unit,upper-1.5*unit,y)*Ease(eye.Bottom+2,eye.Bottom-2,y)*Ease(1.18,.96,Math.Abs(u));
     m=Math.Max(m,extra);
     if(side==0){
      double corner=Ease(-3*unit,-.8*unit,x-eye.Right)*Ease(2.7*unit,1.4*unit,x-eye.Right);
      m=Math.Max(m,corner*Ease(eye.TopRight-2*unit,eye.TopRight,y)*Ease(eye.Bottom+1*unit,eye.Bottom-2*unit,y));
     }
    }
    int tone=original[(eye.Y+row)*w+eye.X+col];
    if(id==0&&y>118&&y<132&&Math.Abs(x-centerX)<12&&B(tone)-R(tone)>7)
     remnant=Math.Max(remnant,Ease(132,129,y));
    eye.Mask[row*eye.Width+col]=Math.Max(m,remnant);
   }
   int from=Math.Max(0,eye.X-13),to=Math.Min(w-1,eye.X+eye.Width+12);
   int bottom=Math.Min(eye.Y+eye.Height+6,(int)(profile?eye.Bottom+7:Lips[id,1]*unit-1));
   for(int row=0;row<eye.Height;row++)for(int col=0;col<eye.Width;col++){
    int x=eye.X+col,y=eye.Y+row;
    double red=0,green=0,blue=0,total=0;
    for(int sy=eye.Y;sy<=bottom;sy++)for(int sx=from;sx<=to;sx++){
     if(sx>=eye.X&&sx<eye.X+eye.Width&&sy<eye.Y+eye.Height&&eye.Mask[(sy-eye.Y)*eye.Width+sx-eye.X]>.025)continue;
     int sample=original[sy*w+sx];
     if(sample>>24!=-1||R(sample)<221||G(sample)<171||B(sample)<146||B(sample)>R(sample)+3||G(sample)>R(sample)+3)continue;
     double d=(sx-x)*(sx-x)+(sy-y)*(sy-y)+14;
     double weight=1/(d*d);
     red+=R(sample)*weight;green+=G(sample)*weight;blue+=B(sample)*weight;total+=weight;
    }
    eye.Skin[row*eye.Width+col]=total>0?unchecked((int)0xff000000)|((int)(red/total)<<16)|((int)(green/total)<<8)|(int)(blue/total):original[((int)eye.Bottom+1)*w+center];
   }
   // Relax the inner skin against the original boundary in a single continuous
   // field. The weighted samples above guard the colour against nearby hair.
   int stride=eye.Width;
   double[] values=new double[eye.Skin.Length];
   for(int channel=0;channel<3;channel++){
    int bits=channel*8;
    for(int p=0;p<values.Length;p++)values[p]=(eye.Skin[p]>>bits)&255;
    for(int pass=0;pass<58;pass++){
     for(int row=1;row<eye.Height-1;row++)for(int col=1;col<stride-1;col++){
      int p=row*stride+col;
      int ix=(eye.Y+row)*w+eye.X+col;
      int src=original[ix];
      double baseColor=(eye.Skin[p]>>bits)&255;
      double avg=(values[p-1]+values[p+1]+values[p-stride]+values[p+stride])*.25;
      double trust=src>>24==-1&&R(src)>212&&G(src)>166&&B(src)>146&&B(src)<=R(src)+6?1-eye.Mask[p]:0;
      values[p]=avg*.97+baseColor*.03;
      values[p]+=(((src>>bits)&255)-values[p])*trust;
     }
    }
    for(int p=0;p<values.Length;p++)eye.Skin[p]=(eye.Skin[p]&~(255<<bits))|((int)Math.Round(values[p])<<bits);
   }
  }
  static int R(int v){return (v>>16)&255;}
  static int G(int v){return (v>>8)&255;}
  static int B(int v){return v&255;}
  static double Clamp(double f){return Math.Max(0,Math.Min(1,f));}
  static int Mix(int a,int b,double weight){
   int f=(int)(Clamp(weight)*255),g=255-f;
   int r=(((a>>16)&255)*g+((b>>16)&255)*f)/255;
   int green=(((a>>8)&255)*g+((b>>8)&255)*f)/255;
   int blue=((a&255)*g+(b&255)*f)/255;
   return unchecked((int)0xff000000)|r<<16|green<<8|blue;
  }
  // The inner end of the old iris extends under the bangs, outside the lash.
  // Erase the curved remnant independently from the shorter moving lash so the
  // closed line never needs to stretch down towards the cheek to cover it.
  double Corner(int side,double x,double y){
   if(profile||unit>1)return 0;
   double ax,ay,bx,by,tail;
   if(side==0){
    switch(id){
     case 0:ax=-15;ay=113;bx=-17;by=128;tail=-22;break;
     case 1:ax=-13;ay=102;bx=-14;by=111;tail=-18;break;
     case 3:ax=-21;ay=101;bx=-21;by=108;tail=-26;break;
     case 4:ax=-16.2;ay=100;bx=-16;by=109;tail=-22;break;
     case 7:ax=-27;ay=101;bx=-27;by=106;tail=-32;break;
     case 8:ax=-22;ay=107;bx=-22;by=118;tail=-26;break;
     default:return 0;
    }
   }else{
    if(id!=0&&id!=1&&id!=4&&id!=7)return 0;
    var right=eyes[1];
    ax=right.Left-w*.5+1;ay=right.TopLeft;bx=ax+.5;by=right.Bottom-2;tail=bx+5;
   }
   double u=Clamp((y-ay)/(by-ay));
   double reach=ax+(bx-ax)*u+(side==0?.9:-.9)*Math.Sin(u*Math.PI);
   reach+=(tail-bx)*Ease(by,by+4,y);
   return Ease(ay-1,ay+2,y)*Ease(by+5,by+2,y)*Ease(4.1,2.05,Math.Abs(x-reach));
  }
  public void Draw(Skeleton pose,double time){
   for(int index=0;index<eyes.Length;index++){
    Eye eye=eyes[index];
    double close=pose.Close;
    if(pose.Action==Gesture.Happy&&index==1)close*=.03;
    close=Ease(0,.96,close);
    double center=(eye.Right+eye.Left)*.5;
    double half=(eye.Right-eye.Left)*.5;
    for(int col=0;col<eye.Width;col++){
     int x=eye.X+col;
     double u=(x+.5-center)/half;
     double start=x+.5<eye.Peak?eye.Left:eye.Right;
     double tilt=(x+.5-eye.Peak)/(start-eye.Peak);
     double upper=eye.Top+tilt*tilt*((start==eye.Left?eye.TopLeft:eye.TopRight)-eye.Top);
     double depth=eye.Bottom-eye.Top;
     double lower=eye.Bottom-Math.Max(0,u*u-.09)*depth*.29;
     double slope=(eye.TopRight-eye.TopLeft)*u*.23;
     double shape=1-u*u;
     double fold=eye.Top+depth*(.53-(.065+.135*pose.Smile)*shape)+slope;
     double edge=Ease(1.05,.85,Math.Abs(u));
     double lid=upper+1.95*unit+(fold-upper-1.95*unit)*close;
     for(int row=0;row<eye.Height;row++){
      int y=eye.Y+row,p=y*w+x;
      int pixel=original[p];
      if((uint)pixel>>24<225)continue;
      double f=y+.5;
      if(close>.015){
       double mask=eye.Mask[row*eye.Width+col];
       int clear=eye.Skin[row*eye.Width+col];
       int clean=Mix(pixel,clear,mask);
       double aperture=1-close;
       double sample=f-close*depth*.07;
       if(f>=lid&&f<lower&&sample>=eye.Top&&sample<lower){
        int src=(int)sample;
        clean=Mix(clean,Mix(original[src*w+x],original[(src+1)*w+x],sample-src),edge*Ease(.015,.29,aperture)*Ease(lower+1.3,lower-1.6,f));
       }
       // The moving black arc is the lash itself. It narrows and curves as the eye closes.
       double radius=unit*(.16+1.03*(1-u*u)+.85*aperture);
       double taper=Ease(.97,.72,Math.Abs(u));
       double ink=Clamp(radius+.55-Math.Abs(f-lid))*taper;
       int lash=Mix(eye.Ink,unchecked((int)0xff473141),.26);
       clean=Mix(clean,lash,ink);
       pixel=Mix(pixel,clean,Ease(0,.31,close));
      }else if(Math.Abs(u)<.61&&Math.Abs(f-eye.Top-depth*.55)<depth*.24){
       int shift=(int)Math.Round(pose.Look*2+Math.Sin(time*1.9)*.33);
       int sample=original[p-shift];
       if(sample>>24==-1)pixel=sample;
       if(pose.Wide>.3&&Math.Abs(x-center+half*.18)<half*.18&&Math.Abs(f-eye.Top-depth*.39)<depth*.085)pixel=Mix(pixel,-1,pose.Wide*.9);
      }
      if(!profile&&pose.Red>0){
       double blush=Ease(eye.Bottom-6,eye.Bottom+1,f)*Ease(eye.Bottom+3,eye.Bottom+6,f);
       pixel=Mix(pixel,unchecked((int)0xfffc718d),.13*pose.Red*Clamp(1-u*u)*blush);
      }
      pixels[p]=pixel;
     }
    }
   }
   if(!profile&&unit==1){
    Fringe(pose);
    RestoreHair();
   }
  }
  // The painted side locks occlude both the lash and the skin repair.
  // Each tuple is x, y, slope of the inner edge, with x in face coordinates.
  static readonly double[,] Temples={
   {-43,111,.24,43,110,-.22},{-37,102,.24,37,102,-.26},
   {-47,102,.29,32,86,-.25},{-43,104,.16,27,101,-.15},
   {-44,105,.28,37,90,-.27},{-28,93,.18,39,85,-.14},
   {-39,99,.04,42,98,-.04},{-49,99,.15,23,94,-.15},
   {-49,113,.22,34,99,-.28}};
  void RestoreHair(){
   for(int i=0;i<2;i++){
    var eye=eyes[i];
    int k=i*3;
    double anchor=Temples[id,k],y0=Temples[id,k+1],slope=Temples[id,k+2];
    for(int y=eye.Y;y<eye.Y+eye.Height;y++){
     double boundary=anchor+(y-y0)*slope;
     for(int x=eye.X;x<eye.X+eye.Width;x++){
      double distance=(x+.5-w*.5-boundary)*(i==0?-1:1);
      if(distance<-1.5)continue;
      int p=y*w+x,c=original[p];
      double strength=Ease(-.8,1.4,distance);
      if(id==5&&y<eye.Top+17&&R(c)+G(c)+B(c)<460)continue;
      if(y<eye.Top+15&&R(c)+G(c)+B(c)<240)continue;
      if(y<eye.Top+14&&distance<2&&B(c)>R(c)+12&&R(c)<155)continue;
      if(y<eye.Top+16&&distance<1.5&&R(c)<148)continue;
      pixels[p]=Mix(pixels[p],c,strength);
     }
    }
   }
  }
  // Each fringe follows the original painted lock. Its tip dips slightly at
  // the inner eyelash during a blink. The roots stay attached to the hair.
  // Local centre X, tip Y, half-width, slant, maximum extension.
  static readonly double[,] Locks={
   {-10,113,8,-.23,4.3},{-10,98,6,-.30,3.4},{-18,98,7,-.29,3.2},
   {-14,99,7,-.18,4.3},{-13,98,8,-.28,4.8},{-2,88,5,-.18,2.8},
   {11,99,6,-.12,3.1},{-20,97,6,-.2,3.4},{-20,104,7,-.19,4.6}};
  void Fringe(Skeleton pose){
   double cx=w*.5+Locks[id,0],tip=Locks[id,1],span=Locks[id,2];
   double drop=Locks[id,4]*Ease(.12,.95,pose.Close);

   for(int x=(int)(cx-span);x<=cx+span;x++){
    double u=(x+.5-cx)/span;
    double edge=tip+span*(Locks[id,3]*u-.35*u*u);
    double length=drop*Ease(1,.28,Math.Abs(u));
    for(int y=(int)edge-13;y<=edge+length+1;y++){
     double offset=length*Ease(edge-13,edge-3,y);
     double sy=y-offset;
     int row=(int)sy,p=y*w+x;
     double weight=Ease(edge+.7,edge-.7,sy)*Ease(1,.74,Math.Abs(u));
     if(weight<=0)continue;
     int hair=Mix(original[row*w+x],original[(row+1)*w+x],sy-row);
     // Keep the original lash and iris out of the moving hair layer.
     if(OverlapsEye(x,sy,hair))continue;
     pixels[p]=Mix(pixels[p],hair,weight);
    }
   }
  }
  bool OverlapsEye(int x,double y,int color){
   foreach(var eye in eyes){
    if(x<eye.Left-1||x>eye.Right+1)continue;
    double start=x<eye.Peak?eye.Left:eye.Right;
    double tilt=(x-eye.Peak)/(start-eye.Peak);
    double upper=eye.Top+tilt*tilt*((start==eye.Left?eye.TopLeft:eye.TopRight)-eye.Top);
    if(y>upper-2.6&&(R(color)+G(color)+B(color)<430||y>upper+.5))return true;
   }
   return false;
  }
  // X is relative to the centre of the 256-high front texture, Y from its top.
  // A zero radius on Y denotes an originally closed mouth.
  static readonly double[,] Lips={
   {0,137.6,4.4,0,0},{.6,122.4,7.4,4.9,0},{-6.9,118.5,4.7,0,-.10},
   {-10.5,118.8,6.7,4.9,-.05},{2,119.2,7.8,5.1,-.20},{9.6,106.2,8.9,7,-.18},
   {2.6,121.7,4.5,0,0},{-11.7,115.4,8.1,5.9,-.11},{-5.2,128.5,7.8,5,-.13}};
  void Speak(Skeleton pose){
   double mx=w*.5+Lips[id,0],my=Lips[id,1],rx=Lips[id,2],ry=Lips[id,3],tilt=Lips[id,4];
   // Preserve the actual lip, outline and tongue of the open-mouth drawings.
   for(int x=(int)(mx-rx-1);x<=mx+rx+1;x++){
    double u=(x+.5-mx)/rx;
    double axis=my+tilt*(x+.5-mx);
    double a=Math.Min(1,Math.Max(0,1.15-Math.Abs(u))/.3);
    double radius=ry>0?ry:3.65;
    double height=radius*(.09+pose.Open*.89)*(1-.25*u*u);
    double smile=pose.Smile*(.9-2.3*u*u);
    double pivot=axis+smile-.9+(.83-1.12*u*u)*(1-pose.Open);
    int top=(int)Math.Floor(axis-radius-2),bottom=(int)Math.Ceiling(axis+radius+2);
    for(int y=top;y<=bottom;y++){
     int p=y*w+x;
     if((original[p]>>24)!=-1)continue;
     double dy=y+.5-pivot;
     double feather=Clamp(Math.Min(y-top,bottom-y)*.7)*a;
     double skinBlend=Clamp((y-top)/(double)(bottom-top));
     int baseColor=Mix(original[top*w+x],original[bottom*w+x],skinBlend);
     int horizontal=Mix(original[y*w+(int)(mx-rx-1)],original[y*w+(int)(mx+rx+1)],(u+1)*.5);
     baseColor=Mix(baseColor,horizontal,id==5?.88:.43);
     int mouth=baseColor;
     if(ry>0&&pose.Open>.15){
      double sample=axis-.7+dy/(.27+pose.Open*.73);
      if(sample>top&&sample<bottom){
       int row=(int)sample;
       mouth=Mix(original[row*w+x],original[(row+1)*w+x],sample-row);
      }
     }
     double d=u*u+.82*dy*dy/(height*height);
     int tint=dy>height*.08?unchecked((int)0xffffa0a1):unchecked((int)0xff9a4959);
     double energy=Clamp((pose.Open-.075)*4.2);
     int talking=Mix(baseColor,tint,Clamp((1.02-d)*4));
     if(ry>0)talking=Mix(talking,mouth,.86);
     double lid=Clamp(1.18-Math.Abs(dy))*Clamp((.86-Math.Abs(u))*5);
     int closed=Mix(baseColor,unchecked((int)0xff925260),lid);
     int c=Mix(closed,talking,energy);
     if(ry==0)feather*=Clamp(pose.Open*4+pose.Smile+pose.Wide);
     pixels[p]=Mix(original[p],c,feather);
    }
   }
  }
 }
}