using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BlueprintPet {
 sealed class Character {
  public static readonly string Folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Pet","Models");
  public static BitmapSource Sprite(int id,int pose,int height){
   var image=new BitmapImage();
   image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelHeight=height;
   image.UriSource=new Uri(Path.Combine(Folder,id+"-"+pose+".png"));image.EndInit();
   image.Freeze();return image;
  }
  sealed class Puppet {
   public readonly SkinMesh Body;
   readonly SkinMesh[] boots;
   readonly Skeleton bones;
   readonly Expression face;
   public Puppet(int id,int view){
    using(var stream=new BinaryReader(File.OpenRead(Path.Combine(Folder,id+"-"+view+".rig")))){
     int w=stream.ReadInt32(),h=stream.ReadInt32(),count=stream.ReadInt32();
     bones=new Skeleton(view==1,view==1?SideSpine[id]:0);
     Body=new SkinMesh(stream,w,h,0,0,0,0,w,h,bones);
     if(view!=2)face=new Expression(id,view,Body,h);
     boots=new SkinMesh[count];
     for(int k=0;k<count;k++){
      int width=stream.ReadInt32(),height=stream.ReadInt32();
      int x=stream.ReadInt32(),y=stream.ReadInt32(),mid=stream.ReadInt32(),root=stream.ReadInt32();
      boots[k]=new SkinMesh(stream,width,height,x,y,mid,root,w,h,bones);
     }
    }
   }
   static readonly double[] SideSpine={-13,-15,-14,-17,-17,-10,-11,-17,-14};
   public void Render(int[] frame,int size,bool flip,double t,double walk,double phase,double blink,double voice,double look,Gesture gesture,double age,double pivot,double flutter){
    bones.Pose(t,walk,phase,blink,voice,flip?-look:look,gesture,age);
    if(face!=null){
     face.Draw(bones,t);
     for(int leg=0;leg<2;leg++){
      var skin=boots[Math.Min(leg,boots.Length-1)];
      double depth=bones.Profile?(leg==0?-.06:0):.024*Math.Sin(phase+leg*Math.PI);
      skin.Foot(bones,leg,51,depth*walk);
      skin.Draw(frame,size,size,flip,leg==0&&boots.Length==1?(int)(walk*219):256);
     }
    }
    Body.Body(bones,pivot,flip?-flutter:flutter);
    Body.Draw(frame,size,size,flip);
   }

  }
  readonly int size;
  readonly int[] frame;
  double previousHeading,previousTime,hairSpeed,hairShift;
  double lastTurnBlink=-1;
  readonly Puppet front,profile,back;
  public readonly WriteableBitmap Bitmap;
  public Gesture Action;
  public double Since;
  public Character(int id){
   front=new Puppet(id,0);
   profile=new Puppet(id,1);
   back=new Puppet(id,2);
   size=front.Body.Height>300?576:288;
   frame=new int[size*size];
   Bitmap=new WriteableBitmap(size,size,96,96,PixelFormats.Pbgra32,null);
  }
  public void Play(Gesture action,double time){Action=action;Since=time;}
  public void Paint(double t,double walk,double step,double yaw,double blink,double voice,double look){
   Array.Clear(frame,0,frame.Length);
   double heading=(yaw%360+540)%360-180;
   double delta=(heading-previousHeading+540)%360-180;
   double dt=Math.Max(.006,Math.Min(.05,t-previousTime));
   previousTime=t;previousHeading=heading;
   // A damped spring lets the tips lag behind a turn and settle after a stop.
   double target=-Math.Max(-6,Math.Min(6,delta/dt*.012));
   hairSpeed+=(target-hairShift)*dt*92;
   hairSpeed*=Math.Exp(-dt*11);
   hairShift+=hairSpeed*dt;
   double angle=Math.Abs(heading),sign=Math.Sign(heading);
   // Keep each drawing intact. The turn ends at the same head position
   // on either side of a pose change, with a blink at the crossing.
   bool side=angle>=45&&angle<135;
   bool flip=side&&heading>0;
   var view=side?profile:angle>=135?back:front;
   double arc=Math.Sin(angle*Math.PI/90);
   double pivot=sign*arc*(side?12:19)*(flip?-1:1);
   double distance=Math.Abs(Math.Abs(heading)-45);
   double prior=Math.Abs(Math.Abs(heading-delta)-45);
   if(distance<14&&prior>=14&&t-lastTurnBlink>.28)lastTurnBlink=t;
   double turnBlink=Skeleton.Blink(t-lastTurnBlink);
   view.Render(frame,size,flip,t,walk,step,Math.Max(blink,turnBlink),voice,look,Action,t-Since,pivot,hairShift);
   Bitmap.WritePixels(new Int32Rect(0,0,size,size),frame,size*4,0);
  }
 }
}