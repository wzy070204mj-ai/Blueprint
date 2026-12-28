using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media.Imaging;
using Drawing=System.Drawing;

internal static class TrayItems {
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]
 static extern IntPtr FindWindow(string cls,string title);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]
 static extern IntPtr FindWindowEx(IntPtr parent,IntPtr prev,string cls,string title);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr handle);
 [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr handle,int cmd);
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr handle,out Drawing.Rectangle rect);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr handle);
 [StructLayout(LayoutKind.Sequential)]struct MousePoint{public int X,Y;}
 [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(MousePoint point);
 [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr handle,uint flags);
 [DllImport("user32.dll")]static extern bool SetCursorPos(int x,int y);
 [DllImport("user32.dll")]static extern bool GetCursorPos(out MousePoint point);
 [DllImport("user32.dll")]static extern void mouse_event(uint flags,uint x,uint y,uint data,IntPtr extra);
 [DllImport("user32.dll")]static extern void keybd_event(byte key,byte scan,uint flags,IntPtr extra);

 static IntPtr Overflow(){return FindWindow("TopLevelWindowForOverflowXamlIsland",null);}

 static AutomationElement FindButton(){
  var taskbar=FindWindow("Shell_TrayWnd",null);
  var bridge=FindWindowEx(taskbar,IntPtr.Zero,"Windows.UI.Composition.DesktopWindowContentBridge",null);
  var root=AutomationElement.FromHandle(bridge==IntPtr.Zero?taskbar:bridge);
  var icons=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,"SystemTrayIcon"));
  foreach(AutomationElement item in icons){
   string name=item.Current.Name;
   if(name.Contains("隐藏")||name.IndexOf("hidden",StringComparison.OrdinalIgnoreCase)>=0)return item;
  }
  return null;
 }

 internal static void Start(){
  keybd_event(0x5B,0,1,IntPtr.Zero);
  keybd_event(0x5B,0,3,IntPtr.Zero);
 }

 static bool Show(){
  if(IsWindowVisible(Overflow()))return true;
  var button=FindButton();
  if(button==null)return false;
  ((InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
  return true;
 }

 static void HideOverflow(IntPtr restoreFocus){
  try{
   var popup=Overflow();
   if(popup!=IntPtr.Zero&&IsWindowVisible(popup)){
    // Dismiss overflow island without leaving the Windows taskbar active.
    ShowWindow(popup,0);
   }
   if(restoreFocus!=IntPtr.Zero&&restoreFocus!=FindWindow("Shell_TrayWnd",null)){
    SetForegroundWindow(restoreFocus);
   }
  }catch(Exception){}
 }

 static async Task<AutomationElement[]> Read(){
  if(!Show())return new AutomationElement[0];
  for(int i=0;i<14;i++){
   await Task.Delay(35);
   var handle=Overflow();
   if(!IsWindowVisible(handle))continue;
   var root=AutomationElement.FromHandle(handle);
   var items=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.AutomationIdProperty,"NotifyItemIcon"));
   if(items.Count>0)return items.Cast<AutomationElement>().ToArray();
  }
  return new AutomationElement[0];
 }

 static BitmapSource Picture(AutomationElement item,IntPtr handle){
  var image=item.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Image));
  if(image==null)return null;
  var rect=image.Current.BoundingRectangle;
  Drawing.Rectangle popup;
  if(!GetWindowRect(handle,out popup)||rect.Width<8||rect.Width>80||rect.Height<8||rect.Height>80||
    rect.Left<popup.Left||rect.Top<popup.Top||rect.Right>popup.Width||rect.Bottom>popup.Height)return null;
  using(var bitmap=new Drawing.Bitmap((int)rect.Width,(int)rect.Height))
  using(var graphics=Drawing.Graphics.FromImage(bitmap)){
   graphics.CopyFromScreen((int)rect.X,(int)rect.Y,0,0,bitmap.Size);
   var pixels=new byte[bitmap.Width*bitmap.Height*4];
   var data=bitmap.LockBits(new Drawing.Rectangle(0,0,bitmap.Width,bitmap.Height),Drawing.Imaging.ImageLockMode.ReadOnly,Drawing.Imaging.PixelFormat.Format32bppArgb);
   try{Marshal.Copy(data.Scan0,pixels,0,pixels.Length);}finally{bitmap.UnlockBits(data);}
   var imageSource=BitmapSource.Create(bitmap.Width,bitmap.Height,96,96,System.Windows.Media.PixelFormats.Bgr32,null,pixels,bitmap.Width*4);
   imageSource.Freeze();return imageSource;
  }
 }

 // Protected system/driver tray items that MUST NEVER be closed via right-click (especially NVIDIA).
 internal static bool IsProtected(string title,string detail){
  string text=((title??"")+" "+(detail??"")).ToLowerInvariant();
  string[] blocked={
   "nvidia","geforce","nvtray","nvcontainer","nvdisplay",
   "windows 安全中心","windows security","安全删除硬件","safely remove",
   "realtek","intel","amd","radeon","dolby","nahimic",
   "蓝牙","bluetooth","onedrive","触摸键盘","touch keyboard",
   "blueprint","bluepet","bluepulse","blueisland","bluedock"
  };
  foreach(var token in blocked){
   if(text.Contains(token))return true;
  }
  return false;
 }

 internal static async Task<List<DockOrbit.Item>> Collect(){
  var result=new List<DockOrbit.Item>();
  IntPtr prevFg=GetForegroundWindow();
  bool wasVisible=IsWindowVisible(Overflow());
  try{
   var items=await Read();
   var handle=Overflow();
   if(items.Length==0||!IsWindowVisible(handle))return result;
   foreach(var item in items){
    string name=item.Current.Name;
    if(String.IsNullOrWhiteSpace(name))continue;
    var caption=name.Split('\r','\n')[0].Trim();
    var title=caption.Split('：',':','，','、','·','|')[0].Trim();
    if(title.StartsWith("NVIDIA GeForce",StringComparison.OrdinalIgnoreCase))title="NVIDIA GPU";
    if(title.StartsWith("Windows 安全中心"))title="Windows 安全中心";
    if(title.Length==0)title="托盘图标";
    BitmapSource art=null;
    try{art=Picture(item,handle);}catch(Exception){}
    var id=item.GetRuntimeId();
    bool locked=IsProtected(title,caption);
    result.Add(new DockOrbit.Item{
     Title=title,
     Detail=caption,
     Icon=art,
     Subtitle=locked?"受保护 · 不可关闭":"系统托盘",
     Open=()=>Invoke(id,name),
     NativeMenu=locked?(Action)null:()=>CloseIfAllowed(id,name,title,caption)
    });
   }
  }catch(Exception){}
  finally{
   if(!wasVisible)HideOverflow(prevFg);
  }
  return result;
 }

 static bool IsExitMenuLabel(string raw){
  if(string.IsNullOrWhiteSpace(raw))return false;
  string s=Regex.Replace(raw.Split('\t')[0].Replace("&",""),@"\s*[(（][A-Za-z][)）]$","").Trim();
  // Explicitly reject account logout or feature toggles.
  if(Regex.IsMatch(s,@"(登录|账号|帐号|注销|切换|通知|提醒|声音|音效|自启|开机|加速|代理|休眠|同步|录制|悬浮|隐藏|窗口|最小化|全屏|sign\s*out|log\s*out|logout|notify|sound|startup|proxy|sync)",RegexOptions.IgnoreCase))return false;
  return Regex.IsMatch(s,@"^(退出|彻底退出|安全退出|关闭程序|关闭应用|关闭|结束|exit|quit|close)([\s·\-:]*.{0,20})?$",RegexOptions.IgnoreCase);
 }

 static void ScanMenuContainer(AutomationElement container,ref int sawItems,ref AutomationElement exitItem){
  if(container==null||exitItem!=null)return;
  try{
   if(container.Current.IsOffscreen)return;
   var cond=new OrCondition(
    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.MenuItem),
    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button));
   var items=container.FindAll(TreeScope.Descendants,cond);
   foreach(AutomationElement mi in items){
    try{
     if(!mi.Current.IsEnabled||mi.Current.IsOffscreen)continue;
     string label=mi.Current.Name;
     if(string.IsNullOrWhiteSpace(label))continue;
     sawItems++;
     if(IsExitMenuLabel(label)){exitItem=mi;return;}
    }catch{}
   }
  }catch{}
 }

 // Only close a tray app if its own native tray context menu exposes an enabled Exit/Quit/Close item.
 // Never force-kill, never close protected apps (especially NVIDIA).
 static async void CloseIfAllowed(int[] id,string name,string title,string detail){
  if(IsProtected(title,detail))return;
  IntPtr prevFg=GetForegroundWindow();
  IntPtr taskbar=FindWindow("Shell_TrayWnd",null);
  MousePoint prevCursor;
  bool hadCursor=GetCursorPos(out prevCursor);
  bool leaveMenuOpen=false;
  try{
   await Task.Delay(210);
   var entries=await Read();
   var match=entries.FirstOrDefault(e=>e.GetRuntimeId().SequenceEqual(id)&&e.Current.Name==name);
   if(match==null){
    var same=entries.Where(e=>e.Current.Name==name).ToArray();
    if(same.Length!=1){HideOverflow(prevFg);return;}
    match=same[0];
   }
   var popup=Overflow();
   var rect=match.Current.BoundingRectangle;
   if(!IsWindowVisible(popup)||rect.IsEmpty||match.Current.IsOffscreen||!match.Current.IsEnabled){HideOverflow(prevFg);return;}
   var point=new MousePoint{X=(int)(rect.X+rect.Width*.5),Y=(int)(rect.Y+rect.Height*.5)};
   if(GetAncestor(WindowFromPoint(point),2)!=popup){HideOverflow(prevFg);return;}
   var hit=entries.Where(e=>e.Current.BoundingRectangle.Contains(point.X,point.Y)).ToArray();
   if(hit.Length!=1||!hit[0].GetRuntimeId().SequenceEqual(match.GetRuntimeId())){HideOverflow(prevFg);return;}
   if(!SetCursorPos(point.X,point.Y)){HideOverflow(prevFg);return;}
   MousePoint actual;
   if(!GetCursorPos(out actual)||actual.X!=point.X||actual.Y!=point.Y||GetAncestor(WindowFromPoint(actual),2)!=popup){HideOverflow(prevFg);return;}
   mouse_event(0x08,0,0,0,IntPtr.Zero);
   mouse_event(0x10,0,0,0,IntPtr.Zero);

   AutomationElement exitItem=null;
   int sawItems=0;
   bool sawCustomMenuWin=false;
   for(int i=0;i<14;i++){
    await Task.Delay(55);
    // 1. Standard Win32 popup menu (#32768)
    IntPtr win32Menu=FindWindow("#32768",null);
    if(win32Menu!=IntPtr.Zero&&IsWindowVisible(win32Menu)){
     try{ScanMenuContainer(AutomationElement.FromHandle(win32Menu),ref sawItems,ref exitItem);}catch{}
    }
    // 2. Top-level UIA Menu controls
    if(exitItem==null){
     var menus=AutomationElement.RootElement.FindAll(TreeScope.Children,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Menu));
     foreach(AutomationElement menu in menus){
      ScanMenuContainer(menu,ref sawItems,ref exitItem);
      if(exitItem!=null)break;
     }
    }
    // 3. Newly focused custom popup menu window (Electron / Qt / Chromium / WeChat / Steam)
    if(exitItem==null){
     IntPtr fg=GetForegroundWindow();
     if(fg!=IntPtr.Zero&&fg!=popup&&fg!=taskbar&&fg!=prevFg&&IsWindowVisible(fg)){
      sawCustomMenuWin=true;
      try{ScanMenuContainer(AutomationElement.FromHandle(fg),ref sawItems,ref exitItem);}catch{}
     }
    }
    if(exitItem!=null||sawItems>0)break;
   }

   if(exitItem!=null){
    bool clicked=false;
    object pat;
    if(exitItem.TryGetCurrentPattern(InvokePattern.Pattern,out pat)){
     try{((InvokePattern)pat).Invoke();clicked=true;}catch{}
    }
    if(!clicked){
     var er=exitItem.Current.BoundingRectangle;
     if(!er.IsEmpty&&er.Width>2&&er.Height>2){
      SetCursorPos((int)(er.X+er.Width*.5),(int)(er.Y+er.Height*.5));
      await Task.Delay(35);
      mouse_event(0x02,0,0,0,IntPtr.Zero);
      mouse_event(0x04,0,0,0,IntPtr.Zero);
     }
    }
   }else if(sawItems>0){
    // Menu was readable and has NO exit/close option -> dismiss without closing the app.
    keybd_event(0x1B,0,0,IntPtr.Zero);
    keybd_event(0x1B,0,2,IntPtr.Zero);
   }else if(sawCustomMenuWin){
    // Owner-drawn menu with inaccessible UIA tree: leave native menu open for the user instead of swallowing it.
    leaveMenuOpen=true;
   }
  }catch(Exception){}
  if(!leaveMenuOpen){
   if(hadCursor)SetCursorPos(prevCursor.X,prevCursor.Y);
   await Task.Delay(80);
   HideOverflow(prevFg);
  }
 }

 static async void Invoke(int[] id,string name){
  IntPtr prevFg=GetForegroundWindow();
  try{
   var entries=await Read();
   var match=entries.FirstOrDefault(e=>e.GetRuntimeId().SequenceEqual(id))
    ??entries.FirstOrDefault(e=>e.Current.Name==name);
   if(match!=null)((InvokePattern)match.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
  }catch(Exception){}
  await Task.Delay(90);
  HideOverflow(prevFg);
 }
}
