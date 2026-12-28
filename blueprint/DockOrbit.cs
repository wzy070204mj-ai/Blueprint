using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Input;
using System.Windows.Threading;

internal sealed class DockOrbit:Canvas {
 internal sealed class Item{
  public string Title,Detail,Subtitle;
  public ImageSource Icon;
  public Action Open,NativeMenu;
  public Func<bool> CanClose,Close;
 }
 sealed class Node{
  public Item Item;
  public Point Position;
  public Vector Velocity,Course;
  public double Turn,Phase;
  public Border Face;
  public StackPanel Body;
  public Line Line;
  public Ellipse Spark;
  public ScaleTransform Scale=new ScaleTransform();
  public TranslateTransform Intro=new TranslateTransform();
 }
 const int Limit=10;
 const double X=252,Y=268;
 readonly Point origin=new Point(X,Y);
 readonly List<Node> nodes=new List<Node>();
 readonly List<Item> items;
 readonly Stopwatch time=Stopwatch.StartNew();
 readonly Random random=new Random();
 readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(25)};
 readonly DispatcherTimer leave=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(160)};
 readonly Grid center=new Grid{Width=184,Height=184,RenderTransformOrigin=new Point(.5,.5)};
 readonly ScaleTransform zoom=new ScaleTransform();
 readonly Brush accent;
 readonly double speed;
 readonly Window owner;
 readonly int mode;
 readonly TextBlock pages;
 Node focus;
 int page;
 double last,diameter=184,velocity,ready;
 static Brush Halo(string inner,string outer){
  return new RadialGradientBrush((Color)ColorConverter.ConvertFromString(inner),(Color)ColorConverter.ConvertFromString(outer));
 }
 void Place(FrameworkElement item,Point point){
  SetLeft(item,point.X-item.Width*.5);SetTop(item,point.Y-item.Height*.5);
 }
 void Ring(double size,Brush fill,Brush line){
  var ring=new Ellipse{Width=size,Height=size,Fill=fill,Stroke=line,StrokeThickness=1,IsHitTestVisible=false};
  Children.Add(ring);Place(ring,origin);
 }
 static TextBlock Caption(string title,int size,Brush ink){
  return new TextBlock{Text=title,FontSize=size,Foreground=ink,TextTrimming=TextTrimming.CharacterEllipsis,
   TextAlignment=TextAlignment.Center,HorizontalAlignment=HorizontalAlignment.Stretch,Margin=new Thickness(0,4,0,0)};
 }
 Image Picture(Item item,int size){
  var icon=item!=null&&item.Icon!=null?new Image{Source=item.Icon,Width=size,Height=size}:DockTools.Icon(mode,size);
  if(mode==2&&item!=null&&item.Icon!=null)icon.Clip=new RectangleGeometry(new Rect(0,0,size,size),size*.22,size*.22);
  RenderOptions.SetBitmapScalingMode(icon,BitmapScalingMode.HighQuality);
  return icon;
 }
 internal DockOrbit(Window window,int kind,List<Item> data,TextBlock count){
  mode=kind;owner=window;items=data;pages=count;
  Width=504;Height=540;Background=Brushes.Transparent;ClipToBounds=true;
  var settings=SideSettings.Load(true);
  accent=DockTools.Ink(SideSettings.Accents[settings.Accent]);
  speed=(settings.Speed==0?DesktopSignals.MotionSpeed("island"):settings.Speed)/100d;
  center.RenderTransform=zoom;
  center.MouseEnter+=(s,e)=>leave.Stop();
  center.MouseLeave+=(s,e)=>leave.Start();
  center.MouseLeftButtonUp+=(s,e)=>{if(focus!=null)Open(focus.Item);};
  center.MouseRightButtonUp+=(s,e)=>{if(focus!=null)Context(focus.Item,e);};
  leave.Tick+=(s,e)=>{leave.Stop();if(!center.IsMouseOver)FocusNode(null);};
  timer.Tick+=(s,e)=>Advance();
  owner.Closed+=(s,e)=>{timer.Stop();leave.Stop();};
  PreviewMouseWheel+=(s,e)=>{Turn(e.Delta>0?-1:1);e.Handled=true;};
  ShowPage();
  timer.Start();
 }
 internal void Turn(int change){
  if(page+change<0||(page+change)*Limit>=items.Count)return;
  page+=change;ShowPage();
 }
 void ShowPage(){
  Children.Clear();nodes.Clear();focus=null;leave.Stop();
  Ring(495,Halo("#542D518E","#00162139"),null);
  Ring(259,null,DockTools.Ink("#28395782"));
  Ring(217,null,DockTools.Ink("#354783A8"));
  Children.Add(center);SetZIndex(center,2);Place(center,origin);
  SetCenter(null);
  var current=items.Skip(page*Limit).Take(Limit).ToArray();
  int total=(items.Count+Limit-1)/Limit;
  pages.Text=items.Count+" 项"+(total>1?"  ·  "+(page+1)+"/"+total:"");
  for(int i=0;i<current.Length;i++)Add(current[i],i,current.Length);
  last=time.Elapsed.TotalSeconds;
  ready=last+(.42+current.Length*.022)/speed;
 }
 void Open(Item item){
  owner.Close();item.Open();
 }
 void Context(Item item,MouseButtonEventArgs e){
  e.Handled=true;
  if(item.NativeMenu!=null){
   owner.Close();
   item.NativeMenu();
   return;
  }
  if(item.CanClose==null||item.Close==null||!item.CanClose())return;
  var target=(FrameworkElement)e.Source;
  var menu=new ContextMenu{PlacementTarget=target,Background=DockTools.Ink("#18243D"),
   BorderBrush=DockTools.Ink("#637BA7"),BorderThickness=new Thickness(1),Padding=new Thickness(5),HasDropShadow=false};
  var close=DockTools.Button("关闭窗口",()=>{
   menu.IsOpen=false;
   if(item.Close())owner.Close();
  });
  close.Width=112;close.Foreground=DockTools.Ink("#FFD8DE");
  menu.Items.Add(close);
  menu.Opened+=(s,args)=>{if(!item.CanClose())menu.IsOpen=false;};
  menu.Closed+=(s,args)=>{if(target.ContextMenu==menu)target.ContextMenu=null;};
  target.ContextMenu=menu;
  menu.IsOpen=true;
 }
 void SetCenter(Item item){
  var content=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Width=155};
  content.Children.Add(Picture(item,item==null?52:41));
  var title=Caption(item==null?DockTools.Names[mode]:item.Title,item==null?18:15,Brushes.White);
  title.FontWeight=FontWeights.SemiBold;title.Margin=new Thickness(0,8,0,3);
  content.Children.Add(title);
  if(item==null){
   content.Children.Add(Caption(items.Count==0?"暂无项目":items.Count+" 项",14,accent));
   if(items.Count>0)content.Children.Add(Caption(items.Count>Limit?"滚轮翻页 · 点击打开":"悬停查看 · 点击打开",11,DockTools.Ink("#A8B9D7")));
  }else{
   var detail=Caption(item.Detail,12,accent);
   detail.TextWrapping=TextWrapping.Wrap;detail.MaxHeight=52;
   if(item.Detail!=item.Title)content.Children.Add(detail);
   content.Children.Add(Caption(mode==1?"点击恢复窗口":"点击打开",11,DockTools.Ink("#B1C4E4")));
  }
  var face=new Border{CornerRadius=new CornerRadius(92),Background=Halo("#293A60","#111827"),
   BorderBrush=item==null?DockTools.Ink("#4D7091BD"):accent,BorderThickness=new Thickness(1),Child=content};
  var previous=center.Children.OfType<Border>().LastOrDefault();
  foreach(var old in center.Children.OfType<Border>().Where(x=>x!=previous).ToArray())center.Children.Remove(old);
  if(previous!=null){
   var fade=new DoubleAnimation(0,TimeSpan.FromSeconds(.14/speed));
   fade.Completed+=(s,e)=>center.Children.Remove(previous);
   previous.BeginAnimation(OpacityProperty,fade);
  }
  center.Children.Add(face);
  face.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromSeconds(.19/speed)));
  center.Cursor=item==null?Cursors.Arrow:Cursors.Hand;
 }
 void FocusNode(Node node){
  leave.Stop();
  if(node==focus)return;
  if(focus!=null)Highlight(focus,false);
  focus=node;
  if(node!=null)Highlight(node,true);
  else velocity=-365;
  SetCenter(node==null?null:node.Item);
 }
 void Highlight(Node node,bool active){
  node.Face.BorderBrush=active?accent:DockTools.Ink("#616A85B0");
  node.Face.Background=active?Halo("#4B629C","#202C4A"):Halo("#2D3D60","#121928");
  node.Line.Stroke=active?accent:DockTools.Ink("#485B709A");
  var curve=new DoubleAnimation(active?1.24:1,TimeSpan.FromSeconds(.24/speed)){
   EasingFunction=new BackEase{Amplitude=.4,EasingMode=EasingMode.EaseOut}};
  node.Scale.BeginAnimation(ScaleTransform.ScaleXProperty,curve);
  node.Scale.BeginAnimation(ScaleTransform.ScaleYProperty,curve);
  node.Spark.Visibility=active?Visibility.Visible:Visibility.Hidden;
  if(active)Align(node);
 }
 Point Position(int index,int count){
  if(count==1)return new Point(X,75);
  int across=(count+2)/4;
  int right=(count-2*across+1)/2,left=count-2*across-right;
  if(index<across)return new Point(X+(index-(across-1)*.5)*152,70);
  index-=across;
  if(index<right)return new Point(X+177,Y+(index-(right-1)*.5)*112);
  index-=right;
  if(index<across)return new Point(X+((across-1)*.5-index)*152,462);
  return new Point(X-177,Y+((left-1)*.5-(index-across))*112);
 }
 void Add(Item item,int index,int count){
  var node=new Node{Item=item,Position=Position(index,count),Phase=random.NextDouble()*6.28};
  nodes.Add(node);
  node.Line=new Line{StrokeThickness=1.25,IsHitTestVisible=false};
  node.Spark=new Ellipse{Width=5,Height=5,Fill=accent,IsHitTestVisible=false,Visibility=Visibility.Hidden};
  Children.Add(node.Line);Children.Add(node.Spark);
  var image=Picture(item,32);
  node.Face=new Border{Width=54,Height=54,CornerRadius=new CornerRadius(27),BorderThickness=new Thickness(1),
   Child=image,RenderTransformOrigin=new Point(.5,.5),RenderTransform=node.Scale};
  var name=Caption(item.Title,item.Title.Length>12?12:13,Brushes.White);name.Margin=new Thickness(0,7,0,1);
  var type=Caption(item.Subtitle,11,accent);
  node.Body=new StackPanel{Width=126,Height=100,Cursor=Cursors.Hand,Background=Brushes.Transparent,
   RenderTransform=node.Intro,Children={node.Face,name,type}};
  node.Body.MouseEnter+=(s,e)=>{if(time.Elapsed.TotalSeconds>ready)FocusNode(node);};
  node.Body.MouseMove+=(s,e)=>{if(time.Elapsed.TotalSeconds>ready&&focus!=node)FocusNode(node);};
  node.Body.MouseLeave+=(s,e)=>{if(node==focus)leave.Start();};
  node.Body.MouseLeftButtonUp+=(s,e)=>Open(item);
  node.Body.MouseRightButtonUp+=(s,e)=>Context(item,e);
  Children.Add(node.Body);SetZIndex(node.Body,1);
  Highlight(node,false);Align(node);
  var delta=origin-node.Position;
  var duration=TimeSpan.FromSeconds(.42/speed);
  var delay=TimeSpan.FromSeconds(index*.022/speed);
  node.Intro.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(delta.X*.55,0,duration){BeginTime=delay,EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
  node.Intro.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(delta.Y*.55,0,duration){BeginTime=delay,EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
  node.Body.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,duration){BeginTime=delay});
 }
 void Align(Node node){
  Place(node.Body,node.Position);
  var icon=node.Position-new Vector(0,23);
  var dir=icon-origin;dir.Normalize();
  var start=origin+dir*93;
  var end=icon-dir*(30+Math.Max(0,-dir.Y)*46);
  node.Line.X1=start.X;node.Line.Y1=start.Y;node.Line.X2=end.X;node.Line.Y2=end.Y;
  if(node==focus){
   double t=time.Elapsed.TotalSeconds*speed*.68%1;
   Place(node.Spark,start+(end-start)*t);
   node.Spark.Opacity=Math.Sin(Math.PI*t);
  }
 }
 void Advance(){
  double now=time.Elapsed.TotalSeconds;
  double dt=Math.Min(.05,now-last)*Math.Sqrt(speed);last=now;
  double target=focus==null?184:201;
  velocity+=((target-diameter)*390-velocity*30)*dt;
  diameter+=velocity*dt;
  zoom.ScaleX=zoom.ScaleY=diameter/184;
  foreach(var node in nodes){
   if(node==focus||node.Body.IsMouseOver)continue;
   if((node.Turn-=dt)<=0){
    node.Turn=4+random.NextDouble()*8;
    var angle=random.NextDouble()*Math.PI*2;
    node.Course=new Vector(Math.Cos(angle),Math.Sin(angle))*(8+random.NextDouble()*10);
   }
   var radial=node.Position-origin;
   var tangent=new Vector(-radial.Y,radial.X)/radial.Length;
   node.Velocity+=(node.Course+tangent*5-node.Velocity)*dt;
   node.Position+=node.Velocity*dt;
  }
  for(int pass=0;pass<4;pass++){
   for(int i=0;i<nodes.Count;i++)for(int j=i+1;j<nodes.Count;j++){
    var a=nodes[i];var b=nodes[j];var delta=b.Position-a.Position;
    double x=delta.X/130,y=delta.Y/105;
    double d=Math.Sqrt(x*x+y*y);
    if(d>=1||d<.001)continue;
    var push=delta*((1-d)/d);
    if(a!=focus)a.Position-=push*(b==focus?1:.5);
    if(b!=focus)b.Position+=push*(a==focus?1:.5);
   }
   foreach(var node in nodes){
    if(node==focus)continue;
    var point=node.Position;
    var delta=point-origin;
    var nearest=new Vector(Math.Sign(delta.X)*Math.Max(0,Math.Abs(delta.X)-59),Math.Sign(delta.Y)*Math.Max(0,Math.Abs(delta.Y)-48));
    if(nearest.Length>0&&nearest.Length<105)point+=nearest*((105-nearest.Length)/nearest.Length);
    node.Position=new Point(Math.Max(65,Math.Min(439,point.X)),Math.Max(56,Math.Min(482,point.Y)));
   }
  }
  foreach(var node in nodes)Align(node);
 }
}