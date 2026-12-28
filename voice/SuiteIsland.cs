using System;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Threading;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Input;
using Windows.Media.Control;
using Windows.Storage.Streams;
using Session=Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Manager=Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Forms=System.Windows.Forms;
using Status=Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;
partial class Island {
 [DllImport("kernel32.dll")]static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
 [DllImport("kernel32.dll")]static extern bool GlobalMemoryStatusEx([In,Out] uint[] data);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern bool IsZoomed(IntPtr h);
 [DllImport("shell32.dll")]static extern int SHQueryUserNotificationState(out int state);
 static Window win;
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder name,int size);
 static string directory=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Config");
 static string ModePath(string key){return Path.Combine(directory,key+".desktop");}
 static bool DesktopOnly(string key){return File.Exists(ModePath(key));}
 static bool OnDesktop(){
  var name=new System.Text.StringBuilder(128);GetClassName(GetForegroundWindow(),name,128);
  return name.ToString()=="Progman"||name.ToString()=="WorkerW";
 }
 static bool fullMode;
 static int displayMode;
 static bool HideIsland(int mode,bool unavailable,bool desktopOnly,bool priority){
  return !priority&&(mode==2||desktopOnly||mode==0&&unavailable);
 }
 static void SyncDisplay(){
  if(testing||manual||pill.ContextMenu.IsOpen)return;
  displayMode=DesktopSignals.Number("island.mode",0,0,2);
  bool next=HideIsland(displayMode,fullMode,DesktopOnly("island")&&!OnDesktop(),talking||ringing);
  if(next==hide)return;
  hide=next;
  if(hide){CloseInbox();Dismiss();pending.Clear();win.Hide();}
  else {Position();win.Show();}
 }
 static void AddModes(ContextMenu menu,string title,params string[] keys){
  var group=new MenuItem{Header=title};menu.Items.Add(group);
  foreach(bool only in new[]{true,false}){
   var item=new MenuItem{Header=only?"仅桌面显示":"跨应用显示",IsCheckable=true};
   group.Items.Add(item);
   group.SubmenuOpened+=(s,e)=>item.IsChecked=keys.All(k=>DesktopOnly(k)==only);
   item.Click+=(s,e)=>{
    Directory.CreateDirectory(directory);
    foreach(var k in keys){if(only)File.WriteAllText(ModePath(k),"1");else File.Delete(ModePath(k));}
   };
  }
 }
 static Grid small,big;
 static Grid pill;
 static Manager manager;
 static Session current;
 static string chosen=null,lastKey="",battery="",lastError="";
 static bool expanded,playing,busy,manual,loading,hasMedia,compact,hide,testing;
 static int ticks;
 static long idle0,total0;
 static double start,duration;
 static DateTime holdTo;
 static DispatcherTimer leave=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(165)};
 static T Get<T>(string name) where T:class{return win.FindName(name) as T;}
 static Button B(string n){return Get<Button>(n);}
 static TextBlock Txt(string n){return Get<TextBlock>(n);}
 internal static async Task<T> Run<T>(Windows.Foundation.IAsyncOperation<T> op){
  for(int i=0;op.Status==Windows.Foundation.AsyncStatus.Started;i++){
   if(i>=150){op.Cancel();throw new TimeoutException();}
   await Task.Delay(25);
  }
  return op.GetResults();
 }
 static double motion=1;
 static void Position(){
  try{
   var f=Path.Combine(directory,"island.cfg");var vals=(File.Exists(f)?File.ReadAllText(f):"100,100,0,0").Split(',').Select(int.Parse).ToArray();
   double scale=vals[0]/100.0;
   if(win.Width!=510*scale){win.Width=510*scale;Get<Grid>("Canvas").LayoutTransform=new ScaleTransform(scale,scale);}
   win.Height=(inboxOpen||height>209?380:220)*scale;
   win.Left=Math.Round((SystemParameters.PrimaryScreenWidth-win.Width)/2+vals[2]);win.Top=Math.Max(0,vals[3]);win.Opacity=vals[1]/100.0;
   motion=DesktopSignals.MotionSpeed("island")/100.0;
  }catch{}
 }
 static RectangleGeometry clip=new RectangleGeometry();
 static MatrixTransform mini=new MatrixTransform(),panel=new MatrixTransform();
 static Stopwatch clock=Stopwatch.StartNew();
 static double width=176,height=37,top=6,vw,vh,vt,previous;
 static bool animating,bench;
 static System.Collections.Generic.List<double> samples=new System.Collections.Generic.List<double>();
 static double Smooth(double a,double b,double v){
  double x=Math.Max(0,Math.Min(1,(v-a)/(b-a)));return x*x*(3-2*x);
 }
 static void Paint(){
  if(toast!=null){toast.Visibility=announcing&&!talking?Visibility.Visible:Visibility.Collapsed;if(announcing){toast.RenderTransform=new TranslateTransform(0,top+height*.5-110);}}
  double radius=Math.Min(height*.5,18.5+6*Smooth(37,188,height));
  clip.Rect=new Rect(205-width*.5,top,width,height);
  clip.RadiusX=clip.RadiusY=radius;
  double f=Smooth(38,155,height),a=Smooth(5,31,height)*(1-Smooth(40,101,height));
  double scale=.88+.12*Smooth(36,188,height);
  panel.Matrix=new Matrix(scale,0,0,scale,205*(1-scale),top+height*.5-110*scale);
  double s=.93+.07*a;
  mini.Matrix=new Matrix(s,0,0,s,205*(1-s),top+height*.5-110*s);
  PaintBadge();
  PaintInbox();
  if(inboxOpen)return;
  if(talking){shift.Y=top+height*.5-110;small.Opacity=big.Opacity=0;big.IsHitTestVisible=small.IsHitTestVisible=false;return;}small.Opacity=announcing?0:a;big.Opacity=announcing?0:f;
  big.IsHitTestVisible=!announcing&&expanded&&f>.75;small.IsHitTestVisible=!expanded&&a>.55;
 }
 static bool Spring(ref double p,ref double v,double goal,double dt,double k,double damping){
  double a=p-goal,b=k*damping,q=k*Math.Sqrt(1-damping*damping);
  double c=Math.Cos(q*dt),s=Math.Sin(q*dt)/q,e=Math.Exp(-b*dt);
  p=goal+e*(a*c+(v+b*a)*s);
  v=e*(v*c-(v*b+a*k*k)*s);
  if(Math.Abs(p-goal)<.08&&Math.Abs(v)<2){p=goal;v=0;return false;}
  return true;
 }
 static void Draw(object sender,EventArgs args){
  double now=clock.Elapsed.TotalSeconds,dt=now-previous;
  if(dt<.002)return;
  if(bench)samples.Add(now);
  previous=now;dt*=motion;
  bool tuck=compact&&!expanded&&displayMode==0;
  bool live=Spring(ref width,ref vw,talking?390:announcing?358:expanded?390:tuck?108:hasMedia?248:176,dt,expanded?21:25,expanded?.79:.90);
  live|=Spring(ref height,ref vh,talking?104:announcing?82:inboxOpen?354:expanded?188:tuck?5:37,dt,expanded?20:24,expanded?.815:.92);
  if(!inboxOpen&&height<=209&&win.Height>220*win.Width/510)win.Height=220*win.Width/510;
  if(badge!=null)live|=Spring(ref badgeScale,ref badgeVelocity,noticeVisible?1:0,dt,21,.79);
  live|=Spring(ref top,ref vt,tuck?0:6,dt,29,.96);
  Paint();
  if(!live){
   CompositionTarget.Rendering-=Draw;animating=false;
   if(bench&&samples.Count>1){
    double elapsed=samples.Last()-samples.First();
    File.AppendAllText("work/timing.txt",String.Format("{0}  {1} frames  {2:F1} ms  {3:F1}/s\n",expanded,samples.Count,elapsed*1000,(samples.Count-1)/elapsed));
    samples.Clear();
   }
  }
 }
 static void Layout(bool open){
  expanded=open;
  small.Width=hasMedia?222:150;
  if(animating)return;
  previous=clock.Elapsed.TotalSeconds;
  animating=true;CompositionTarget.Rendering+=Draw;
 }
 static void Enter(){if(talking||inboxOpen)return;
  leave.Stop();if(autoMedia){timeout.Stop();autoMedia=false;}if(!expanded&&DateTime.Now>=holdTo)Layout(true);
 }
 static void ClosePanel(){inboxOpen=false;autoMedia=false;timeout.Stop();leave.Stop();holdTo=DateTime.Now.AddMilliseconds(190);Layout(false);}
 static async void Profile(){
  await Task.Delay(340);
  Layout(true);await Task.Delay(675);Layout(false);await Task.Delay(575);
  Layout(true);await Task.Delay(115);Layout(false);await Task.Delay(90);Layout(true);
  await Task.Delay(690);Layout(false);await Task.Delay(650);win.Close();
 }


 static void Bars(bool animate){
  StackPanel bars=Get<StackPanel>("Bars");
  if((bars.Visibility==Visibility.Visible)==animate)return;
  bars.Visibility=animate?Visibility.Visible:Visibility.Collapsed;
  Get<TextBlock>("Energy").Visibility=animate?Visibility.Collapsed:Visibility.Visible;
  int i=0;foreach(Border b in bars.Children){
   var sc=b.RenderTransform as ScaleTransform; if(!animate){if(sc!=null)sc.BeginAnimation(ScaleTransform.ScaleYProperty,null);continue;} b.Height=18;b.RenderTransformOrigin=new Point(.5,.5);sc=new ScaleTransform();b.RenderTransform=sc;
   var a=new DoubleAnimation(.22,1-(i%3)*.16,TimeSpan.FromMilliseconds(220+((i*109)%190))){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase()};
   Timeline.SetDesiredFrameRate(a,90);sc.BeginAnimation(ScaleTransform.ScaleYProperty,a);i++;
  }
 }
 static void Stats(){
  long idle,k,u;
  string cpu="—";
  if(GetSystemTimes(out idle,out k,out u)){
   long span=k+u-total0;
   if(span>0&&total0!=0)cpu=Math.Min(100,Math.Max(0,100-(idle-idle0)*100/span))+"%";
   idle0=idle;total0=k+u;
  }
  uint[] mem=new uint[16];mem[0]=64;GlobalMemoryStatusEx(mem);
  var power=Forms.SystemInformation.PowerStatus;
  int val=(int)Math.Round(power.BatteryLifePercent*100);
  battery=val>=0&&val<=100?val+"%":"AC";
  Txt("Energy").Text=battery;
  Txt("Date").Text=DateTime.Now.ToString("MM月dd日  HH:mm");
  Txt("Stats").Text="CPU "+cpu+"    内存 "+mem[1]+"%    电量 "+battery;
  cpuText=cpu;ramText=mem[1]+"%";
  UpdateSide();FocusTick();
  if(!testing&&!bench){RefreshWeather();DesktopSignals.Paint(islandTint,"island",65);SyncNoticeOptions();}
  if(!hasMedia)Txt("MiniTitle").Text=DateTime.Now.ToString("HH:mm");
  int mode=0;SHQueryUserNotificationState(out mode);
  suppressed=mode==1||mode==6;bool fullscreen=mode==3||mode==4||mode==1;
  if((suppressed||fullscreen&&displayMode==0)&&(autoMedia||announcing&&!showingNotice)&&!ringing)Dismiss();
  fullMode=fullscreen;SyncDisplay();
  bool tuck=displayMode==0&&IsZoomed(GetForegroundWindow())&&!hasMedia;
  if(!expanded&&tuck!=compact){compact=tuck;Layout(false);}
  Power(val,(int)power.PowerLineStatus);Ring();Poll();Position();
 }
 static string Format(double seconds){var ts=TimeSpan.FromSeconds(Math.Max(0,seconds));return ts.TotalHours>=1?ts.ToString(@"h\:mm\:ss"):ts.ToString(@"m\:ss");}
 static void Progress(double pos,double len){
  duration=Math.Max(0,len);pos=Math.Max(0,Math.Min(pos,duration));
  Txt("Elapsed").Text=duration>0?Format(pos):"—";
  Txt("Length").Text=duration>0?Format(duration):"—";
  var line=Get<Border>("Fill");double ratio=duration>0?pos/duration:0;line.Width=262;var scale=new ScaleTransform(ratio,1);line.RenderTransform=scale;if(playing&&duration>0&&expanded)scale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(ratio,Math.Min(1,ratio+.88/duration),TimeSpan.FromMilliseconds(880)));
 }
 static void ShowMedia(bool active,bool play,string title,string by){
  bool change=active!=hasMedia;hasMedia=active;playing=play;
  Scroll("MiniTitle",active?title:DateTime.Now.ToString("HH:mm"),active?139:67,true);
  Scroll("TitleLine",title,242,true);Scroll("Artist",by,242,true);
  B("Toggle").Content=play?"\uE769":"\uE768";
  B("Toggle").ToolTip=active?(play?"暂停":"播放"):"选择音乐或视频";
  Bars(play);if(change&&!expanded)Layout(false);
 }
 static void Art(BitmapSource src){Get<Image>("Art").Source=src;Get<Image>("MiniArt").Source=src;}
 static async Task<BitmapSource> Decode(IRandomAccessStreamReference cover){
  if(cover==null)return null;
  try{
   using(var st=await Run(cover.OpenReadAsync())){
    if(st.Size>6000000||st.Size==0)return null;
    using(var rd=new DataReader(st.GetInputStreamAt(0))){
     var load=rd.LoadAsync((uint)st.Size);int n=0;
     while(load.Status==Windows.Foundation.AsyncStatus.Started&&n++<60)await Task.Delay(20);
     if(load.Status!=Windows.Foundation.AsyncStatus.Completed)return null;
     var bytes=new byte[load.GetResults()];rd.ReadBytes(bytes);
     using(var ms=new MemoryStream(bytes)){
      var img=new BitmapImage();img.BeginInit();img.StreamSource=ms;img.DecodePixelWidth=112;img.CacheOption=BitmapCacheOption.OnLoad;img.EndInit();img.Freeze();return img;
     }
    }
   }
  }catch{}return null;
 }
 static void Empty(){
  current=null;start=0;lastKey="";Art(null);Progress(0,0);
  B("Prev").IsEnabled=B("Next").IsEnabled=B("Switch").IsEnabled=false;
  B("Toggle").IsEnabled=true;
  ShowMedia(false,false,"媒体中心",manager==null?"可打开本地音乐或视频":"点击播放，或用左侧按钮打开文件");
 }
 static async Task Refresh(){
  if(busy)return;busy=true;
  try{
   if(manager==null)manager=await Run(Manager.RequestAsync());
   var sessions=manager.GetSessions();
   var session=chosen==null?manager.GetCurrentSession():sessions.FirstOrDefault(e=>e.SourceAppUserModelId==chosen);
   if(session==null){chosen=null;session=manager.GetCurrentSession()??sessions.FirstOrDefault();}
   if(session==null){if(hasMedia||ticks<=2)Empty();return;}
   current=session;
   var status=session.GetPlaybackInfo();
   bool play=status.PlaybackStatus==Status.Playing;
   var ct=status.Controls;
   string source=session.SourceAppUserModelId.Split('!')[0].Split('_')[0].Split('.').Last();
   if(source=="exe")source=System.IO.Path.GetFileNameWithoutExtension(session.SourceAppUserModelId);
   var prop=await Run(session.TryGetMediaPropertiesAsync());
   var title=String.IsNullOrWhiteSpace(prop.Title)?source:prop.Title;
   var artist=String.IsNullOrWhiteSpace(prop.Artist)?source:prop.Artist;
   var key=session.SourceAppUserModelId+title+artist;
   bool trigger=play&&(!playing||key!=lastKey);if(key!=lastKey){lastKey=key;Art(await Decode(prop.Thumbnail));}
   ShowMedia(true,play,title,artist);if(trigger)AutoShow();
   B("Prev").IsEnabled=ct.IsPreviousEnabled;B("Next").IsEnabled=ct.IsNextEnabled;
   B("Toggle").IsEnabled=ct.IsPlayPauseToggleEnabled||(play?ct.IsPauseEnabled:ct.IsPlayEnabled);
   B("Switch").IsEnabled=sessions.Count>1;
   var line=session.GetTimelineProperties();
   start=line.StartTime.TotalSeconds;
   double sec=line.Position.TotalSeconds-start;
   if(play&&line.LastUpdatedTime.Year>2000)sec+=Math.Max(0,(DateTimeOffset.Now-line.LastUpdatedTime).TotalSeconds)*(status.PlaybackRate??1);
   Progress(sec,line.EndTime.TotalSeconds-start);
   Get<Grid>("Seek").Cursor=ct.IsPlaybackPositionEnabled&&duration>0?Cursors.Hand:Cursors.Arrow;
  }catch(Exception ex){lastError=ex.GetType().Name;manager=null;Empty();}
  finally{busy=false;}
 }
 static void Pick(){
  if(manual)return;
  manual=true;
  try{
   var dlg=new Microsoft.Win32.OpenFileDialog{Title="打开音乐或视频",Filter="音频和视频|*.mp3;*.wav;*.flac;*.ogg;*.m4a;*.aac;*.wma;*.opus;*.mp4;*.mkv;*.avi;*.webm;*.mov;*.m4v;*.wmv;*.flv",CheckFileExists=true};
   if(dlg.ShowDialog(win)==true){chosen=null;Process.Start(new ProcessStartInfo(dlg.FileName){UseShellExecute=true});}
  }catch(Exception e){MessageBox.Show(e.Message,"打开媒体");}finally{manual=false;ClosePanel();}
 }
 static async void Control(string name){
  if(name=="Open"||(name=="Toggle"&&current==null)){Pick();return;}
  var s=current;if(s==null||loading)return;loading=true;
  try{
   if(name=="Switch"){
    var sessions=manager.GetSessions();int at=0;
    for(int i=0;i<sessions.Count;i++)if(sessions[i].SourceAppUserModelId==s.SourceAppUserModelId)at=i;
    if(sessions.Count>0)chosen=sessions[(at+1)%sessions.Count].SourceAppUserModelId;
   }else if(name=="Next")await Run(s.TrySkipNextAsync());
   else if(name=="Prev")await Run(s.TrySkipPreviousAsync());
   else if(s.GetPlaybackInfo().Controls.IsPlayPauseToggleEnabled)await Run(s.TryTogglePlayPauseAsync());
   else if(playing)await Run(s.TryPauseAsync());else await Run(s.TryPlayAsync());
   await Task.Delay(110);await Refresh();
  }catch{}finally{loading=false;}
 }

 static Grid toast;
 static bool announcing,autoMedia,reading,suppressed,showingNotice;
 static int previousPower=-1,previousCharge=-1,serial;
 static DispatcherTimer timeout=new DispatcherTimer();
 static DateTimeOffset since=DateTimeOffset.UtcNow;

 static MenuItem notices,previews,powerAlerts,popMusic;
 static MenuItem Check(ContextMenu menu,string title,bool active,int index){
  var item=new MenuItem{Header=title,IsCheckable=true,IsChecked=active};
  item.Click+=(s,e)=>{DesktopSignals.SetIslandFlag(index,item.IsChecked);if(announcing)Dismiss();if(!popMusic.IsChecked&&autoMedia)Dismiss();NoticePrefsChanged();};menu.Items.Add(item);return item;
 }
 static void Setup(ContextMenu menu){
  toast=Get<Grid>("Notice");
  string flags=DesktopSignals.IslandFlags();
  menu.Items.Add(new Separator());
  notices=Check(menu,"新消息提醒",flags[0]=='1',0);
  previews=Check(menu,"显示发送者和消息正文",flags[1]=='1',1);
  powerAlerts=Check(menu,"充电和低电量提醒",flags[2]=='1',2);
  popMusic=Check(menu,"播放时自动展开",flags[3]=='1',3);
  var note=new MenuItem{Header="记事与闹钟"};note.Click+=(s,e)=>OpenNote("");menu.Items.Add(note);
  var demo=new MenuItem{Header="预览滚动提醒"};demo.Click+=(s,e)=>{Alert("Blue","长消息会在这里自动滚动，中文和 English notification messages 都可以完整显示。","\uE715",false,3700,true);};menu.Items.Add(demo);menu.Items.Add(new Separator());
  timeout.Tick+=(s,e)=>Dismiss();
  toast.MouseLeftButtonUp+=(s,e)=>{if(ringing)OpenNote(noteId);Dismiss();e.Handled=true;};
 }
 static void WaitForClose(int ms){
  timeout.Stop();timeout.Interval=TimeSpan.FromMilliseconds(ms);timeout.Start();
 }
 static void Dismiss(){
  timeout.Stop();serial++;announcing=false;autoMedia=false;ringing=false;showingNotice=false;
  Txt("NoticeLine").Text="";Txt("NoticeTitle").Text="";Get<Image>("NoticeIcon").Source=null;
  if(pill.IsMouseOver&&!hide)Layout(true);else ClosePanel();
 }
 static bool Allowed(){
  return !manual&&!hide&&!suppressed&&!testing&&!bench&&!ringing;
 }
 static bool ringing;
 static string noteId="";
 static void OpenNote(string id){Process.Start(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"BlueNotes.exe"),id);}
 static void Ring(){if(talking)return;
  if(testing||bench||manual||announcing||pill.ContextMenu.IsOpen)return;
  int state=0;SHQueryUserNotificationState(out state);if(state==1||state==6)return;
  string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Notes");
  if(!Directory.Exists(dir))return;
  foreach(var f in Directory.EnumerateFiles(dir,"*.xml")){
   try{
    var x=System.Xml.Linq.XElement.Load(f);DateTime t;
    if((string)x.Element("done")=="1"||!DateTime.TryParse((string)x.Element("due"),out t)||t>DateTime.Now)continue;
    string marker=f+".seen",stamp=t.Ticks.ToString();
    if(File.Exists(marker)&&File.ReadAllText(marker)==stamp)continue;
    noteId=Path.GetFileNameWithoutExtension(f);
    ringing=true;SyncDisplay();Alert("闹钟    "+t.ToString("HH:mm"),(string)x.Element("title")??"待办提醒","\uE823",false,11500,true);
    File.WriteAllText(marker,stamp);System.Media.SystemSounds.Exclamation.Play();return;
   }catch(IOException){}catch(System.Xml.XmlException){}
  }
 }
 static int Scroll(string name,string text,int available,bool repeat){
  var item=Txt(name);text=(text??"").Replace('\r',' ').Replace('\n',' ');
  if(repeat&&item.Text==text&&item.RenderTransform is TranslateTransform)return 0;
  item.Text=text;
  var transform=new TranslateTransform();item.RenderTransform=transform;
  var measure=new FormattedText(text,System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface(item.FontFamily,item.FontStyle,item.FontWeight,item.FontStretch),item.FontSize,Brushes.White);
  double overflow=Math.Ceiling(measure.WidthIncludingTrailingWhitespace)-available;
  bool slide=name=="NoticeLine";
  if(overflow<=0&&!slide){if(name=="MiniTitle")transform.X=-overflow/2;return 0;}
  double speed=repeat?1:Math.Sqrt(motion);
  double start=slide?.18/speed:0;
  double arrival=slide?start+.95/speed:0;
  double travel=overflow>0?Math.Max(1.4,(overflow+3)/43)/speed:0;
  double end=arrival+(travel>0?1.1+travel:0);
  var animation=new DoubleAnimationUsingKeyFrames{Duration=TimeSpan.FromSeconds(end+1.6)};
  if(slide){
   transform.X=available;
   animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(available,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(start))));
   animation.KeyFrames.Add(new EasingDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(arrival)),new CubicEase{EasingMode=EasingMode.EaseOut}));
  }
  if(travel>0){
   animation.KeyFrames.Add(new LinearDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(arrival+1.1))));
   animation.KeyFrames.Add(new LinearDoubleKeyFrame(-overflow-3,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(end))));
  }
  if(repeat)animation.RepeatBehavior=RepeatBehavior.Forever;
  transform.BeginAnimation(TranslateTransform.XProperty,animation);
  return (int)Math.Ceiling(1000*(end+1.6));
 }
 static void Alert(string title,string body,string glyph,bool green,int ms,bool demo=false,bool notification=false){
  if(!demo&&!notification&&(!Allowed()||(expanded&&pill.IsMouseOver&&!announcing)))return;
  if(inboxOpen){if(!ringing)return;CloseInbox();}
  serial++;announcing=true;showingNotice=notification;autoMedia=false;leave.Stop();
  ms=Math.Max(ms,Math.Max(Scroll("NoticeTitle",title,262,false),Scroll("NoticeLine",body,262,false)));Txt("Symbol").Text=glyph;
  var accent=new SolidColorBrush(green?Color.FromRgb(86,239,174):Color.FromRgb(177,187,255));
  Txt("Symbol").Foreground=accent;Get<Border>("TimerLine").Background=accent;
  Get<Image>("NoticeIcon").Source=null;
  var scale=new ScaleTransform(1,1);Get<Border>("TimerLine").RenderTransform=scale;
  scale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(ms)));
  toast.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(175)));
  Layout(true);WaitForClose(ms);
 }
 static void Power(int level,int plugged){
  int prev=previousPower,old=previousCharge;previousPower=plugged;previousCharge=level;
  if(prev<0||level<0||level>100||!powerAlerts.IsChecked)return;
  if(plugged==1&&prev==0)Alert("已连接电源","当前电量  "+level+"%","\uE945",true,2800);
  else if(plugged==0&&prev==1)Alert("正在使用电池","剩余电量  "+level+"%","\uE850",false,2400);
  else if(plugged==0&&((old>20&&level<=20)||(old>10&&level<=10)||(old>5&&level<=5)))Alert("电量较低","剩余 "+level+"%，请连接电源","\uE7BA",false,4600);
  else if(plugged==1&&old>=0&&old<100&&level==100)Alert("电池已充满","电量 100%","\uE83F",true,2500);
 }
 static void AutoShow(){if(talking)return;
  if(!Allowed()||announcing||inboxOpen||!popMusic.IsChecked||pill.IsMouseOver||win.IsVisible==false)return;
  leave.Stop();autoMedia=true;Layout(true);WaitForClose(3400);
 }


 static SolidColorBrush islandTint=new SolidColorBrush(Colors.Transparent);
 static void Init(){
  using(var stream=typeof(Island).Assembly.GetManifestResourceStream("island.xaml"))win=(Window)XamlReader.Load(stream);
  pill=Get<Grid>("Pill");small=Get<Grid>("Small");big=Get<Grid>("Big");Position();pill.Clip=clip;small.RenderTransform=mini;big.RenderTransform=panel;Paint();
  var bars=Get<StackPanel>("Bars");
  for(int i=0;i<5;i++)bars.Children.Add(new Border{Height=6,Width=3,CornerRadius=new CornerRadius(1.5),Margin=new Thickness(1.3,0,1.3,0),VerticalAlignment=VerticalAlignment.Center,Background=new SolidColorBrush(Color.FromRgb((byte)(117+i*18),(byte)(215-i*14),255))});
  pill.Children.Insert(0,new Border{Background=islandTint,IsHitTestVisible=false});
  pill.MouseEnter+=(s,e)=>Enter();
  pill.MouseLeave+=(s,e)=>{leave.Stop();leave.Start();};
  leave.Tick+=(s,e)=>{leave.Stop();if(!manual&&!announcing&&!autoMedia&&!inboxOpen&&!pill.IsMouseOver&&expanded)ClosePanel();};
  small.MouseLeftButtonUp+=(s,e)=>Enter();
  B("Fold").Click+=(s,e)=>ClosePanel();
  foreach(var name in new[]{"Open","Toggle","Next","Prev","Switch"}){var cmd=name;B(name).Click+=(s,e)=>Control(cmd);}
  var seek=Get<Grid>("Seek");
  seek.MouseLeftButtonUp+=async(s,e)=>{try{
   if(current!=null&&duration>0&&current.GetPlaybackInfo().Controls.IsPlaybackPositionEnabled){
    double pos=duration*e.GetPosition(seek).X/seek.ActualWidth;
    if(await Run(current.TryChangePlaybackPositionAsync(TimeSpan.FromSeconds(start+pos).Ticks)))Progress(pos,duration);
   }
  }catch{}};
  var menu=new ContextMenu();var open=new MenuItem{Header="打开音乐或视频"};open.Click+=(s,e)=>Pick();menu.Items.Add(open);
  Setup(menu);SpeechInit();
  if(!testing&&!bench){PanelInit(menu);InitNotices(menu);}
  AddModes(menu,"两个组件一起设置","pulse","island");
  AddModes(menu,"任务浮窗","pulse");
  AddModes(menu,"灵动岛","island");
  var state=new MenuItem{Header="灵动岛显示状态"};
  menu.Items.Add(state);
  foreach(string title in new[]{"自动","常驻显示","隐藏"}){
   int index=state.Items.Count;
   var item=new MenuItem{Header=title,IsCheckable=true};
   state.Items.Add(item);
   state.SubmenuOpened+=(s,e)=>item.IsChecked=displayMode==index;
   item.Click+=(s,e)=>File.WriteAllText(Path.Combine(directory,"island.mode"),index.ToString());
  }
  menu.Items.Add(new Separator());
  var exit=new MenuItem{Header="退出媒体岛"};exit.Click+=(s,e)=>win.Close();menu.Items.Add(exit);pill.ContextMenu=menu;
  Empty();
 }
 static void Render(Grid ui,string name,bool open){
  expanded=open;width=talking?390:open?390:hasMedia?248:176;height=talking?104:open?188:37;top=6;Paint();
  ui.Measure(new Size(410,220));ui.Arrange(new Rect(0,0,410,220));ui.UpdateLayout();
  var bmp=new RenderTargetBitmap(615,330,144,144,PixelFormats.Pbgra32);bmp.Render(ui);
  var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var output=File.Create("work\\"+name+".png"))enc.Save(output);
 }
 [STAThread]static int Main(string[] args){
  bench=args.Length>0&&args[0]=="profile";testing=args.Length>0&&args[0]=="test";
  bool created;
  using(var stop=new EventWaitHandle(false,EventResetMode.AutoReset,bench?@"Local\BlueBench":@"Local\BlueIslandStop",out created)){
   if(args.Length>0&&args[0]=="stop"){if(!created)stop.Set();return 0;}
   if(!testing&&!created)return 0;
   try{
    Timeline.DesiredFrameRateProperty.OverrideMetadata(typeof(Timeline),new FrameworkPropertyMetadata((int?)165));Init();
    if(testing){
     var pump=new DispatcherFrame();Dispatcher.CurrentDispatcher.BeginInvoke(new Action(async()=>{try{await Refresh();Stats();await Task.Delay(490);Stats();}finally{pump.Continue=false;}}));Dispatcher.PushFrame(pump);
    var ui=Get<Grid>("Canvas");win.Content=null;
     Render(ui,"island-small",false);Render(ui,"island-open",true);
     foreach(int n in new[]{8,17,40,22,4,14,28,10,22,38,19,6,10,20,12,6})DisplaySpeech(new VoiceLink.Frame{Title="DeepSeek Harness   ·   正在听写",Text="帮我整理一下今天的会议记录，列出下周要跟进的事项。",Mode=1,Level=n});
     Render(ui,"island-voice",false);
     File.WriteAllText(@"work\island-status.txt","Media manager: "+(manager!=null)+"; active="+hasMedia+"; error="+lastError);
     return manager==null?2:0;
    }
    var app=new Application();app.ShutdownMode=ShutdownMode.OnMainWindowClose;
    var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(850)};
    timer.Tick+=async(s,e)=>{
     if(stop.WaitOne(0)){timer.Stop();win.Close();return;}
     try{ticks++;Stats();if(!fullMode&&(hasMedia||expanded||ticks%2==0))await Refresh();}catch{}
    };
    var displayTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};
    displayTimer.Tick+=(s,e)=>SyncDisplay();
    win.Loaded+=async(s,e)=>{if(bench){Profile();return;} Stats();timer.Start();displayTimer.Start();await Refresh();};
    return app.Run(win);
   }catch(Exception e){if(testing||bench)File.WriteAllText(@"work\island-status.txt",e.ToString());else File.WriteAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"island-error.log"),e.GetType().Name+" "+e.Message);return 1;}
  }
 }
}







