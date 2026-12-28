using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Collections.Generic;
class Target {
 delegate bool Callback(IntPtr h,IntPtr p);
 [DllImport("user32.dll")]static extern bool EnumWindows(Callback cb,IntPtr p);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsWindowEnabled(IntPtr h);
 [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,int n);
 [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr h,int n);
 [DllImport("user32.dll")]public static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr h,int n);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")]static extern int GetWindowThreadProcessId(IntPtr h,out int id);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder s,int n);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
 struct Box{public int x,y,r,b;}
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out Box r);
 public static string Title(IntPtr h){var b=new StringBuilder(512);GetWindowText(h,b,512);return b.ToString().Trim();}
 public static bool Allowed(IntPtr h){
  var b=new StringBuilder(128);GetClassName(h,b,128);
  return !Regex.IsMatch(b.ToString(),@"^(#32770|CabinetWClass|ExploreWClass|tooltips_class32)$")&&(GetWindowLong(h,-20)&128)==0&&!Regex.IsMatch(Title(h),@"(?i)^(下载|下载内容|下载管理|downloads?|打开|open|另存为|save as|选择文件夹|选择文件|select folder|DevTools)(\s*[-—|].*)?$");
 }
 public static IntPtr Find(Client c){
  var ids=new HashSet<int>();int session;using(var proc=Process.GetCurrentProcess())session=proc.SessionId;
  foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(c.PathName)))
   using(p)try{if(p.SessionId==session&&c.Matches(p.MainModule.FileName))ids.Add(p.Id);}catch{}
  IntPtr best=IntPtr.Zero;long score=0;
  EnumWindows((h,par)=>{
   int id;GetWindowThreadProcessId(h,out id);
   if(!ids.Contains(id)||!IsWindowVisible(h)||!IsWindowEnabled(h)||GetWindow(h,4)!=IntPtr.Zero||!Allowed(h))return true;
   Box r;GetWindowRect(h,out r);int w=r.r-r.x,t=r.b-r.y;
   if(!IsIconic(h)&&(w<340||t<270))return true;
   long n=1+(long)w*t+(Title(h).IndexOf(c.Name,StringComparison.OrdinalIgnoreCase)>=0?100000000:0);
   if(n>score){score=n;best=h;}return true;
  },IntPtr.Zero);
  return best;
 }
 public static void Focus(IntPtr h){if(IsIconic(h)){ShowWindowAsync(h,9);Thread.Sleep(160);}SetForegroundWindow(h);}
 public static IntPtr Open(Client c){
  var h=Find(c);
  if(h==IntPtr.Zero){
   c.Launch();
   for(int i=0;i<85;i++){if(i==32&&c.Id=="DeepSeek"&&h==IntPtr.Zero)Process.Start("explorer.exe",@"shell:AppsFolder\com.deepseek.dsh");Thread.Sleep(240);var next=Find(c);if(next!=IntPtr.Zero&&h==next)break;h=next;}
  }
  if(h!=IntPtr.Zero)Focus(h);
  return h;
 }
}

