using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;

namespace BlueprintPet {
 partial class Pet : Window {
  Preferences cfg;
  DateTime settingsStamp;
  readonly Random random=new Random();
  readonly Stopwatch time=Stopwatch.StartNew();
  readonly DispatcherTimer tick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(475)};
  readonly Image body=new Image{Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Bottom,RenderTransformOrigin=new Point(.5,1)};
  readonly ScaleTransform scale=new ScaleTransform();
  readonly Border bubble=new Border{Visibility=Visibility.Hidden,CornerRadius=new CornerRadius(18),Padding=new Thickness(14,8,14,8),MaxWidth=244};
  readonly Canvas bubbleClip=new Canvas{ClipToBounds=true,Height=22};
  readonly TranslateTransform bubbleScroll=new TranslateTransform();
  readonly TextBlock words=new TextBlock{FontSize=13,TextWrapping=TextWrapping.NoWrap};
  double nextTalk,until;
  readonly EventWaitHandle wake;
  static string CommandName(string action){return @"Local\Blueprint.Pet."+action+"."+Process.GetCurrentProcess().SessionId;}
  readonly EventWaitHandle configure=new EventWaitHandle(false,EventResetMode.AutoReset,CommandName("settings"));
  readonly EventWaitHandle stop=new EventWaitHandle(false,EventResetMode.AutoReset,CommandName("stop"));
  readonly Forms.NotifyIcon tray;
  Character actor;
  double x,goal,velocity,step,wait,last,blinkAt,look,yaw,targetYaw;
  double glanceAt,attention,lastFrame;
  int direction=1;
  static double Clamp(double v,double a,double b){return Math.Max(a,Math.Min(b,v));}
  static Brush ColorOf(string value){return (Brush)new BrushConverter().ConvertFromString(value);}
  static readonly Brush Frost=ColorOf("#A6DAFF"),Snow=ColorOf("#F5F7FF"),Hint=ColorOf("#AAB7D1");
  [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out System.Drawing.Rectangle rect);
  [DllImport("user32.dll")] static extern IntPtr FindWindow(string type,string title);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  bool fullScreen;
  double dockLeft,dockRight,dockHeight,walkLeft,walkRight;
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out int processId);
  [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr window);
  static bool DesktopLayer(IntPtr handle){
   int id;
   GetWindowThreadProcessId(handle,out id);
   try{
    using(var process=Process.GetProcessById(id)){
     switch(process.ProcessName){
      case "BlueIsland":case "BlueDock":case "BlueWallpaper":case "BlueClock":case "BluePet":return true;
     }
    }
   }catch(ArgumentException){}catch(InvalidOperationException){}
   return false;
  }
  void Desktop(){
   var rect=Forms.Screen.PrimaryScreen.Bounds;
   System.Drawing.Rectangle w;
   var h=GetForegroundWindow();
   fullScreen=h!=IntPtr.Zero&&h!=FindWindow("Progman",null)&&h!=FindWindow("WorkerW",null)&&GetWindowRect(h,out w)
    &&w.Left<=rect.Left&&w.Top<=rect.Top&&w.Width>=rect.Right&&w.Height>=rect.Bottom&&!IsZoomed(h)&&!DesktopLayer(h);
   var dock=FindWindow(null,"Blueprint Dock");
   dockHeight=0;
   if(dock!=IntPtr.Zero&&IsWindowVisible(dock)&&GetWindowRect(dock,out w)){
    double dpi=PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice.M11;
    dockLeft=w.Left*dpi;dockRight=w.Width*dpi;
    dockHeight=SystemParameters.WorkArea.Bottom-(w.Top+(w.Height-w.Top)*126d/229)*dpi+3;
   }
  }
  public Pet(EventWaitHandle signal){
   wake=signal;cfg=Preferences.Load();settingsStamp=File.GetLastWriteTimeUtc(Preferences.FileName);
   Title="Blueprint · 桌宠";WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;
   ShowActivated=false;ShowInTaskbar=false;ResizeMode=ResizeMode.NoResize;Topmost=cfg.OnTop;
   FontFamily=new FontFamily("Microsoft YaHei UI");
   var scene=new Grid();
   body.RenderTransform=scale;
   body.Cursor=Cursors.Arrow;
   var ground=new System.Windows.Shapes.Ellipse{Height=12,VerticalAlignment=VerticalAlignment.Bottom,
    IsHitTestVisible=false,Fill=new RadialGradientBrush(Color.FromArgb(102,3,9,29),Colors.Transparent)};
   ground.SetBinding(WidthProperty,new System.Windows.Data.Binding("ActualHeight"){Source=body,Converter=null});
   ground.RenderTransformOrigin=new Point(.5,.5);ground.RenderTransform=new ScaleTransform(.66,1);
   scene.Children.Add(ground);
   body.Margin=new Thickness(0,0,0,6);scene.Children.Add(body);
   Content=scene;
   bubble.Background=ColorOf("#F3111627");bubble.BorderBrush=ColorOf("#554478A7");bubble.BorderThickness=new Thickness(1);
   words.Foreground=Snow;words.RenderTransform=bubbleScroll;
   bubbleClip.Children.Add(words);
   bubble.Child=bubbleClip;bubble.VerticalAlignment=VerticalAlignment.Top;
   bubble.HorizontalAlignment=HorizontalAlignment.Center;bubble.Cursor=Cursors.Hand;
   bubble.MouseLeftButtonUp+=(s,e)=>ShowPanel(0);
   scene.Children.Add(bubble);
   liveBadge.Visibility=Visibility.Collapsed;
   liveBadge.HorizontalAlignment=HorizontalAlignment.Center;
   liveBadge.VerticalAlignment=VerticalAlignment.Top;
   liveBadge.Click+=(s,e)=>{StopLive();if(panel!=null)Page(0);};
   scene.Children.Add(liveBadge);
   bubble.Margin=new Thickness(0,30,0,0);
   body.MouseLeftButtonUp+=(s,e)=>ShowPanel(0);
   body.MouseRightButtonUp+=(s,e)=>ShowPanel(1);
   tray=new Forms.NotifyIcon{Text="Blueprint 桌宠",Icon=System.Drawing.Icon.ExtractAssociatedIcon(Process.GetCurrentProcess().MainModule.FileName)};
   tray.MouseClick+=(s,e)=>Dispatcher.InvokeAsync(()=>ShowPanel(e.Button==Forms.MouseButtons.Left?0:1));
   tray.Visible=true;
   ChangeCharacter();
   x=goal=SystemParameters.WorkArea.Left+SystemParameters.WorkArea.Width*cfg.Place;
   wait=Now+5;Schedule();blinkAt=Now+3;
   Loaded+=(s,e)=>{Watch();PlacePet();tick.Start();if(Opacity>0)CompositionTarget.Rendering+=RenderFrame;};
   tick.Tick+=(s,e)=>Watch();
   Closed+=(s,e)=>{StopVoiceMode();if(speechEngine!=null)speechEngine.Dispose();tick.Stop();CompositionTarget.Rendering-=RenderFrame;tray.Visible=false;tray.Dispose();configure.Dispose();stop.Dispose();if(request!=null)request.Cancel();};
   SystemParameters.StaticPropertyChanged+=(s,e)=>{if(e.PropertyName=="WorkArea")PlacePet();};
  }
  double nextPaint;
  double Now{get{return time.Elapsed.TotalSeconds;}}
  void Save(){
   try{cfg.Save();settingsStamp=File.GetLastWriteTimeUtc(Preferences.FileName);}
   catch(IOException){tray.Text="Blueprint 桌宠 · 设置保存失败";}
   catch(UnauthorizedAccessException){tray.Text="Blueprint 桌宠 · 设置保存失败";}
  }
  void ResizePet(){
   double height=cfg.Size;
   body.Height=height*270/240;
   body.Width=height*actor.Bitmap.PixelWidth/actor.Bitmap.PixelHeight;
   Width=Math.Max(248,body.Width+32);Height=body.Height+114;
   PlacePet();
  }
  void ChangeCharacter(){
   actor=new Character(cfg.Actor);
   yaw=targetYaw=0;
   actor.Paint(Now,0,0,0,0,0,0);
   body.Source=actor.Bitmap;
   ResizePet();

  }
  void PlacePet(){
   Rect r=SystemParameters.WorkArea;
   double margin=Math.Min(r.Width*.5,body.Width*.44+9);
   bool rail=cfg.WalkDock&&dockHeight>0&&dockHeight<r.Height-body.Height-6&&dockRight-dockLeft>2*margin;
   walkLeft=rail?Math.Max(r.Left+margin,dockLeft+margin):r.Left+margin;
   walkRight=rail?Math.Min(r.Right-margin,dockRight-margin):r.Right-margin;
   if(walkRight<=walkLeft){rail=false;walkLeft=r.Left+margin;walkRight=r.Right-margin;}
   x=Clamp(x,walkLeft,walkRight);
   goal=Clamp(goal,walkLeft,walkRight);
   double ramp=Clamp((Math.Min(x-dockLeft,dockRight-x)+margin+32)/Math.Max(55,margin),0,1);
   double baseY=r.Bottom-4-dockHeight*(rail?1:ramp*ramp*(3-2*ramp));
   Left=Math.Round(x-Width*.5,1);Top=Math.Round(baseY-Height,1);
  }
#if PET_TEST
  public int paintedFrames;
#endif
  void Schedule(){nextTalk=Now+cfg.Interval*60*(.8+.4*random.NextDouble());}
  void Say(string line,double seconds){
   string clean=(line??"").Replace("\r"," ").Replace("\n"," ").Trim();
   while(clean.Contains("  "))clean=clean.Replace("  "," ");
   words.Text=clean;
   words.FontFamily=FontFamily;
   words.Width=double.NaN;
   bubbleScroll.BeginAnimation(TranslateTransform.XProperty,null);
   bubbleScroll.X=0;
   words.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
   double textW=Math.Ceiling(words.DesiredSize.Width)+4;
   double textH=Math.Ceiling(words.DesiredSize.Height);
   const double maxView=216;
   double viewW=Math.Min(maxView,Math.Max(28,textW));
   bubbleClip.Width=viewW;
   Canvas.SetTop(words,Math.Max(0,(bubbleClip.Height-textH)*.5));
   double totalSeconds=seconds;
   if(textW>maxView+2){
    Canvas.SetLeft(words,0);
    double distance=textW-maxView+24;
    double moveSec=Math.Max(2.5,distance/52.0);
    const double holdStart=1.0,holdEnd=1.6;
    totalSeconds=Math.Max(seconds,holdStart+moveSec+holdEnd);
    var anim=new DoubleAnimationUsingKeyFrames();
    anim.KeyFrames.Add(new LinearDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(holdStart))));
    anim.KeyFrames.Add(new LinearDoubleKeyFrame(-distance,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(holdStart+moveSec))));
    anim.KeyFrames.Add(new LinearDoubleKeyFrame(-distance,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(holdStart+moveSec+holdEnd))));
    bubbleScroll.BeginAnimation(TranslateTransform.XProperty,anim);
   }else{
    Canvas.SetLeft(words,Math.Max(0,(viewW-textW)*.5));
   }
   until=Now+totalSeconds;bubble.Visibility=Visibility.Visible;
   bubble.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(185)));
  }
  void RenderFrame(object sender,EventArgs e){
   if(Opacity==0)return;
   double t=Now;
   if(t-lastFrame<.0078)return;
   lastFrame=t;Frame();
  }
  void ReloadSettings(){
   var stamp=File.GetLastWriteTimeUtc(Preferences.FileName);
   if(stamp==settingsStamp)return;
   var current=Preferences.Load();
   settingsStamp=stamp;
   bool changed=current.Actor!=cfg.Actor;
   bool resized=current.Size!=cfg.Size;
   bool reschedule=current.Interval!=cfg.Interval||current.Proactive!=cfg.Proactive;
   if(!current.ScreenAware&&cfg.ScreenAware||changed)StopLive();
   if(changed&&request!=null)request.Cancel();
   cfg=current;
   if(reschedule)Schedule();
   Topmost=cfg.OnTop;
   if(changed)ChangeCharacter();else if(resized)ResizePet();
   if(!cfg.Wander)goal=x;
   if(panel!=null&&tab!=3)Page(tab);
  }
  void Watch(){
   if(stop.WaitOne(0)){if(panel!=null)panel.Close();Close();return;}
   ReloadSettings();
   if(configure.WaitOne(0))ShowPanel(3);
   else if(wake.WaitOne(0))ShowPanel(1);
   if(capturing)return;
   Desktop();
   WatchActivity();
   WatchLive();
   bool hide=fullScreen&&panel==null;
   if(hide&&Opacity>0){Opacity=0;CompositionTarget.Rendering-=RenderFrame;}
   if(!hide&&Opacity==0){
    last=Now;Opacity=1;CompositionTarget.Rendering+=RenderFrame;
   }
   PlacePet();
  }
  void Frame(){
   double t=Now,dt=Math.Min(.09,t-last);last=t;
   if(Opacity==0)return;
   if(t>=until)bubble.Visibility=Visibility.Hidden;
   bool idle=panel==null&&t>=until;
   if(cfg.Proactive&&idle&&t>nextTalk&&liveUntil<=t){
    Schedule();
    Say(activity??Preferences.Lines[cfg.Actor],6);
   }
   if(idle&&cfg.Wander&&t>=wait&&Math.Abs(goal-x)<2){
    goal=walkLeft+random.NextDouble()*(walkRight-walkLeft);
    if(Math.Abs(goal-x)<100)goal=x>(walkLeft+walkRight)*.5?walkLeft:walkRight;
    wait=t+6+random.NextDouble()*16;
   }
   double sizeFactor=cfg.Size/162d;
   double cruise=51*Math.Sqrt(sizeFactor);
   // Short shuffles and purposeful longer walks have different cadences.
   double pace=1+.058*Math.Sin(t*1.33)+.026*Math.Sin(t*2.71+.6);
   double speed=idle&&cfg.Wander?Clamp((goal-x)*3,-cruise*pace,cruise*pace):0;
   velocity+=(speed-velocity)*(1-Math.Exp(-dt*10));
   double oldPosition=x;
   if(Math.Abs(velocity)>.2){x+=velocity*dt;direction=velocity>0?1:-1;}
   if(Math.Abs(velocity)>.2){
    PlacePet();
    if(Math.Abs(x-oldPosition)<.0001&&Math.Abs(goal-x)<2)velocity=0;
   }
   double walk=Math.Min(1,Math.Abs(velocity)/(cruise*.72));
   const double travel=51;
   step+=2*Math.PI*Math.Abs(x-oldPosition)*240/(body.Height*(240d/270)*travel);
   if(step>=Math.PI*2)step-=Math.PI*2;
   targetYaw=walk>.2?direction*70:0;
   yaw+=(targetYaw-yaw)*(1-Math.Exp(-dt*8));
   if(t>blinkAt+.10)blinkAt=t+1.85+random.NextDouble()*4.5;
   double blink=Skeleton.Blink(t-blinkAt);
   if(t>glanceAt){
    attention=random.NextDouble()*.56-.28;
    glanceAt=t+1.3+random.NextDouble()*2.6;
   }
   look+=(attention-look)*(1-Math.Exp(-dt*5));
   bool active=walk>.01||blink>0||Math.Abs(targetYaw-yaw)>1;
   if(active||t>=nextPaint){
    actor.Paint(t,walk,step,yaw,blink,0,look);
#if PET_TEST
    paintedFrames++;
#endif
    nextPaint=t+(active?.008:.035);
   }
   double aboutFace=Math.Abs((yaw%360+540)%360-180);
   double turn=Math.Exp(-Math.Pow((aboutFace-45)/19,2))+Math.Exp(-Math.Pow((aboutFace-135)/19,2));
   scale.ScaleX=1-.066*turn;
   scale.ScaleY=1-.017*turn;
  }
  [STAThread] static void Main(string[] args){
   bool fresh;
   using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Blueprint.Pet."+Process.GetCurrentProcess().SessionId,out fresh)){
    if(!fresh){
     if(args.Length>0&&(args[0]=="settings"||args[0]=="stop")){
      using(var settings=EventWaitHandle.OpenExisting(CommandName(args[0])))settings.Set();
     }else signal.Set();
     return;
    }
    if(args.Length>0&&args[0]=="stop")return;
    var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
    try{

     var pet=new Pet(signal);
     if(args.Length>0&&args[0]=="settings")pet.Loaded+=(s,e)=>pet.ShowPanel(3);
     app.Run(pet);
    }catch(Exception e){File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"pet-error.log"),e.GetType().Name+" "+e.Message);}
   }
  }
 }
}