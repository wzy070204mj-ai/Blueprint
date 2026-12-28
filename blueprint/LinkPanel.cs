using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Forms=System.Windows.Forms;

partial class Island {
 static PanelWindow linkPanel;
 static SideSettings linkSettings;
 static DateTime linkChange,linkRequest,linkEdge,linkUntil,linkQuery;
 static bool linkPin,linkBusy,linkPreview;
 static TextBlock linkStatus;
 static Canvas orbit;
 static TextBlock powerText,bootText,uptimeText,pageText;
 static System.Windows.Shapes.Path chargeArc;
 static Button previousDevices,nextDevices;
 static DateTime? boot;
 static DateTime nextPower;
 static string deviceSignature;
 static Grid hub;
 static Border detail;
 static Grid detailLayers;
 static double centerDiameter=192,centerVelocity,centerTime;
 static bool centerMoving;
 static readonly System.Windows.Threading.DispatcherTimer dismissDetail=new System.Windows.Threading.DispatcherTimer();
 static List<DeviceEntry> deviceRows=new List<DeviceEntry>();
 static int devicePage;
 const int pageSize=12;
 sealed class Satellite {
  public DeviceEntry Device;
  public Button Button;
  public Border Face;
  public Line Spoke;
  public Ellipse Spark;
  public ScaleTransform Scale;
  public readonly ScaleTransform Breath=new ScaleTransform();
  public readonly TranslateTransform Drift=new TranslateTransform();
  public readonly double Phase=driftRandom.NextDouble()*2*Math.PI;
  public Point Start,Position;
  public Vector Course,Velocity;
  public double Time,TurnIn;
  public bool Paused{get{return this==focusedDevice||Button.IsMouseOver;}}
 }
 static readonly System.Windows.Threading.DispatcherTimer orbitTimer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(33)};
 static readonly Random driftRandom=new Random();
 static double orbitTime;
 static Satellite focusedDevice;
 static readonly List<Satellite> satellites=new List<Satellite>();
 static Brush linkAccent;
 const double axisX=253,axisY=294;
 static Button linkPinButton;
 static ToolTip LinkHint(string text){
  var shell=new FrameworkElementFactory(typeof(Border));
  shell.SetValue(Border.CornerRadiusProperty,new CornerRadius(14));
  shell.SetValue(Border.BackgroundProperty,Tint("#171E32"));
  shell.SetValue(Border.PaddingProperty,new Thickness(13,6,13,6));
  shell.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
  return new ToolTip{Content=Label(text,12,linkAccent),HasDropShadow=false,
   Template=new ControlTemplate(typeof(ToolTip)){VisualTree=shell}};
 }
 static void InitLink(ContextMenu menu){
  linkSettings=SideSettings.Load(true);
  linkChange=File.GetLastWriteTimeUtc(DesktopSignals.PathFor("link.cfg"));
  linkRequest=File.GetLastWriteTimeUtc(DesktopSignals.PathFor("link.preview"));
  linkPanel=new PanelWindow(true,544,704){Title="Blueprint · 设备中心"};
  var close=ActionButton("\uE8BB",()=>linkPanel.Reveal(false),30,true);Right(close);
  linkPinButton=ActionButton("\uE718",()=>{
   linkPin=!linkPin;
   linkPinButton.Foreground=linkPin?Tint(SideSettings.Accents[linkSettings.Accent]):Ink;
  },30,true);
  linkPinButton.ToolTip=LinkHint("固定设备中心");Right(linkPinButton);
  var settingsButton=ActionButton("\uE713",()=>{Launch("Blueprint.exe","link");linkPanel.Reveal(false);},30,true);
  settingsButton.ToolTip=LinkHint("自定义设备中心");Right(settingsButton);
  var title=Label("设备中心",19);title.FontWeight=FontWeights.SemiBold;
  var refresh=ActionButton("\uE72C",()=>ReadDevices(),30,true);
  refresh.ToolTip=LinkHint("刷新设备");Right(refresh);
  linkStatus=Label("正在查找设备",12,Muted);Right(linkStatus);
  linkStatus.Margin=new Thickness(0,0,12,0);
  previousDevices=ActionButton("\uE76B",()=>TurnDevices(-1),26,true);
  nextDevices=ActionButton("\uE76C",()=>TurnDevices(1),26,true);
  pageText=Label("",12,Muted);pageText.Margin=new Thickness(4,0,10,0);
  foreach(var item in new FrameworkElement[]{previousDevices,pageText,nextDevices}){
   item.Visibility=Visibility.Collapsed;Right(item);
  }
  Row(linkPanel,42,close,linkPinButton,settingsButton,refresh,nextDevices,pageText,previousDevices,linkStatus,title);
  orbit=new Canvas{Height=630,ClipToBounds=true,Background=Brushes.Transparent};
  linkPanel.Body.Children.Add(orbit);
  BuildOrbit();
  orbitTimer.Tick+=(s,e)=>DriftDevices();
  linkPanel.Closed+=(s,e)=>{orbitTimer.Stop();dismissDetail.Stop();ResetCenter();};
  dismissDetail.Tick+=(s,e)=>{
   dismissDetail.Stop();
   if(focusedDevice!=null&&!focusedDevice.Button.IsMouseOver&&!detail.IsMouseOver)FocusDevice(null);
  };
  orbit.MouseLeave+=(s,e)=>FocusDevice(null);
  orbit.PreviewMouseWheel+=(s,e)=>{TurnDevices(e.Delta>0?-1:1);e.Handled=true;};
  linkPanel.IsVisibleChanged+=(s,e)=>{
   if(linkPanel.IsVisible){AnimateOrbit();return;}
   linkPin=false;linkPreview=false;linkPinButton.Foreground=Ink;
   FocusDevice(null);
   orbitTimer.Stop();ResetCenter();
  };
  var entry=new MenuItem{Header="设备中心"};
  entry.Click+=(s,e)=>OpenLink();
  menu.Items.Insert(2,entry);
  menu.Opened+=(s,e)=>entry.IsEnabled=DesktopSignals.Enabled("link");
 }
 static void OpenLink(){
  if(!DesktopSignals.Enabled("link")||linkSettings.Desktop&&!OnDesktop()&&!linkPreview)return;
  if(side.Opened&&linkSettings.Edge%2==options.Edge%2)side.Reveal(false);
  linkUntil=DateTime.Now.AddSeconds(linkPreview?8:3);
  linkPanel.Reveal(true);
  ReadDevices();
 }
 static void LinkTick(DateTime now,System.Drawing.Point mouse,System.Drawing.Rectangle screen,bool down,bool available){
  if(now>=nextLinkCheck){
   nextLinkCheck=now.AddMilliseconds(160);
   var stamp=File.GetLastWriteTimeUtc(DesktopSignals.PathFor("link.cfg"));
   if(stamp!=linkChange){
    linkSettings=SideSettings.Load(true);
    linkChange=stamp;
    if(linkPanel.Opened){linkPanel.Place();ReadDevices();}
   }
   var request=File.GetLastWriteTimeUtc(DesktopSignals.PathFor("link.preview"));
   if(request!=linkRequest){
    linkRequest=request;
    if(File.Exists(DesktopSignals.PathFor("link.preview"))){linkPreview=true;OpenLink();}
   }
  }
  if(!available||!DesktopSignals.Enabled("link")||linkSettings.Desktop&&!OnDesktop()&&!linkPanel.IsActive&&!linkPreview){
   linkPanel.Reveal(false);linkEdge=DateTime.MinValue;return;
  }
  bool shared=SideOn()&&options.Edge==linkSettings.Edge;
  bool edge=(linkSettings.Edge==0?mouse.X>=screen.Right-2&&mouse.X<screen.Right:
    linkSettings.Edge==1&&mouse.X>=screen.Left&&mouse.X<screen.Left+2)
    &&(shared?mouse.Y>screen.Top+screen.Height*.1&&mouse.Y<screen.Top+screen.Height*.23:
      Math.Abs(mouse.Y-screen.Top-screen.Height/2)<screen.Height*.26);
  if(!edge||down)linkEdge=DateTime.MinValue;
  else if(linkEdge==DateTime.MinValue)linkEdge=now;
  else if(!linkPanel.Opened&&now-linkEdge>=TimeSpan.FromMilliseconds(linkSettings.Delay))OpenLink();
  if(!linkPanel.Opened)return;
  if(now>=nextPower){nextPower=now.AddSeconds(1);UpdateComputer();}
  if(linkPanel.IsMouseOver||edge||linkPin){
   linkPreview=false;
   linkUntil=now.AddMilliseconds(linkSettings.Leave);
  }
  if((linkSettings.AutoHide||linkPreview)&&now>linkUntil)linkPanel.Reveal(false);
  else if(now>=linkQuery)ReadDevices();
 }
 static async void ReadDevices(){
  if(linkBusy)return;
  linkBusy=true;
  linkQuery=DateTime.Now.AddSeconds(8);
  try{
   bool paired=File.Exists(DesktopSignals.PathFor("link.paired"));
   bool peripherals=DesktopSignals.Enabled("link.peripherals");
   var rows=await Task.Run(async()=>{
    if(!boot.HasValue)try{boot=Devices.BootTime();}catch(System.Management.ManagementException){}
    return await Devices.Read(paired,peripherals);
   });
   if(linkPanel.Opened){UpdateComputer();DrawDevices(rows);}
  }catch(Exception){linkStatus.Text="设备读取失败，点击刷新重试";}
  finally{linkBusy=false;}
 }
 static DateTime nextLinkCheck;
 static void PlaceOrbit(FrameworkElement element,double x,double y){
  Canvas.SetLeft(element,x-element.Width/2);
  Canvas.SetTop(element,y-element.Height/2);
  orbit.Children.Add(element);
 }
 static Ellipse Ring(double diameter,Brush fill,Brush border,double thickness){
  return new Ellipse{Width=diameter,Height=diameter,Fill=fill,Stroke=border,StrokeThickness=thickness,IsHitTestVisible=false};
 }
 static Brush Halo(string center,string outer){
  return new RadialGradientBrush((Color)ColorConverter.ConvertFromString(center),(Color)ColorConverter.ConvertFromString(outer));
 }
 static void BuildOrbit(){
  linkAccent=Tint(SideSettings.Accents[linkSettings.Accent]);
  PlaceOrbit(Ring(500,Halo("#5B2B498C","#00162139"),null,0),axisX,axisY);
  PlaceOrbit(Ring(264,null,Tint("#163B577D"),1),axisX,axisY);
  PlaceOrbit(Ring(222,null,Tint("#334289AF"),1),axisX,axisY);
  hub=new Grid{Width=192,Height=192,IsHitTestVisible=false};
  hub.RenderTransformOrigin=new Point(.5,.5);hub.RenderTransform=new ScaleTransform();
  hub.Children.Add(Ring(192,Halo("#263356","#101522"),Tint("#425175A0"),1));
  chargeArc=new System.Windows.Shapes.Path{Stroke=linkAccent,StrokeThickness=3,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
  hub.Children.Add(chargeArc);
  var name=Label(Environment.MachineName,20);
  name.FontWeight=FontWeights.SemiBold;
  powerText=Label("",14,linkAccent);bootText=Label("",12,Ink);uptimeText=Label("",11,Muted);
  var info=new StackPanel{Width=164,Height=150,VerticalAlignment=VerticalAlignment.Center};
  var icon=DeviceArt("电脑",60);icon.Margin=new Thickness(0,1,0,3);
  info.Children.Add(icon);
  foreach(var label in new[]{name,powerText,bootText,uptimeText}){
   label.TextAlignment=TextAlignment.Center;
   label.Margin=new Thickness(0,3,0,0);
   info.Children.Add(label);
  }
  hub.Children.Add(info);
  Panel.SetZIndex(hub,2);
  PlaceOrbit(hub,axisX,axisY);
  detailLayers=new Grid();
  detail=new Border{Child=detailLayers,Opacity=0,Width=206,Height=206,CornerRadius=new CornerRadius(103),Padding=new Thickness(12,8,12,8),
   BorderThickness=new Thickness(1),Background=Halo("#273152","#101524"),Visibility=Visibility.Hidden,
   RenderTransformOrigin=new Point(.5,.5),RenderTransform=new ScaleTransform(192d/206,192d/206)};
  detail.MouseEnter+=(s,e)=>dismissDetail.Stop();
  detail.MouseLeave+=(s,e)=>DelayDismiss();
  Panel.SetZIndex(detail,3);
  PlaceOrbit(detail,axisX,axisY);
  UpdateComputer();
 }
 static void UpdateComputer(){
  var supply=Forms.SystemInformation.PowerStatus;
  int percent=(int)Math.Round(supply.BatteryLifePercent*100);
  bool battery=DesktopSignals.Enabled("link.battery")&&percent>=0&&percent<=100&&
   (supply.BatteryChargeStatus&Forms.BatteryChargeStatus.NoSystemBattery)==0;
  string power=battery?(supply.PowerLineStatus==Forms.PowerLineStatus.Online?"接电  ":"电量  ")+percent+"%":
   supply.PowerLineStatus==Forms.PowerLineStatus.Online?"交流供电":"";
  if(powerText.Text!=power){
   powerText.Text=power;powerText.Foreground=chargeArc.Stroke=linkAccent;
   chargeArc.Data=null;
   if(battery&&percent>0){
    const double radius=95;
    if(percent==100)chargeArc.Data=new EllipseGeometry(new Point(96,96),radius,radius);
    else{
     double angle=percent*Math.PI/50;
     var figure=new PathFigure{StartPoint=new Point(96,96-radius)};
     figure.Segments.Add(new ArcSegment(new Point(96+radius*Math.Sin(angle),96-radius*Math.Cos(angle)),new Size(radius,radius),0,percent>50,SweepDirection.Clockwise,true));
     chargeArc.Data=new PathGeometry(new[]{figure});
    }
   }
  }
  if(!boot.HasValue)return;
  var elapsed=DateTime.Now-boot.Value;
  bootText.Text="开机  "+boot.Value.ToString("MM/dd HH:mm:ss");
  uptimeText.Text="运行  "+(int)elapsed.TotalHours+" 小时 "+elapsed.Minutes+" 分";
 }
 static string Category(DeviceEntry item){
  if(item.Output||item.Type=="蓝牙音频")return "音频";
  if(item.Type=="触控板"||item.Type=="触控笔")return "触控";
  if(item.Type=="手机"||item.Type=="移动设备")return "移动设备";
  if(item.Type=="扫描仪"||item.Type=="打印机")return "打印与扫描";
  if(item.Type=="蓝牙设备"||item.Type=="电脑"||item.Type=="输入设备")return "蓝牙";
  if(item.Type=="存储"||item.Type=="USB 设备")return "USB";
  return item.Type;
 }
 static double LinkSpeed(){return linkSettings.Speed>0?linkSettings.Speed/100d:motion;}
 static DoubleAnimation LinkMotion(double start,double end,double seconds,double delay=0){
  return new DoubleAnimation(start,end,TimeSpan.FromSeconds(seconds/LinkSpeed())){
   BeginTime=TimeSpan.FromSeconds(delay/LinkSpeed()),EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
 }
 // Each device picks its own heading and speed. A weak circulating current
 // helps a crowded panel flow past the center instead of packing into corners.
 static double flowDirection=1,turnIn;
 static void DriftDevices(){
  double now=clock.Elapsed.TotalSeconds;
  double dt=Math.Min(.08,now-orbitTime)*Math.Sqrt(LinkSpeed());
  orbitTime=now;
  AdvanceDevices(dt);
 }
 static void AdvanceDevices(double dt){
  if((turnIn-=dt)<=0){
   turnIn=18+driftRandom.NextDouble()*30;
   flowDirection=-flowDirection;
  }
  double current=flowDirection*(satellites.Count>=9?10:4);
  foreach(var item in satellites){
   if(item.Paused)continue;
   if((item.TurnIn-=dt)<=0){
    item.TurnIn=4+driftRandom.NextDouble()*11;
    double angle=driftRandom.NextDouble()*2*Math.PI;
    item.Course=new Vector(Math.Cos(angle),Math.Sin(angle))*(6+driftRandom.NextDouble()*13);
   }
   var radial=item.Position-new Point(axisX,axisY);
   var tangent=new Vector(-radial.Y,radial.X)/radial.Length;
   item.Velocity+=(item.Course+current*tangent-item.Velocity)*dt;
   item.Position+=item.Velocity*dt;
   item.Time+=dt;
  }
  // Resolve nearby pairs before painting, including the two caption lines.
  for(int pass=0;pass<5;pass++){
   for(int i=0;i<satellites.Count;i++)
    for(int j=i+1;j<satellites.Count;j++)SeparateDevices(satellites[i],satellites[j]);
   foreach(var item in satellites)if(!item.Paused)KeepDeviceVisible(item);
  }
  foreach(var item in satellites){
   if(item.Paused)continue;
   var offset=item.Position-item.Start;
   item.Drift.X=offset.X;item.Drift.Y=offset.Y;
   item.Breath.ScaleX=item.Breath.ScaleY=1+.035*Math.Sin(item.Time*.81+item.Phase);
   AlignSpoke(item);
  }
 }
 static void SeparateDevices(Satellite a,Satellite b){
  if(a.Paused&&b.Paused)return;
  // A rounded rectangle gives the icons room to pass diagonally.
  double x=(b.Position.X-a.Position.X)/128,y=(b.Position.Y-a.Position.Y)/116;
  if(Math.Abs(x)>=1||Math.Abs(y)>=1)return;
  double nx=x*x*x,ny=y*y*y;
  double distance=Math.Sqrt(Math.Sqrt(x*nx+y*ny));
  if(distance>=1||distance<.0001)return;
  double correction=(1-distance)*distance*distance*distance/(nx*nx+ny*ny);
  var push=new Vector(nx*128,ny*116)*correction;
  if(!a.Paused)a.Position-=b.Paused?push:push*.5;
  if(!b.Paused)b.Position+=a.Paused?push:push*.5;
 }
 static void KeepDeviceVisible(Satellite item){
  var point=item.Position;
  var nearest=new Vector(Math.Sign(point.X-axisX)*Math.Max(0,Math.Abs(point.X-axisX)-61),
                         Math.Sign(point.Y-axisY)*Math.Max(0,Math.Abs(point.Y-axisY)-55));
  double distance=nearest.Length;
  if(distance>0&&distance<110)point+=nearest*((110-distance)/distance);
  item.Position=new Point(Math.Max(64,Math.Min(442,point.X)),Math.Max(84,Math.Min(570,point.Y)));
 }
 static void AlignSpoke(Satellite item){
  var icon=item.Position-new Vector(0,31);
  var dir=icon-new Point(axisX,axisY);
  dir.Normalize();
  // The caption is below the icon, so shorten the line on the upper side.
  double inset=26+70*Math.Max(0,Math.Min(1,(-dir.Y-.24)*3));
  var line=item.Spoke;
  line.X1=axisX+98*dir.X;line.Y1=axisY+98*dir.Y;
  line.X2=icon.X-inset*dir.X;line.Y2=icon.Y-inset*dir.Y;
 }
 static void AnimateOrbit(){
  orbitTimer.Stop();
  if(linkPanel.IsVisible&&satellites.Count>0){
   orbitTime=clock.Elapsed.TotalSeconds;
   DriftDevices();
   orbitTimer.Start();
  }
  int i=0;
  foreach(var item in satellites){
   var node=item.Button;
   var line=item.Spoke;
   double delay=.022*i++;
   var translate=(TranslateTransform)((TransformGroup)node.RenderTransform).Children[0];
   translate.BeginAnimation(TranslateTransform.XProperty,LinkMotion((axisX-line.X2)*.60,0,.41,delay));
   translate.BeginAnimation(TranslateTransform.YProperty,LinkMotion((axisY-line.Y2)*.60,0,.41,delay));
   node.BeginAnimation(UIElement.OpacityProperty,LinkMotion(0,1,.25,delay));
   line.BeginAnimation(UIElement.OpacityProperty,LinkMotion(0,1,.4,delay));
  }
 }
 static void SetHighlight(Satellite item,bool active){
  item.Face.BorderBrush=active?linkAccent:Tint("#505E779F");
  item.Face.Background=active?Halo("#465590","#1C2949"):Halo("#283451","#121725");
  item.Spoke.Stroke=active?linkAccent:Tint("#465B709A");
  var scale=item.Scale;
  var zoom=new DoubleAnimation(active?1.23:1,TimeSpan.FromSeconds(.24/LinkSpeed())){
   EasingFunction=new BackEase{Amplitude=.38,EasingMode=EasingMode.EaseOut}};
  scale.BeginAnimation(ScaleTransform.ScaleXProperty,zoom);
  scale.BeginAnimation(ScaleTransform.ScaleYProperty,zoom);
  var spark=item.Spark;
  var slide=(TranslateTransform)spark.RenderTransform;
  spark.BeginAnimation(UIElement.OpacityProperty,null);
  slide.BeginAnimation(TranslateTransform.XProperty,null);
  slide.BeginAnimation(TranslateTransform.YProperty,null);
  if(!active)return;
  var line=item.Spoke;
  Canvas.SetLeft(spark,line.X1-spark.Width/2);
  Canvas.SetTop(spark,line.Y1-spark.Height/2);
  double seconds=1.65/Math.Sqrt(LinkSpeed());
  var fade=new DoubleAnimationUsingKeyFrames{RepeatBehavior=RepeatBehavior.Forever,Duration=TimeSpan.FromSeconds(seconds)};
  foreach(var pair in new[]{new Point(0,0),new Point(.2,1),new Point(.7,1),new Point(1,0)})
   fade.KeyFrames.Add(new LinearDoubleKeyFrame(pair.Y,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(pair.X*seconds))));
  spark.BeginAnimation(UIElement.OpacityProperty,fade);
  foreach(bool horizontal in new[]{true,false}){
   var property=horizontal?TranslateTransform.XProperty:TranslateTransform.YProperty;
   double distance=horizontal?line.X2-line.X1:line.Y2-line.Y1;
   slide.BeginAnimation(property,new DoubleAnimation(0,distance,TimeSpan.FromSeconds(seconds)){RepeatBehavior=RepeatBehavior.Forever});
  }
 }
 // Spread devices around the four sides so that every caption has two lines.
 static Point DevicePoint(int index,int count){
  if(count==1)return new Point(axisX,44);
  int across=(count+2)/4;
  int right=(count-2*across+1)/2,left=count-2*across-right;
  if(index<across)return new Point(axisX+(index-(across-1)*.5)*166,44);
  index-=across;
  if(index<right)return new Point(433,axisY+(index-(right-1)*.5)*123);
  index-=right;
  if(index<across)return new Point(axisX+((across-1)*.5-index)*166,axisY*2-54);
  return new Point(73,axisY+((left-1)*.5-(index-across))*123);
 }
 static string BatteryCaption(DeviceEntry d){
  return d.Connected&&d.Battery.HasValue&&DesktopSignals.Enabled("link.battery")?"  ·  "+d.Battery+"%":"";
 }
 static void AddNode(DeviceEntry device,int index,int count){
  var point=DevicePoint(index,count);
  double x=point.X,y=point.Y;
  var item=new Satellite{Device=device,Scale=new ScaleTransform(),Start=new Point(x,y+31)};
  item.Position=item.Start;
  item.Spoke=new Line{StrokeThickness=1.3,IsHitTestVisible=false};
  AlignSpoke(item);
  orbit.Children.Add(item.Spoke);
  item.Spark=Ring(5,linkAccent,null,0);
  item.Spark.Opacity=0;item.Spark.RenderTransform=new TranslateTransform();
  PlaceOrbit(item.Spark,item.Spoke.X1,item.Spoke.Y1);
  const double width=126;
  var node=ActionButton("",()=>FocusDevice(item),width);
  node.Height=114;node.Margin=new Thickness(0);node.Background=Brushes.Transparent;
  node.Cursor=System.Windows.Input.Cursors.Arrow;
  node.RenderTransform=new TransformGroup{Children={new TranslateTransform(),item.Drift}};
  item.Button=node;
  var icon=new Border{Width=52,Height=52,CornerRadius=new CornerRadius(26),BorderThickness=new Thickness(1),
   Child=DeviceArt(Category(device),34),RenderTransformOrigin=new Point(.5,.5),RenderTransform=new TransformGroup{Children={item.Scale,item.Breath}}};
  item.Face=icon;
  string title=device.Name;
  if(deviceRows.Count(d=>d.Name==device.Name)>1)title+=" · "+device.Type;
  var caption=Label(title,title.Length>17?12:13);
  caption.TextWrapping=TextWrapping.Wrap;caption.TextAlignment=TextAlignment.Center;
  caption.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;caption.LineHeight=17;caption.FontWeight=FontWeights.Medium;
  caption.TextTrimming=TextTrimming.None;
  caption.Measure(new Size(width,Double.PositiveInfinity));
  if(caption.DesiredSize.Height>34)caption.FontSize=11;
  caption.MaxHeight=34;caption.TextTrimming=TextTrimming.CharacterEllipsis;
  caption.Margin=new Thickness(0,8,0,2);
  var connection=Label(device.Connected?device.Connection+BatteryCaption(device):device.Connection+"  ·  已配对",12,device.Connected?linkAccent:Muted);
  connection.TextAlignment=TextAlignment.Center;
  node.Content=new StackPanel{Width=width,Height=114,Children={icon,caption,connection}};
  node.MouseEnter+=(s,e)=>FocusDevice(item);
  node.MouseLeave+=(s,e)=>DelayDismiss();
  PlaceOrbit(node,item.Start.X,item.Start.Y);
  Panel.SetZIndex(node,1);
  satellites.Add(item);
  SetHighlight(item,false);
 }
 static void DrawDevices(List<DeviceEntry> rows){
  linkStatus.Text=rows.Count(d=>d.Connected)+" 个已连接";
  string signature=linkSettings.Accent+"|"+linkSettings.Speed+"|"+DesktopSignals.Enabled("link.battery")+"|"+DesktopSignals.Enabled("link.audio")+
   String.Join("\n",rows.Select(d=>String.Join("|",d.Id,d.Type,d.Name,d.Connected,d.Default,d.Connection,d.Battery,d.Arrival)));
  if(deviceSignature==signature)return;
  deviceSignature=signature;
  linkAccent=Tint(SideSettings.Accents[linkSettings.Accent]);
  chargeArc.Stroke=powerText.Foreground=linkAccent;
  deviceRows=rows;
  ShowDevicePage(Math.Min(devicePage,Math.Max(0,(rows.Count-1)/pageSize)));
 }
 static void TurnDevices(int direction){
  int page=devicePage+direction;
  if(page>=0&&page*pageSize<deviceRows.Count)ShowDevicePage(page);
 }
 static void ShowDevicePage(int page){
  FocusDevice(null);
  foreach(var item in satellites){
   orbit.Children.Remove(item.Button);orbit.Children.Remove(item.Spoke);orbit.Children.Remove(item.Spark);
  }
  satellites.Clear();
  devicePage=page;
  int pages=(deviceRows.Count+pageSize-1)/pageSize;
  previousDevices.Visibility=nextDevices.Visibility=pageText.Visibility=pages>1?Visibility.Visible:Visibility.Collapsed;
  previousDevices.IsEnabled=page>0;nextDevices.IsEnabled=page+1<pages;
  previousDevices.Opacity=previousDevices.IsEnabled?1:.4;
  nextDevices.Opacity=nextDevices.IsEnabled?1:.4;
  pageText.Text=(page+1)+" / "+pages;
  var entries=deviceRows.Skip(page*pageSize).Take(pageSize).ToList();
  for(int i=0;i<entries.Count;i++)AddNode(entries[i],i,entries.Count);
  AnimateOrbit();
 }
 static void DelayDismiss(){
  dismissDetail.Stop();
  dismissDetail.Interval=TimeSpan.FromMilliseconds(focusedDevice!=null&&focusedDevice.Device.Output?320:180);
  dismissDetail.Start();
 }
 static void MoveCenter(bool returning,bool switching){
  // Only nudge the current velocity. Retargeting mid-flight keeps the visible diameter.
  if(returning)centerVelocity=Math.Min(centerVelocity,-475);
  else if(switching)centerVelocity=Math.Max(-190,Math.Min(0,centerVelocity)-145);
  if(centerMoving)return;
  centerMoving=true;
  centerTime=clock.Elapsed.TotalSeconds;
  CompositionTarget.Rendering+=DrawCenter;
 }
 static void DrawCenter(object sender,EventArgs args){
  double now=clock.Elapsed.TotalSeconds;
  double dt=Math.Min(.05,now-centerTime)*LinkSpeed();
  centerTime=now;
  bool open=focusedDevice!=null;
  centerMoving=Spring(ref centerDiameter,ref centerVelocity,open?206:192,dt,open?21:25,.79);
  var homeScale=(ScaleTransform)hub.RenderTransform;
  var deviceScale=(ScaleTransform)detail.RenderTransform;
  homeScale.ScaleX=homeScale.ScaleY=centerDiameter/192;
  deviceScale.ScaleX=deviceScale.ScaleY=centerDiameter/206;
  if(!centerMoving)CompositionTarget.Rendering-=DrawCenter;
 }
 static void ResetCenter(){
  CompositionTarget.Rendering-=DrawCenter;
  centerMoving=false;
  centerDiameter=192;centerVelocity=0;
  hub.BeginAnimation(UIElement.OpacityProperty,null);
  detail.BeginAnimation(UIElement.OpacityProperty,null);
  hub.Opacity=1;detail.Opacity=0;
  detail.Visibility=Visibility.Hidden;
  detailLayers.Children.Clear();
  var scale=(ScaleTransform)hub.RenderTransform;
  scale.ScaleX=scale.ScaleY=1;
 }
 static void FocusDevice(Satellite item){
  dismissDetail.Stop();
  if(item==focusedDevice)return;
  bool switching=focusedDevice!=null&&item!=null;
  if(focusedDevice!=null)SetHighlight(focusedDevice,false);
  focusedDevice=item;
  MoveCenter(item==null,switching);
  if(!switching){
   hub.BeginAnimation(UIElement.OpacityProperty,LinkMotion(hub.Opacity,item==null?1:0,.18));
   detail.BeginAnimation(UIElement.OpacityProperty,LinkMotion(detail.Opacity,item==null?0:1,.18));
  }
  detail.IsHitTestVisible=item!=null;
  if(item==null)return;
  SetHighlight(item,true);
  var device=item.Device;
  var content=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
  content.Children.Add(DeviceArt(Category(device),40));
  var name=Label(device.Name,device.Name.Length>24?14:16);
  name.TextAlignment=TextAlignment.Center;name.FontWeight=FontWeights.SemiBold;
  name.TextWrapping=TextWrapping.Wrap;name.TextTrimming=TextTrimming.None;name.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;name.Width=158;name.LineHeight=20;
  name.Margin=new Thickness(0,5,0,4);
  content.Children.Add(new Viewbox{MaxHeight=62,StretchDirection=StretchDirection.DownOnly,Child=name});
  var type=Label(device.Type+"  ·  "+device.Connection+BatteryCaption(device),13,linkAccent);
  type.TextAlignment=TextAlignment.Center;content.Children.Add(type);
  string state=!device.Connected?"已配对 · 未连接":device.Arrival.HasValue?"接入  "+device.Arrival.Value.ToString("MM/dd HH:mm:ss"):"已连接";
  var arrival=Label(state,12,Muted);arrival.TextAlignment=TextAlignment.Center;
  arrival.Margin=new Thickness(0,4,0,0);content.Children.Add(arrival);
  if(device.Output&&DesktopSignals.Enabled("link.audio")){
   var action=ActionButton(device.Default?"✓  当前输出":"切换输出",()=>ChangeOutput(device),96);
   action.Height=26;action.Margin=new Thickness(0,6,0,0);
   action.Background=Tint("#343F63");action.Foreground=linkAccent;
   action.IsEnabled=!device.Default;
   content.Children.Add(action);
  }
  // Keep the circular shell in place while the previous device fades out.
  if(detailLayers.Children.Count>0){
   var outgoing=detailLayers.Children[detailLayers.Children.Count-1];
   outgoing.IsHitTestVisible=false;
   var fade=LinkMotion(outgoing.Opacity,0,.12);
   fade.Completed+=(s,e)=>detailLayers.Children.Remove(outgoing);
   outgoing.BeginAnimation(UIElement.OpacityProperty,fade);
  }
  detailLayers.Children.Add(content);
  content.BeginAnimation(UIElement.OpacityProperty,LinkMotion(0,1,.19));
  detail.BorderBrush=linkAccent;
  detail.Visibility=Visibility.Visible;
 }
 static Viewbox DeviceArt(string kind,double size){
  var canvas=new Canvas{Width=48,Height=48};
  var metal=new LinearGradientBrush(Color.FromRgb(240,248,255),Color.FromRgb(121,149,206),55);
  var glass=new LinearGradientBrush(Color.FromRgb(125,224,255),Color.FromRgb(104,91,237),55);
  var dark=Tint("#202A46");
  var blue=Tint("#9BDFFF");
  Action<string,Brush> shape=(path,fill)=>canvas.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(path),Fill=fill});
  Action<double,double,double,double,double,Brush> box=(x,y,w,h,r,fill)=>{
   var rect=new Rectangle{Width=w,Height=h,RadiusX=r,RadiusY=r,Fill=fill};
   Canvas.SetLeft(rect,x);Canvas.SetTop(rect,y);canvas.Children.Add(rect);
  };
  switch(kind){
   case "电脑":
   case "显示器":
    box(5,6,38,28,4,metal);box(7,8,34,24,2,dark);box(8,9,32,22,1,glass);
    shape("M8 27 Q18 10 40 13 L40 31 L8 31Z",Tint("#46634BDA"));
    shape("M8 30 Q26 15 40 19 L40 31 L8 31Z",Tint("#704975D9"));
    if(kind=="电脑"){
     shape("M5 35 H43 L47 41 Q47 43 44 43 H4 Q1 43 1 41Z",metal);
     box(19,38,10,2,1,dark);
    }else{
     box(21,34,6,6,1,metal);box(13,40,22,3,1.5,metal);
    }
    break;
   case "麦克风":
    box(16,3,16,27,8,metal);box(18,5,12,22,6,glass);
    shape("M9 19 H12 V22 A12 12 0 0 0 36 22 V19 H39 V22 A15 15 0 0 1 9 22Z",metal);
    box(22,35,4,7,2,metal);box(15,41,18,3,1.5,metal);
    break;
   case "音频":
    shape("M5 27 V24 A19 19 0 0 1 43 24 V27 H38 V24 A14 14 0 0 0 10 24 V27Z",metal);
    box(4,22,10,18,5,glass);box(34,22,10,18,5,glass);
    box(11,21,6,20,3,metal);box(31,21,6,20,3,metal);
    break;
   case "键盘":
    box(2,10,44,29,5,metal);
    box(4,12,40,24,3,dark);
    for(int i=0;i<4;i++)for(int j=0;j<7;j++){
     if(i==3&&j>=2&&j<=4)continue;
     box(6+5.3*j,14+5.4*i,4.2,4,1,i==0?blue:metal);
    }
    box(16.6,30.2,15,4,1,glass);
    break;
   case "鼠标":
    box(11,3,26,42,13,metal);
    box(12,4,24,39,12,glass);
    shape("M12 20 H36 V31 Q36 44 24 44 Q12 44 12 31Z",metal);
    box(23,5,2,15,1,dark);box(21,10,6,10,3,dark);box(22.5,11,3,7,1.5,blue);
    break;
   case "触控":
    box(4,9,40,31,6,metal);box(6,11,36,27,4,dark);box(7,12,34,25,3,glass);
    shape("M22 24 V15 Q22 12 25 14 V23 L28 21 L34 24 V30 L30 36 H23 L16 27 Q15 24 18 24Z",metal);
    break;
   case "摄像头":
    box(17,29,14,10,2,metal);box(10,38,28,4,2,metal);
    box(3,8,42,25,12,metal);box(5,10,38,21,10,dark);
    box(14,10,21,21,10.5,glass);box(17,13,15,15,7.5,dark);
    box(20,16,9,9,4.5,glass);box(21,16,4,4,2,Brushes.White);
    box(8,19,3,3,1.5,blue);
    break;
   case "移动设备":
    box(12,3,24,42,5,metal);box(14,5,20,38,4,glass);
    box(19,6,10,3,1.5,dark);box(19,39,10,2,1,Brushes.White);
    break;
   case "打印与扫描":
    box(12,4,24,18,2,metal);box(4,15,40,22,5,glass);
    box(9,25,30,8,2,dark);box(12,28,24,16,2,metal);
    box(17,33,14,2,1,dark);box(17,38,10,2,1,dark);
    break;
   case "USB":
    box(16,3,16,15,2,metal);box(19,6,3,4,0,dark);box(26,6,3,4,0,dark);
    box(12,15,24,30,6,glass);box(17,21,14,3,1,metal);break;
   default:
    box(7,3,34,42,15,glass);
    canvas.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M15 14 L33 32 L24 40 V8 L33 16 L15 34"),Stroke=Brushes.White,StrokeThickness=3,StrokeLineJoin=PenLineJoin.Round});
    break;
  }
  return new Viewbox{Width=size,Height=size,Child=canvas};
 }
 static async void ChangeOutput(DeviceEntry device){
  if(linkBusy)return;
  linkBusy=true;
  try{
   await Task.Run(()=>Devices.SelectOutput(device.Id));
   linkStatus.Text="已切换到 "+device.Name;
   linkQuery=DateTime.MinValue;
  }catch(Exception){linkStatus.Text="切换失败，请检查音频设备";}
  finally{linkBusy=false;}
 }
}