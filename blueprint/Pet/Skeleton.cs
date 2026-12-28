using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Media3D;
using System.Collections.Generic;

namespace BlueprintPet {
 enum Gesture { Calm,Pat,Talk,Surprise,Carry,Land,Wave,Stretch,Nap,Think,Listen,Happy }
 // Model units: the height of the drawing is 240. Y points down, +Z towards the camera.
 sealed class Bone {
  readonly Bone parent;
  Point3D pivot;
  public Matrix3D Skin;
  public Bone(Bone parent,double x,double y,double z=0){
   this.parent=parent;pivot=new Point3D(x,y,z);Skin=Matrix3D.Identity;
  }
  public void Bind(double x,double y,double z=0){pivot=new Point3D(x,y,z);}
  public void Bend(double pitch,double turn,double roll,double x=0,double y=0,double z=0){
   var q=new Quaternion(new Vector3D(0,0,1),roll)*new Quaternion(new Vector3D(0,1,0),turn)*new Quaternion(new Vector3D(1,0,0),pitch);
   var m=Matrix3D.Identity;
   m.RotateAt(q,pivot);m.Translate(new Vector3D(x,y,z));
   if(parent!=null)m.Append(parent.Skin);
   Skin=m;
  }
 }
 sealed class Skeleton {
  public readonly Bone hips,spine,neck,head,hair,hem;
  public readonly Bone[] upper=new Bone[2],fore=new Bone[2],hand=new Bone[2],thigh=new Bone[2],shin=new Bone[2],shoe=new Bone[2];
  public readonly double HeadLine,HipLine,Mid;
  public readonly bool Profile;
  public double Bounce,Smile,Open,Close,Red,Wide,Tilt;
  public Gesture Action;
  public double Age,Look,Walk,Phase,Time;
  readonly double offset;
  public Skeleton(bool profile,double center){
   Profile=profile;Mid=center;
   HeadLine=129;HipLine=174;
   offset=11;
   hips=new Bone(null,center,HipLine);
   spine=new Bone(hips,center,HipLine-6);
   neck=new Bone(spine,center,HeadLine);
   head=new Bone(neck,center,HeadLine-10);
   hair=new Bone(head,center,HeadLine-24,-14);
   hem=new Bone(hips,center,HipLine+4);
   for(int i=0;i<2;i++){
    int sign=i*2-1;
    double shoulder=center+sign*(profile?2:26);
    upper[i]=new Bone(spine,shoulder,HeadLine+7,profile?sign*14:0);
    fore[i]=new Bone(upper[i],shoulder+sign*(profile?0:12),HeadLine+(23));
    hand[i]=new Bone(fore[i],shoulder+sign*(profile?0:19),HeadLine+(36));
    thigh[i]=new Bone(null,center+sign*offset,HipLine);
    shin[i]=new Bone(thigh[i],center+sign*offset,(HipLine+232)/2);
    shoe[i]=new Bone(shin[i],center+sign*offset,232);
   }
  }
  static double Sat(double value){return Math.Max(0,Math.Min(1,value));}
  static double Bell(double t,double peak,double width){return Math.Exp(-Math.Pow((t-peak)/width,2));}
  // Both deliberate and spontaneous blinks use the same brief, asymmetric
  // eyelid motion. Each gesture triggers at most one blink.
  public static double Blink(double elapsed){
   if(elapsed<0||elapsed>=.10)return 0;
   return elapsed<.042?elapsed/.042:(.10-elapsed)/.058;
  }
  public void Pose(double t,double walk,double step,double blink,double voice,double look,Gesture gesture,double age){
   Time=t;Action=gesture;Age=age;Look=look;Walk=walk;Phase=step;
   double breath=Math.Sin(t*2.54)+.22*Math.Sin(t*4.3+.7);
   double swing=Math.Sin(step),weight=Math.Cos(step*2);
   double pat=gesture==Gesture.Pat?Sat(age*6)*Sat((.88-age)*4):0;
   double wave=gesture==Gesture.Wave?Sat(age*4)*Sat((1.12-age)*4):0;
   double stretch=gesture==Gesture.Stretch?Sat(age*4)*Sat((1.15-age)*3.4):0;
   double nap=gesture==Gesture.Nap?Sat(age*4)*Sat((1.24-age)*3.4):0;
   double carry=gesture==Gesture.Carry?Sat(age*7):0;
   double land=gesture==Gesture.Land?Math.Sin(age*16)*Math.Exp(-age*6):0;
   double startle=gesture==Gesture.Surprise?Bell(age,.26,.19):0;
   double happy=gesture==Gesture.Happy?Sat(age*8)*Sat((.85-age)*5):0;
   double curious=gesture==Gesture.Listen||gesture==Gesture.Think?Sat(age*5):0;
   double hesitate=gesture==Gesture.Think?Math.Sin(age*2.8)*3.8:0;
   double slow=nap*Math.Sin(age*2.3);
   double nod=voice*(1.25+.52*Math.Sin(age*3));
   double hop=happy*Math.Abs(Math.Sin(age*5.8))*Math.Exp(-age*.65);
   Bounce=land*12-7*carry-12*startle-14*hop;
   Smile=Sat(pat+wave*.72+happy);
   Wide=Sat(startle+carry*.6+curious*.24);
   Red=Sat(pat+happy+.22*wave);
   bool expressive=gesture==Gesture.Pat||gesture==Gesture.Stretch||gesture==Gesture.Happy||gesture==Gesture.Nap;
   Close=Math.Max(blink,expressive?Blink(age-.09):0);
   Open=Sat(voice*.63+Wide*.64);
   Tilt=pat*Math.Sin(age*6.8)*5+curious*4+carry*Math.Sin(age*5)*4+hesitate+nap*(8+1.2*slow)+wave*3.4*Math.Sin(age*5.8)-stretch*6;
   double sway=(1.2*Math.Sin(t*1.46)+walk*1.9*swing);
   double down=walk*(1.2*weight-1.45)+Bounce;
   hips.Bend(0,walk*5*swing,.55*breath,sway,down);
   spine.Bend(2*breath,-walk*10*swing+look*4,
    -.75*breath+walk*2.9*swing+pat*2.6+land*2-4*stretch,0,-.82*breath+nap*6+land*3-stretch*3+slow);
   neck.Bend(voice*2+nap*5,look*6,1.15*Math.Sin(t*1.74-.2)+Tilt*.45,0,voice*.75+pat*2);
   head.Bend(look*4-5*startle,look*9,Tilt*.55-walk*1.7*Math.Sin(step-.38),look*3,-nod-1.9*wave);
   hair.Bend(3*Math.Sin(t*1.8),-look*5,1.9*Math.Sin(t*2.23-.67)+walk*3.7*Math.Sin(step-.73)-Tilt*.4,0,0);
   hem.Bend(1.5*Math.Sin(t*2.31),-4*swing*walk,walk*3.2*Math.Sin(step-.68)+Math.Sin(1.55*t),0,-Math.Abs(swing)*walk);
   for(int i=0;i<2;i++){
    int sign=i*2-1;
    double reach=i==1?wave:0;
    double greeting=reach*(1+.38*Math.Sin(age*12));
    double beat=sign*walk*Math.Sin(step+.35);
    double arc=sign*(-1.4*breath-7*carry-8*stretch-11*greeting-4*hop)+beat*(Profile?16:4);
    upper[i].Bend(beat*19,beat*4,arc,0,-2*stretch);
    fore[i].Bend(-4*voice,0,beat*6+reach*15*Math.Sin(age*13));
    hand[i].Bend(0,4*breath,reach*18*Math.Cos(age*13)-sign*2*voice);
   }
  }
  // Two-link inverse kinematics. The planted ankle travels backwards by precisely
  // the distance the window advances. During swing the bent knee leads the toe.
  public void Leg(int side,double anchor,double ankle,double thighY,double travel){
   double u=(Phase/(2*Math.PI)+.5*side)%1;
   double stride=travel*.55;
   double swing=Sat((u-.55)/.45);
   double move=u<.55?u/.55-.5:.5+swing-6*swing*swing+4*swing*swing*swing;
   double raised=Math.Pow(Math.Sin(Math.PI*swing),2);
   double pass=Walk*raised;
   double lift=9*pass;
   if(Action==Gesture.Happy||Action==Gesture.Surprise)lift+=Math.Max(0,-Bounce);
   if(Action==Gesture.Carry)lift+=(side==0?9:15)*Sat(Age*5);
   if(Action==Gesture.Land)lift+=Math.Max(0,-Bounce*.18);
   double shift=Walk*stride*move;
   if(Action==Gesture.Carry)shift+=(side==0?-6:7)*Math.Sin(Age*6+side*.78)*Sat(Age*5);
   // Solve in the sagittal YZ plane; camera yaw projects Z into screen X.
   double length=Math.Max(20,ankle-thighY);
   double dz=shift;
   double dy=length-lift-Bounce-Walk*(1.2*Math.Cos(Phase*2)-1.45);
   double radius=Math.Max(1,Math.Sqrt(dy*dy+dz*dz));
   double half=Math.Max(length*.5,radius*.5);
   double forward=Math.Atan2(dz,dy);
   double flex=Math.Acos(Math.Min(1,radius/(2*half)));
   double hip=forward-flex,knee=2*flex;
   double toePitch=Walk*(swing>0?Math.Sin(2*Math.PI*swing)*13:Math.Sin(u*Math.PI/.55)*1.6);


   double hipY=ankle-lift-dy;
   double kneeRest=thighY+length*.5;
   thigh[side].Bind(anchor,thighY);shin[side].Bind(anchor,kneeRest);shoe[side].Bind(anchor,ankle);
   thigh[side].Bend(hip*57.2957795,0,0,0,hipY-thighY);
   shin[side].Bend(knee*57.2957795,0,0);
   shoe[side].Bend(-(hip+knee)*57.2957795+toePitch,0,0);
   Knee[side]=shin[side].Skin.Transform(new Point3D(anchor,kneeRest,0));
   Ankle[side]=shoe[side].Skin.Transform(new Point3D(anchor,ankle,0));
   Roll[side]=toePitch*Math.PI/180;
  }
  public readonly Point3D[] Knee=new Point3D[2],Ankle=new Point3D[2];
  public readonly double[] Roll=new double[2];
 }
}