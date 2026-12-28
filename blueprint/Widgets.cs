using System;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Input;
using System.Runtime.InteropServices;
using System.Linq;
using System.Xml.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using Microsoft.Win32;
using Path=System.IO.Path;
class Widget:Window {
 DockTools tools;
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int h2,int flags);
 [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr h,int i);
 [DllImport("user32.dll")]static extern int SetWindowLong(IntPtr h,int i,int val);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string c,string n);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr p,IntPtr after,string c,string n);
 [DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,int m,IntPtr w,IntPtr l);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 static string root=AppDomain.CurrentDomain.BaseDirectory;
 static string file(string f){return Path.Combine(root,f);}
 static string cfg(string f){return file(@"Config\"+f);}
 static bool clock=Path.GetFileNameWithoutExtension(Environment.GetCommandLineArgs()[0]).EndsWith("Clock");
 static string key=clock?"clock":"dock";
 Canvas canvas=new Canvas();TextBlock face,day,tip;Grid panel=new Grid();
 int pitch,size,split,total,hover=-1,pressed=-1,n;double speed=1,scale=1;
 DateTime version;string old="";IntPtr hwnd;bool pinned=false;
 List<Image> icons=new List<Image>();List<string> names=new List<string>();double[] z,v,dx,dv;
 DispatcherTimer timer=new DispatcherTimer();Stopwatch sw=new Stopwatch();double last;
 bool animating;
 readonly SolidColorBrush ambient=new SolidColorBrush(Colors.Transparent);
 static bool Hidden(){return (int)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced","HideIcons",0)!=0;}
 static void Toggle(){
  var p=FindWindow("Progman",null);var d=FindWindowEx(p,IntPtr.Zero,"SHELLDLL_DefView",null);
  if(d==IntPtr.Zero){IntPtr w=IntPtr.Zero;while((w=FindWindowEx(IntPtr.Zero,w,"WorkerW",null))!=IntPtr.Zero){d=FindWindowEx(w,IntPtr.Zero,"SHELLDLL_DefView",null);if(d!=IntPtr.Zero)break;}}
  if(d!=IntPtr.Zero)PostMessage(d,0x111,new IntPtr(0x7402),IntPtr.Zero);
 }
 T Put<T>(T t,double x,double y) where T:FrameworkElement{Canvas.SetLeft(t,x);Canvas.SetTop(t,y+(clock?0:54));canvas.Children.Add(t);return t;}
 Image Art(string path,double x,double y,double width,double height){
  var b=new BitmapImage();b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.CreateOptions=BitmapCreateOptions.IgnoreImageCache;b.UriSource=new Uri(file(File.Exists(file(path))?path:"Files.png"));b.EndInit();b.Freeze();
  var im=Put(new Image{Source=b,Width=width,Height=height,Stretch=Stretch.Fill,IsHitTestVisible=false},x,y);
  RenderOptions.SetBitmapScalingMode(im,BitmapScalingMode.HighQuality);return im;
 }
 TextBlock Text(int size,string font,double x,double y){return Put(new TextBlock{FontFamily=new FontFamily(font),FontSize=size,Foreground=Brushes.White,IsHitTestVisible=false},x,y);}
 void Clock(){
  canvas.Width=364;canvas.Height=189;face=Text(112,"Segoe UI Light",0,-6);Art("Tide.png",12,149,36,21);day=Text(19,"Microsoft YaHei UI",64,145);
  face.Foreground=new SolidColorBrush(Color.FromRgb(244,249,255));day.Foreground=new SolidColorBrush(Color.FromRgb(225,237,252));
 }
 void Dock(){
  var rows=XElement.Load(file("Applications.xml")).Elements("app").ToList();
  var ids=rows.Select(a=>(string)a.Attribute("id")).ToList();
  names=rows.Select(a=>(string)a.Attribute("name")).ToList();
  split=ids.Count;ids.AddRange(new[]{"AllApps","Manage","Grid","Trash"});names.AddRange(new[]{"所有应用","管理应用栏","桌面图标","回收站"});
  names.AddRange(DockTools.Names);
  n=names.Count;pitch=Math.Min(71,1600/n);size=pitch*83/100;total=n*pitch+88;
  End();canvas.Children.Clear();icons.Clear();hover=pressed=-1;
  canvas.Width=total;canvas.Height=229;z=new double[n];v=new double[n];dx=new double[n];dv=new double[n];
  Art("EdgeL.png",0,52,74,123);Art("EdgeC.png",74,52,total-148,123);Art("EdgeR.png",total-74,52,74,123);
  Put(new Border{Background=ambient,Width=total-8,Height=82,CornerRadius=new CornerRadius(32),IsHitTestVisible=false},4,72);
  Put(new Border{Background=new SolidColorBrush(Color.FromArgb(95,255,255,255)),Width=1.2,Height=42},44+split*pitch,85);
  tip=Text(14,"Microsoft YaHei UI",0,-48);tip.Background=new SolidColorBrush(Color.FromArgb(228,12,17,37));tip.Padding=new Thickness(11,5,11,5);tip.Visibility=Visibility.Hidden;
  for(int i=0;i<n;i++){
   int idx=i,cx=37+i*pitch+pitch/2+(i>=split?14:0);
   var icon=i<ids.Count?Art(@"Native\"+ids[i]+"-plain.png",cx-size/2,106-size/2,size,size):
    Put(DockTools.Icon(i-ids.Count,size),cx-size/2,106-size/2);
   icon.RenderTransformOrigin=new Point(.5,1);icons.Add(icon);
   var hit=Put(new Border{Width=pitch,Height=88,Background=Brushes.Transparent,Cursor=Cursors.Hand},cx-pitch/2,62);
   System.Windows.Automation.AutomationProperties.SetName(hit,names[idx]);
   hit.MouseEnter+=(s,e)=>{hover=idx;tip.Text=idx==split+2?(Hidden()?"显示桌面图标":"隐藏桌面图标"):names[idx];tip.Visibility=Visibility.Visible;tip.Measure(new Size(500,35));Canvas.SetLeft(tip,Math.Max(2,Math.Min(total-tip.DesiredSize.Width-2,cx-tip.DesiredSize.Width/2)));Start();};
   hit.MouseLeave+=(s,e)=>{hover=pressed=-1;tip.Visibility=Visibility.Hidden;Start();};
   hit.MouseLeftButtonDown+=(s,e)=>{pressed=idx;Start();};
   hit.MouseLeftButtonUp+=(s,e)=>{if(pressed!=idx)return;pressed=-1;Start();try{
    if(idx==split+2)Toggle();
    else if(idx==split+3)Process.Start("explorer.exe","shell:RecycleBinFolder");
    else if(idx>=ids.Count)tools.Open(idx-ids.Count,canvas.PointToScreen(new Point(cx,126)));
    else if(idx==split)Launch("BlueHub");
    else if(idx==split+1)Launch("BlueEditor");
    else{
     var target=(string)rows[idx].Attribute("path");
     var cached=file(@"Apps\"+ids[idx]+(target.EndsWith(".url",StringComparison.OrdinalIgnoreCase)?".url":".lnk"));
     if(names[idx]=="DeepSeek Harness"||names[idx]=="MiniMax Code")Client.Open(names[idx]=="MiniMax Code"?"MiniMax":"DeepSeek",false);else if(target=="shell:Desktop")Process.Start("explorer.exe",target);
     else Process.Start(new ProcessStartInfo(File.Exists(cached)?cached:target){UseShellExecute=true});
    }
   }catch(Exception ex){MessageBox.Show(ex.Message,names[idx]);}};
  }
  var prompt=BlueChat.Build(total);Canvas.SetTop(prompt,45);Canvas.SetLeft(prompt,(total-prompt.Width)/2);canvas.Children.Add(prompt);
  version=File.GetLastWriteTimeUtc(file("Applications.xml"));old="";
 }
 static void Launch(string name){Process.Start(file(name+".exe"));}
 void Start(){if(animating)return;animating=true;sw.Restart();last=0;CompositionTarget.Rendering+=Draw;}
 void End(){if(!animating)return;animating=false;CompositionTarget.Rendering-=Draw;}
 static void Spring(ref double a,ref double b,double t,double dt){
  b=(b+(t-a)*.091*dt)*Math.Pow(.714,dt);a+=b*dt;
  if(Math.Abs(a-t)<.002&&Math.Abs(b)<.001){a=t;b=0;}
 }
 void Draw(object sender,EventArgs ev){
  var now=sw.Elapsed.TotalSeconds;var dt=Math.Min(4,(now-last)*125*speed);last=now;bool more=false;
  for(int i=0;i<n;i++){
   int d=i-hover,a=Math.Abs(d);double zoom=0,push=0;
   if(hover>=0&&(i<split)==(hover<split)){
    zoom=a==0?(pressed==i?.42:1):a==1?.43:a==2?.1:a==3?.015:0;
    push=Math.Sign(d)*(a==1?.96:a==2?.56:a==3?.18:0);
   }
   for(double left=dt;left>0;left-=1){double step=Math.Min(1,left);Spring(ref z[i],ref v[i],zoom,step);Spring(ref dx[i],ref dv[i],push,step);}
   if(z[i]!=zoom||dx[i]!=push)more=true;
   double s=1+.32*z[i];icons[i].RenderTransform=new MatrixTransform(s,0,0,s,dx[i]*pitch*.154,-8*z[i]);
  }
  if(!more)End();
 }
 void Refresh(){
  if(File.Exists(cfg(key+".stop"))){File.Delete(cfg(key+".stop"));Close();return;}
  if(clock){var t=DateTime.Now;face.Text=t.ToString("HH:mm");day.Text=t.ToString("MM 月  dd 日")+"     ·     星期"+"日一二三四五六"[(int)t.DayOfWeek];}
  else if(version!=File.GetLastWriteTimeUtc(file("Applications.xml")))Dock();
 string f=cfg(key+".cfg"),raw=File.Exists(f)?File.ReadAllText(f):"100,100,0,0";
  if(!clock){
   double glass=File.Exists(cfg("glass"))?Math.Max(0,Math.Min(100,int.Parse(File.ReadAllText(cfg("glass")))))/100.0:1;
   for(int i=0;i<5;i++)canvas.Children[i].Opacity=glass;
   DesktopSignals.Paint(ambient,"dock",80);
  }
  var area=SystemParameters.WorkArea;string sig=raw+area.ToString()+File.Exists(cfg(key+".top"));
  if(sig!=old){
   var a=raw.Split(',').Select(int.Parse).ToArray();scale=Math.Min(a[0]/100.0,(area.Width-12)/canvas.Width);
   Opacity=a[1]/100.0;canvas.LayoutTransform=new ScaleTransform(scale,scale);Width=canvas.Width*scale;Height=canvas.Height*scale;
   Left=area.Left+Math.Max(0,Math.Min(area.Width-Width,(clock?area.Width*.087:(area.Width-Width)/2)+a[2]));
   Top=area.Top+Math.Max(0,Math.Min(area.Height-Height,(clock?area.Height*.129:area.Height-Height-38)+a[3]));
   pinned=File.Exists(cfg(key+".top"));Topmost=pinned;old=sig;
   SetWindowPos(hwnd,new IntPtr(pinned?-1:1),0,0,0,0,0x13);
  }
  if(!clock)speed=DesktopSignals.MotionSpeed("dock")/100.0;
  if(clock)panel.Visibility=Hidden()?Visibility.Visible:Visibility.Hidden;
  if(!pinned&&!IsKeyboardFocusWithin&&GetForegroundWindow()==FindWindow("Progman",null))SetWindowPos(hwnd,new IntPtr(1),0,0,0,0,0x53);
 }
 public Widget(){
  Title=clock?"Blueprint Clock":"Blueprint Dock";WindowStyle=WindowStyle.None;AllowsTransparency=true;Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;Focusable=false;ResizeMode=ResizeMode.NoResize;
  Content=panel;panel.Children.Add(canvas);
  if(clock)Clock();else{tools=new DockTools(this);Dock();}
  Deactivated+=(s,e)=>{if(!pinned)SetWindowPos(hwnd,new IntPtr(1),0,0,0,0,0x13);};
  var menu=new ContextMenu();
  var note=new MenuItem{Header="记事与闹钟"};note.Click+=(s,e)=>Launch("BlueNotes");menu.Items.Add(note);
  if(!clock){var add=new MenuItem{Header="管理应用栏"};add.Click+=(s,e)=>Launch("BlueEditor");menu.Items.Add(add);}
  var control=new MenuItem{Header="Blueprint 控制中心"};control.Click+=(s,e)=>Launch("Blueprint");menu.Items.Add(control);ContextMenu=menu;
  Width=canvas.Width;Height=canvas.Height;
  SourceInitialized+=(s,e)=>{hwnd=new WindowInteropHelper(this).Handle;SetWindowLong(hwnd,-20,GetWindowLong(hwnd,-20)|0x80|(clock?0x8000020:0));};
  Loaded+=(s,e)=>{Refresh();UpdateLayout();};
  timer.Interval=TimeSpan.FromMilliseconds(500);timer.Tick+=(s,e)=>{try{Refresh();}catch(IOException){}catch(FormatException){}};timer.Start();
 }
 [STAThread]static void Main(string[] args){
  bool ok;using(var mutex=new System.Threading.Mutex(true,"Local\\BlueSuite"+key,out ok)){
   if(!ok)return;
   var app=new Application();app.ShutdownMode=ShutdownMode.OnMainWindowClose;var w=new Widget();
   if(args.Length>0&&args[0]=="preview"){w.Loaded+=(s,e)=>{var bmp=new RenderTargetBitmap((int)w.Width,(int)w.Height,96,96,PixelFormats.Pbgra32);bmp.Render(w.panel);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var f=File.Create(file(key+".png")))enc.Save(f);w.Close();};}
   app.Run(w);
  }
 }
}