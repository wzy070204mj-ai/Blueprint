using System;
using System.Diagnostics;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
class Wallpaper:Form {
 [DllImport("user32.dll")]static extern bool SetProcessDpiAwarenessContext(IntPtr value);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string name,string title);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string name,string title);
 [DllImport("user32.dll")]static extern IntPtr SetParent(IntPtr window,IntPtr parent);
 [DllImport("user32.dll")]static extern IntPtr GetParent(IntPtr window);
 [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr window,int index);
 [DllImport("user32.dll")]static extern int SetWindowLong(IntPtr window,int index,int style);
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int w,int h,int flags);
 [DllImport("user32.dll")]static extern IntPtr SendMessageTimeout(IntPtr hwnd,uint msg,IntPtr w,IntPtr l,uint flags,uint timeout,out IntPtr result);
 [DllImport("user32.dll")]static extern bool GetCursorPos(out Point p);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern bool IsZoomed(IntPtr h);
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr w,out Rectangle r);
 static IntPtr Z=IntPtr.Zero;
 static string root=AppDomain.CurrentDomain.BaseDirectory;
 static string path(string s){return Path.Combine(root,s);}
 static void Log(string s){File.WriteAllText(path("status.txt"),DateTime.Now.ToString("s")+" "+s);}
 static EventWaitHandle quit;
 [STAThread] static void Main(string[] args){
  SetProcessDpiAwarenessContext(new IntPtr(-4));
  bool fresh;
  using(quit=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\BlueWallpaperQuit",out fresh)){
   if(args.Length>0&&args[0]=="stop"){if(!fresh)quit.Set();return;}
   if(!fresh)return;
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   try{Application.Run(new Wallpaper());}catch(Exception ex){Log(ex.ToString());}
  }
 }
 WebView2 web=new WebView2();
 NotifyIcon tray=new NotifyIcon();
 System.Windows.Forms.Timer tick=new System.Windows.Forms.Timer();
 IntPtr host,prog,view;
 Point last=new Point(-1,-1);
 int frames=60,ticks=0;string config=Path.GetFullPath(path(@"..\Config"));int speed=100,hue=0;
 bool ready,hold,paused,auto=true,battery=true,busy;
 Rectangle bounds;
 ContextMenuStrip menu=new ContextMenuStrip();
 ToolStripMenuItem stats=new ToolStripMenuItem("正在准备黑曜流光");
 protected override bool ShowWithoutActivation{get{return true;}}
 public Wallpaper(){
  Text="Blueprint Wallpaper";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
  Bounds=new Rectangle(-3000,-3000,16,16);BackColor=Color.FromArgb(4,7,21);
  web.Dock=DockStyle.Fill;web.DefaultBackgroundColor=BackColor;Controls.Add(web);
  stats.Enabled=false;menu.Items.Add(stats);menu.Items.Add(new ToolStripSeparator());
  var fps=new ToolStripMenuItem("帧率上限");menu.Items.Add(fps);
  foreach(int rate in new int[]{30,60,120,165}){
   var item=new ToolStripMenuItem(rate+" FPS"){Checked=frames==rate};
   item.Click+=(s,e)=>{frames=rate;File.WriteAllText(Path.Combine(config,"fps"),rate.ToString());foreach(ToolStripMenuItem x in fps.DropDownItems)x.Checked=x==item;UpdateScene();};
   fps.DropDownItems.Add(item);
  }
  Toggle("暂停动画",false,v=>hold=v);Toggle("全屏应用时暂停",true,v=>File.WriteAllText(Path.Combine(config,"game"),v?"1":"0"));Toggle("电池供电时限制为 30 FPS",true,v=>File.WriteAllText(Path.Combine(config,"battery"),v?"1":"0"));
  menu.Items.Add(new ToolStripSeparator());menu.Items.Add("打开控制中心",null,(s,e)=>Process.Start(path(@"..\Blueprint.exe")));
  menu.Opening+=(s,e)=>{ReadConfig();foreach(ToolStripMenuItem x in fps.DropDownItems)x.Checked=x.Text==frames+" FPS";((ToolStripMenuItem)menu.Items[4]).Checked=auto;((ToolStripMenuItem)menu.Items[5]).Checked=battery;};
  menu.Items.Add("退出独立壁纸",null,(s,e)=>Close());
  tray.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);tray.ContextMenuStrip=menu;tray.Text="Blueprint Wallpaper";tray.Visible=true;
  FormClosed+=(s,e)=>{StopScene();tick.Stop();tray.Visible=false;tray.Dispose();web.Dispose();};
  Shown+=Init;
 }
 void Toggle(string label,bool value,Action<bool> update){
  var x=new ToolStripMenuItem(label){CheckOnClick=true,Checked=value};x.Click+=(s,e)=>{update(x.Checked);UpdateScene();};menu.Items.Add(x);
 }
 bool Attach(){
  prog=FindWindow("Progman",null);
  if(prog==Z)return false;
  host=FindWindowEx(prog,Z,"WorkerW",null);
  if(host==Z){
   IntPtr tmp;SendMessageTimeout(prog,0x052C,new IntPtr(13),new IntPtr(1),2,1200,out tmp);
   host=FindWindowEx(prog,Z,"WorkerW",null);
  }
  view=FindWindowEx(prog,Z,"SHELLDLL_DefView",null);
  if(host==Z)return false;
  SetWindowLong(Handle,-16,(GetWindowLong(Handle,-16)&0x7fffffff)|0x40000000);
  SetWindowLong(Handle,-20,GetWindowLong(Handle,-20)|0x08000080);
  SetParent(Handle,host);if(GetParent(Handle)!=host)return false;
  SizeScene();return true;
 }
 void SizeScene(){
  bounds=Screen.PrimaryScreen.Bounds;var v=SystemInformation.VirtualScreen;
  SetWindowPos(Handle,Z,bounds.Left-v.Left,bounds.Top-v.Top,bounds.Width,bounds.Height,0x70);
  web.Bounds=ClientRectangle;
 }
 async void Init(object sender,EventArgs ev){
  try{
   var options=new CoreWebView2EnvironmentOptions("--disable-features=CalculateNativeWinOcclusion --disable-backgrounding-occluded-windows --autoplay-policy=no-user-gesture-required");
   var environmentTask=CoreWebView2Environment.CreateAsync(null,path("Runtime"),options);
   for(int i=0;i<12&&!Attach();i++)await System.Threading.Tasks.Task.Delay(i<5?160:1250);if(GetParent(Handle)!=host||host==Z)throw new Exception("Desktop WorkerW unavailable");
   var env=await environmentTask;
   await web.EnsureCoreWebView2Async(env);
   var core=web.CoreWebView2;
   core.Settings.AreDefaultContextMenusEnabled=false;core.Settings.AreDevToolsEnabled=false;core.Settings.IsZoomControlEnabled=false;
   core.Settings.AreBrowserAcceleratorKeysEnabled=false;core.Settings.IsStatusBarEnabled=false;
   core.Settings.AreHostObjectsAllowed=false;
   core.NewWindowRequested+=(s,e)=>e.Handled=true;
   core.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
   core.DownloadStarting+=(s,e)=>e.Cancel=true;
   core.NavigationStarting+=(s,e)=>{if(e.Uri!="about:blank"&&e.Uri!=targetUri)e.Cancel=true;};
   core.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
   core.WebResourceRequested+=(s,e)=>{
    Uri u;if(!Uri.TryCreate(e.Request.Uri,UriKind.Absolute,out u))return;
    if(u.Scheme=="https"&&u.Host==projectHost)return;
    if(u.IsFile&&u.AbsoluteUri==targetUri)return;
    if(u.IsFile&&projectHost==""&&Path.GetDirectoryName(u.LocalPath).Equals(root.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))return;
    if(u.Scheme=="data"||u.Scheme=="blob"||u.Scheme=="about")return;
    e.Response=env.CreateWebResourceResponse(null,403,"Offline","");
   };
   await core.AddScriptToExecuteOnDocumentCreatedAsync("if(location.hostname.endsWith('.blue.invalid')){window.wallpaperRegisterAudioListener=()=>{};window.wallpaperRegisterMediaPropertiesListener=()=>{};window.wallpaperRegisterMediaPlaybackListener=()=>{};window.wallpaperRegisterMediaThumbnailListener=()=>{};window.wallpaperRegisterMediaTimelineListener=()=>{};}");
   using(var reader=new StreamReader(typeof(Wallpaper).Assembly.GetManifestResourceStream("atmosphere.js")))
    await core.AddScriptToExecuteOnDocumentCreatedAsync(reader.ReadToEnd());
   core.WebMessageReceived+=(s,e)=>{if(custom!=null)return;try{var m=e.TryGetWebMessageAsString();stats.Text=m;Log(m+" parent="+GetParent(Handle)+" size="+web.Width+"x"+web.Height);}catch{}};
   core.NavigationCompleted+=(s,e)=>{ready=e.IsSuccess;if(custom!=null&&custom.Kind!="Scene"){Log(custom.Kind+" "+(ready?"ready":e.WebErrorStatus.ToString()));stats.Text=custom.Kind+" · "+custom.Title;}UpdateScene();};
   SelectTheme();
   tick.Interval=32;tick.Tick+=Step;tick.Start();
  }catch(Exception ex){Log(ex.ToString());Close();}
 }
 string theme="",targetUri="",projectHost="";
 Project custom;
 bool engineScene;
 void StopScene(){
  if(!engineScene)return;
  engineScene=false;
  try{if(Process.GetProcessesByName("wallpaper32").Length>0||Process.GetProcessesByName("wallpaper64").Length>0)Project.Command("-control stop");}catch{}
 }
 async void StartScene(string key,Project q){
  try{
   if(!File.Exists(Project.Engine))throw new IOException("找不到 Wallpaper Engine");
   Hide();engineScene=true;
   if(Process.GetProcessesByName("wallpaper32").Length==0&&Process.GetProcessesByName("wallpaper64").Length==0){
    Project.Command("-silent");await System.Threading.Tasks.Task.Delay(3500);
   }
   if(theme!=key||!engineScene)return;
   Project.Command("-control openWallpaper -file \""+q.Source+"\" -monitor 0");
   stats.Text="Wallpaper Engine · "+q.Title;Log("Scene handed to Wallpaper Engine");
  }catch(Exception ex){Log(ex.Message);engineScene=false;File.WriteAllText(Path.Combine(config,"theme"),"index");}
 }
 int mode=-1;
 void SelectTheme(){
  string f=Path.Combine(config,"theme");
  try{
   var next=File.Exists(f)?File.ReadAllText(f).Trim():"index";
   if(next==theme)return;
   var q=Project.ById(next);
   if(q==null&&next!="rain"&&next!="snow"&&next!="orbit"&&next!="earth"&&next!="prairie"&&next!="summits")next="index";
   StopScene();mode=-1;
   theme=next;ready=false;custom=q;
   var core=web.CoreWebView2;
   if(projectHost!="")core.ClearVirtualHostNameToFolderMapping(projectHost);
   projectHost="";core.IsMuted=true;
   if(q!=null&&q.Kind=="Scene"){core.Navigate("about:blank");StartScene(next,q);return;}
   if(!Visible){Show();Attach();}
   core.Settings.IsWebMessageEnabled=q==null;
   if(q==null)targetUri=new Uri(path(theme+".html")).AbsoluteUri;
   else{
    projectHost=theme+".blue.invalid";
    string folder=Path.GetDirectoryName(q.Source);
    string relative=q.Entry.Substring(folder.TrimEnd('\\').Length+1);
    string media="https://"+projectHost+"/"+String.Join("/",Array.ConvertAll(relative.Split('\\'),Uri.EscapeDataString));
    core.SetVirtualHostNameToFolderMapping(projectHost,folder,CoreWebView2HostResourceAccessKind.DenyCors);
    if(q.Kind=="网页")targetUri=media;
    else{
     var element=q.Kind=="视频"?"<video autoplay muted loop playsinline src='"+media+"'></video>":"<img src='"+media+"'>";
     string html="<!doctype html><meta charset='utf-8'><style>body{margin:0;background:#050a1e;overflow:hidden}video,img{width:100vw;height:100vh;object-fit:cover}</style>"+element;
     File.WriteAllText(path("BluePlayer.html"),html);
     targetUri=new Uri(path("BluePlayer.html")).AbsoluteUri;
    }
   }
   core.Navigate(targetUri);
  }catch(Exception ex){Log(ex.Message);stats.Text="壁纸不可用，已恢复默认";try{File.WriteAllText(f,"index");theme="";}catch{}}
 }
 int period,festival,region;
 void ReadConfig(){
  try{
   Func<string,int,int> get=(k,d)=>File.Exists(Path.Combine(config,k))?int.Parse(File.ReadAllText(Path.Combine(config,k))):d;
   if(theme=="rain"||theme=="snow"||theme=="earth"||theme=="prairie"||theme=="summits"){
    period=get(theme+".period",0);
    festival=get(theme+".festival",0);
    region=theme=="earth"?get("earth.region",0):0;
   }
   speed=DesktopSignals.MotionSpeed("wall");hue=get("hue",0);frames=get("fps",60);battery=get("battery",1)>0;auto=get("game",1)>0;
  }catch{}
 }
 void UpdateScene(){
  ReadConfig();
  if(!ready)return;
  IntPtr h=GetForegroundWindow();Rectangle r;bool full=h!=Z&&h!=prog&&h!=host&&h!=view&&GetWindowRect(h,out r)&&r.Left<=bounds.Left&&r.Top<=bounds.Top&&r.Width>=bounds.Right&&r.Height>=bounds.Bottom;
  paused=hold||(auto&&full&&!IsZoomed(h));
  if(custom!=null){
   if(custom.Kind!="Scene"&&mode!=(paused?1:0)){
    mode=paused?1:0;
    web.CoreWebView2.ExecuteScriptAsync("document.querySelectorAll('video').forEach(v=>{v.muted=true;"+(paused?"v.pause()":"v.play().catch(()=>{})")+"});if(window.wallpaperPropertyListener?.setPaused)window.wallpaperPropertyListener.setPaused("+(paused?"true":"false")+")");
   }
   return;
  }
  var rate=battery&&SystemInformation.PowerStatus.PowerLineStatus==PowerLineStatus.Offline?30:frames;
  web.CoreWebView2.PostWebMessageAsJson("{\"pause\":"+(paused?"true":"false")+",\"fps\":"+rate+",\"speed\":"+speed+",\"hue\":"+hue+",\"period\":"+period+",\"festival\":"+festival+",\"region\":"+region+",\"weather\":"+DesktopSignals.WeatherCode()+"}");
  if(paused)stats.Text="已暂停";
 }
 async void Step(object sender,EventArgs e){
  if(quit.WaitOne(0)){Close();return;}
  if(++ticks%16==0)SelectTheme();
  if(!ready)return;
  if(ticks%16==0){
   if(bounds!=Screen.PrimaryScreen.Bounds)SizeScene();
   UpdateScene();
   if(!busy&&File.Exists(path("capture.request"))){
    busy=true;
    try{File.Delete(path("capture.request"));using(var f=File.Create(path("test.jpg")))await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg,f);}
    catch(Exception ex){Log(ex.Message);}finally{busy=false;}
   }
  }
  Point p;
  if(custom==null&&!paused&&GetCursorPos(out p)&&p!=last&&bounds.Contains(p)){
   last=p;web.CoreWebView2.PostWebMessageAsJson("{\"x\":"+(p.X-bounds.X)+",\"y\":"+(p.Y-bounds.Y)+",\"w\":"+bounds.Width+",\"h\":"+bounds.Height+"}");
  }
 }
}


