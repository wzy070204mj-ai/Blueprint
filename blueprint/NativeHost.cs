using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Text;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Collections.Generic;
class NativeHost:Form {
 [StructLayout(LayoutKind.Sequential)]struct R {public int l,t,r,b;}
 [StructLayout(LayoutKind.Sequential)]struct Place{public int len,flags,show;public Point min,max;public R normal;}
 delegate bool EnumProc(IntPtr h,IntPtr p);
 [DllImport("user32.dll")]static extern bool EnumWindows(EnumProc callback,IntPtr p);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint id);
 [DllImport("user32.dll")]static extern bool IsWindow(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsWindowEnabled(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsHungAppWindow(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsZoomed(IntPtr h);
 [DllImport("user32.dll")]static extern IntPtr GetParent(IntPtr h);
 [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,int op);
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out R rect);
 [DllImport("user32.dll")]static extern bool GetWindowPlacement(IntPtr h,ref Place pl);
 [DllImport("user32.dll")]static extern bool SetWindowPlacement(IntPtr h,ref Place pl);
 [DllImport("user32.dll",SetLastError=true)]static extern IntPtr SetParent(IntPtr h,IntPtr parent);
 [DllImport("user32.dll",SetLastError=true)]static extern int SetWindowLong(IntPtr h,int index,int value);
 [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr h,int index);
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int width,int height,uint flags);
 [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr h,int cmd);
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")]static extern bool SetProcessDpiAwarenessContext(IntPtr flag);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder s,int length);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr h);
 [DllImport("user32.dll")]static extern bool ReleaseCapture();
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
 [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr h,int a,ref int v,int len);
 static IntPtr Z=IntPtr.Zero;
 static readonly string root=AppDomain.CurrentDomain.BaseDirectory;
 static readonly Color bg=Color.FromArgb(17,29,50),accent=Color.FromArgb(151,216,255);
 Client model;
 System.Windows.Forms.Timer tick=new System.Windows.Forms.Timer{Interval=250};
 Panel surface=new Panel{BackColor=Color.FromArgb(11,18,31)},top=new Panel();
 Label info=new Label{ForeColor=Color.LightSteelBlue,TextAlign=ContentAlignment.MiddleCenter,Dock=DockStyle.Fill};
 Label label=new Label{TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
 Button release;
 IntPtr child,watch;
 uint pid;
 Place previous;
 int wasStyle,wasEx,stable,bad;
 bool launched,done,standalone,closed,copy;
 Stopwatch elapsed=Stopwatch.StartNew();
 EventWaitHandle raise,pasted;
 double dpi;
 int D(int px){return (int)Math.Round(px*dpi);}
 void Log(string message){
  try{File.WriteAllText(Path.Combine(root,"Native-"+model.Id+".log"),DateTime.Now.ToString("s")+" "+message);}catch{}
 }
 static bool Same(IntPtr h,uint id){uint current;return h!=Z&&IsWindow(h)&&GetWindowThreadProcessId(h,out current)!=0&&current==id;}
 static string Class(IntPtr h){var b=new StringBuilder(256);GetClassName(h,b,256);return b.ToString();}
 IntPtr FindClient(){
  var ids=new HashSet<uint>();
  foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(model.PathName))){
   using(p)try{if(p.SessionId==Process.GetCurrentProcess().SessionId&&model.Matches(p.MainModule.FileName))ids.Add((uint)p.Id);}catch{}
  }
  if(ids.Count==0)return Z;
  IntPtr best=Z;long score=0;
  EnumWindows((h,param)=>{
   uint id;GetWindowThreadProcessId(h,out id);
   if(!ids.Contains(id)||!IsWindowVisible(h)||GetWindow(h,4)!=Z||(GetWindowLong(h,-16)&0x40000000)!=0||!Target.Allowed(h))return true;
   R rect;GetWindowRect(h,out rect);
   if(IsIconic(h)){var placement=new Place{len=Marshal.SizeOf(typeof(Place))};GetWindowPlacement(h,ref placement);rect=placement.normal;}
   int width=rect.r-rect.l,height=rect.b-rect.t;
   if(width<340||height<270||!IsWindowEnabled(h))return true;
   long area=(long)width*height;
   if(h==GetForegroundWindow())area+=100000000;
   if(area>score){best=h;score=area;}
   return true;
  },Z);
  return best;
 }
 Button Btn(string text,int width,Action run){
  var b=new Button{Text=text,Width=D(width),Height=D(32),ForeColor=Color.FromArgb(226,237,255),BackColor=Color.FromArgb(36,55,81),FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,TabStop=false};
  b.FlatAppearance.BorderSize=0;b.Click+=(s,e)=>run();top.Controls.Add(b);return b;
 }
 public NativeHost(Client client,bool copied,EventWaitHandle show,EventWaitHandle paste){
  model=client;copy=copied;raise=show;pasted=paste;
  AutoScaleMode=AutoScaleMode.None;Text="Blueprint Chat · "+model.Name;
  BackColor=bg;ForeColor=Color.White;Font=new Font("Microsoft YaHei UI",9.3f);
  FormBorderStyle=FormBorderStyle.Sizable;StartPosition=FormStartPosition.Manual;
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  var screen=Screen.PrimaryScreen.WorkingArea;
  using(var g=Graphics.FromHwnd(Z))dpi=g.DpiX/96.0;
  var dock=Application.OpenForms.Count;
  int width=Math.Min(D(1150),screen.Width-D(24)),height=Math.Min(D(745),screen.Height-D(145));
  Bounds=new Rectangle(screen.Left+(screen.Width-width)/2,screen.Top+Math.Max(D(12),screen.Height-height-D(228)),width,height);
  MinimumSize=new Size(Math.Min(width,D(760)),Math.Min(height,D(480)));
  Padding=new Padding(D(4),0,D(4),D(4));
  surface.Dock=DockStyle.Fill;surface.Controls.Add(info);Controls.Add(surface);
  top.Dock=DockStyle.Top;top.Height=D(47);Controls.Add(top);top.BringToFront();
  label.ForeColor=accent;label.Font=new Font(Font,FontStyle.Bold);top.Controls.Add(label);
  var hide=Btn("收起",64,()=>WindowState=FormWindowState.Minimized);
  release=Btn("移出窗口",96,()=>{standalone=true;Close();});release.Enabled=false;
  var close=Btn("关闭面板",94,()=>Close());
  Action place=()=>{
   int right=top.ClientSize.Width-D(6);
   foreach(var btn in new[]{close,hide,release}){right-=btn.Width;btn.Location=new Point(right,D(7));right-=D(7);}
   label.Bounds=new Rectangle(D(10),0,Math.Max(5,right-D(15)),top.Height);
  };
  top.Resize+=(s,e)=>place();place();
  label.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left){ReleaseCapture();SendMessage(Handle,0xA1,new IntPtr(2),Z);}};
  surface.Resize+=(s,e)=>Fit();
  Shown+=(s,e)=>{
   int flag=1;DwmSetWindowAttribute(Handle,20,ref flag,4);
   info.Text="正在连接 "+model.Name+" 的本机窗口…";Caption();tick.Tick+=Poll;tick.Start();
  };
  FormClosing+=(s,e)=>{
   if(!Restore()){e.Cancel=true;Status("当前客户端仍在响应，请稍后再移出。");return;}
   closed=true;tick.Stop();
  };
 }
 void Caption(){
  label.Text="✦   Blueprint Chat     /     "+model.Name+(copy?"     ·     已复制，在目标会话按 Ctrl + V":"     ·     本机客户端");
 }
 void Status(string text){info.Text=text;info.Visible=true;info.BringToFront();}
 void Fit(){
  if(!done||child==Z||!Same(child,pid)||GetParent(child)!=surface.Handle||WindowState==FormWindowState.Minimized||surface.ClientSize.Width<100)return;
  SetWindowPos(child,Z,0,0,surface.ClientSize.Width,surface.ClientSize.Height,0x14);
 }
 void Wake(bool draft){
  copy=draft;Caption();if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
  Show();Activate();SetForegroundWindow(Handle);Fit();
 }
 bool Restore(){
  if(child==Z)return true;
  if(!Same(child,pid)){child=Z;return true;}
  if(IsHungAppWindow(child))return false;
  if(GetParent(child)==surface.Handle){
   SetParent(child,Z);if(GetParent(child)==surface.Handle)return false;
  }
  SetWindowLong(child,-16,wasStyle&~0x21000000);SetWindowLong(child,-20,wasEx);
  SetWindowPos(child,Z,0,0,0,0,0x37);
  if(standalone&&previous.show==2)previous.show=1;
  SetWindowPlacement(child,ref previous);
  if(standalone){ShowWindow(child,previous.show==3?3:1);SetForegroundWindow(child);}
  Log("Released "+Class(child)+" parent="+GetParent(child)+" restored="+(GetParent(child)==Z));
  child=Z;return true;
 }
 void Attach(IntPtr h){
  uint id;GetWindowThreadProcessId(h,out id);
  if(!Same(h,id)||IsHungAppWindow(h))return;
  previous=new Place{len=Marshal.SizeOf(typeof(Place))};if(!GetWindowPlacement(h,ref previous))return;
  if(IsIconic(h)||IsZoomed(h))ShowWindow(h,9);
  if(!Same(h,id)||GetParent(h)!=Z)return;
  wasStyle=GetWindowLong(h,-16);wasEx=GetWindowLong(h,-20);
  child=h;pid=id;
  int embedded=(wasStyle&~unchecked((int)0x80CF0000))|0x40000000|0x02000000;
  SetWindowLong(h,-16,embedded);SetWindowLong(h,-20,wasEx&~0x40008);
  SetParent(h,surface.Handle);
  if(GetParent(h)!=surface.Handle){
   int err=Marshal.GetLastWin32Error();standalone=true;Restore();Fail("客户端拒绝嵌入，已保留原生独立窗口。",err);return;
  }
  done=true;info.Visible=false;release.Enabled=true;
  SetWindowPos(h,Z,0,0,surface.ClientSize.Width,surface.ClientSize.Height,0x70);
  Wake(copy);
  Log("Attached "+Class(h)+" pid="+id+" parent="+GetParent(h)+" expected="+surface.Handle+" visible="+IsWindowVisible(h)+" size="+surface.Width+"x"+surface.Height+" dpi="+GetDpiForWindow(h));
 }
 void Fail(string text,int code){
  done=true;Status(text);Log("Not embedded "+code);release.Enabled=false;
 }
 void Poll(object sender,EventArgs e){
  if(closed)return;
  try{
   if(pasted.WaitOne(0))Wake(true);else if(raise.WaitOne(0))Wake(false);
   if(done){
    if(child==Z)return;
    if(!Same(child,pid)){child=Z;Close();return;}
    if(GetParent(child)!=surface.Handle){standalone=true;Restore();Close();return;}
    if(WindowState==FormWindowState.Minimized)return;
    if(IsIconic(child)){ShowWindow(child,9);WindowState=FormWindowState.Minimized;return;}
    if(!IsWindowVisible(child)){Close();return;}
    R r;GetWindowRect(child,out r);
    if(Math.Abs(r.r-r.l-surface.Width)>10||Math.Abs(r.b-r.t-surface.Height)>10){
     if(bad++<6)Fit();
     else if(bad==10){standalone=true;Restore();Fail("客户端需要独立窗口，已还原。",2);}
    }else bad=0;
    return;
   }
   var h=FindClient();
   if(h!=Z){
    if(h==watch)stable++;else{watch=h;stable=0;}
    if(stable>=(launched?5:1)){Attach(h);if(done)return;}
   }else if(!launched){
    model.Launch();launched=true;elapsed.Restart();
   }
   if(elapsed.Elapsed.TotalSeconds>28)Fail("未能接入主窗口，请使用已启动的本机客户端。",1);
  }catch(Exception ex){if(child!=Z)Restore();Fail("连接失败："+ex.Message,3);}
 }
 [STAThread]static void Main(string[] args){
  SetProcessDpiAwarenessContext(new IntPtr(-4));Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  var all=Client.Available();string name=args.Length==0?"":args[0];var selected=all.FirstOrDefault(x=>x.Id==name)??(name==""?all.FirstOrDefault(x=>x.Id=="DeepSeek")??all.FirstOrDefault():null);
  if(selected==null){MessageBox.Show("未检测到本机客户端。","Blueprint Chat");return;}
  bool primary;string key="Local\\BlueNative_"+selected.Id;
  using(var gate=new Mutex(true,key,out primary))
  using(var evt=new EventWaitHandle(false,EventResetMode.AutoReset,key+"_show"))
  using(var draft=new EventWaitHandle(false,EventResetMode.AutoReset,key+"_draft")){
   bool copy=args.Length>1&&args[1]=="copied";
   if(!primary){(copy?draft:evt).Set();return;}
   var host=new NativeHost(selected,copy,evt,draft);
   Application.Run(host);
  }
 }
}


