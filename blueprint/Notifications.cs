using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Security.Cryptography;
using System.Xml.Linq;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

partial class Island {
 sealed class Notice {
  public string Id,Title,Body,AppId;
  public DateTime Time;
  public bool Unread;
 }
 static readonly List<Notice> records=new List<Notice>();
 static readonly Queue<Notice> pending=new Queue<Notice>();
 static readonly string historyPath=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"IslandHistory.bin");
 static Grid inbox;
 static bool inboxOpen;
 static double badgeScale,badgeVelocity;
 static readonly ScaleTransform badgeTransform=new ScaleTransform();
 static readonly ScaleTransform inboxTransform=new ScaleTransform();
 static bool badgeEnabled=true,showCount=true;
 static int noticeSeconds=4,retention=7;
 static int maxRecords=80;
 static StackPanel messages;
 static Button badge;
 static Border badgeCircle;
 static TextBlock badgeLabel;
 static DispatcherTimer inboxLeave;
 static bool noticeVisible;
 static int shownUnread=-1;
 static bool initialPoll=true;
 static DateTime lastSaved;
 static long clearedUntil;
 static MenuItem clearMenu,soundMenu;
 static DispatcherTimer toastGuard;
 [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
 static extern IntPtr FindWindowExW(IntPtr parent,IntPtr after,string cls,string title);
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern bool IsWindowVisible(IntPtr h);
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern bool ShowWindow(IntPtr h,int cmd);
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern bool SetForegroundWindow(IntPtr h);
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern bool IsIconic(IntPtr h);
 static bool FocusRunningApp(string title,string appId){
  string t=(title??"").Trim();
  string exeHint="";
  if(!string.IsNullOrWhiteSpace(appId)){
   int bang=appId.IndexOf('!');
   string left=bang>0?appId.Substring(0,bang):appId;
   if(left.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))exeHint=Path.GetFileNameWithoutExtension(left);
  }
  foreach(var p in Process.GetProcesses()){
   try{
    IntPtr h=p.MainWindowHandle;
    if(h==IntPtr.Zero||!IsWindowVisible(h))continue;
    string pname=p.ProcessName??"";
    string wtitle=p.MainWindowTitle??"";
    string desc="";
    try{desc=p.MainModule.FileVersionInfo.FileDescription??"";}catch{}
    bool hit=(!string.IsNullOrEmpty(exeHint)&&pname.Equals(exeHint,StringComparison.OrdinalIgnoreCase))
     ||(!string.IsNullOrEmpty(t)&&(pname.Equals(t,StringComparison.OrdinalIgnoreCase)
      ||desc.IndexOf(t,StringComparison.OrdinalIgnoreCase)>=0
      ||wtitle.IndexOf(t,StringComparison.OrdinalIgnoreCase)>=0));
    if(hit){
     if(IsIconic(h))ShowWindow(h,9);
     else ShowWindow(h,5);
     SetForegroundWindow(h);
     return true;
    }
   }catch{}
   finally{p.Dispose();}
  }
  return false;
 }
 static void OpenNoticeSource(Notice n){
  CloseInbox();
  if(n==null)return;
  try{
   if(FocusRunningApp(n.Title,n.AppId))return;
   if(!string.IsNullOrWhiteSpace(n.AppId)){
    if(File.Exists(n.AppId)){Process.Start(new ProcessStartInfo(n.AppId){UseShellExecute=true});return;}
    if(n.AppId.Contains("!")||n.AppId.Contains("_")){
     Process.Start(new ProcessStartInfo("explorer.exe","shell:AppsFolder\\"+n.AppId){UseShellExecute=false});return;
    }
   }
   string name=(n.Title??"").Trim();
   if(!string.IsNullOrEmpty(name)){
    string[] dirs={
     Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
     Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
     Environment.GetFolderPath(Environment.SpecialFolder.Programs),
     Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)
    };
    foreach(var d in dirs){
     if(string.IsNullOrEmpty(d)||!Directory.Exists(d))continue;
     string direct=Path.Combine(d,name+".lnk");
     if(File.Exists(direct)){Process.Start(new ProcessStartInfo(direct){UseShellExecute=true});return;}
    }
    foreach(var d in new[]{dirs[2],dirs[3]}){
     if(string.IsNullOrEmpty(d)||!Directory.Exists(d))continue;
     var hit=Directory.EnumerateFiles(d,name+".lnk",SearchOption.AllDirectories).FirstOrDefault();
     if(hit!=null){Process.Start(new ProcessStartInfo(hit){UseShellExecute=true});return;}
    }
   }
   if((n.Title??"").Contains("安全中心")||(n.Title??"").IndexOf("Security",StringComparison.OrdinalIgnoreCase)>=0){
    Process.Start(new ProcessStartInfo("windowsdefender:"){UseShellExecute=true});return;
   }
   Process.Start(new ProcessStartInfo("ms-settings:notifications"){UseShellExecute=true});
  }catch{}
 }
 static void SuppressWindowsToast(){
  if(notices==null||!notices.IsChecked)return;
  try{
   foreach(var title in new[]{"新通知","New notification"}){
    IntPtr h=IntPtr.Zero;
    while((h=FindWindowExW(IntPtr.Zero,h,"Windows.UI.Core.CoreWindow",title))!=IntPtr.Zero){
     if(!IsWindowVisible(h))continue;
     int pid;GetWindowThreadProcessId(h,out pid);
     try{
      using(var p=Process.GetProcessById(pid)){
       if(p.ProcessName.Equals("ShellExperienceHost",StringComparison.OrdinalIgnoreCase)){
        ShowWindow(h,0);
       }
      }
     }catch{}
    }
   }
  }catch{}
 }
 static void ClearHistory(){
  try{
   File.WriteAllText(DesktopSignals.PathFor("island.cleared"),DateTime.UtcNow.Ticks.ToString());
   ApplyClear();
  }catch(IOException){clearMenu.Header="清除失败，请重试";}
   catch(UnauthorizedAccessException){clearMenu.Header="清除失败，请重试";}
 }
 static void ApplyClear(){
  long cutoff=DesktopSignals.ClearTime();
  if(cutoff<=clearedUntil)return;
  clearedUntil=cutoff;
  records.RemoveAll(n=>n.Time.Ticks<=cutoff);
  var newer=pending.Where(n=>n.Time.Ticks>cutoff).ToArray();
  pending.Clear();
  foreach(var item in newer)pending.Enqueue(item);
  if(showingNotice)Dismiss();
  SaveHistory();
  UpdateInbox();
  PaintBadge();
 }
 static void SyncNoticeOptions(){
  ApplyClear();
  var flags=DesktopSignals.IslandFlags();
  bool changed=notices.IsChecked!=(flags[0]=='1')||previews.IsChecked!=(flags[1]=='1');
  notices.IsChecked=flags[0]=='1';previews.IsChecked=flags[1]=='1';
  powerAlerts.IsChecked=flags[2]=='1';popMusic.IsChecked=flags[3]=='1';
  bool count=DesktopSignals.Enabled("island.count");
  if(showCount!=count){showCount=count;shownUnread=-1;}
  badgeEnabled=DesktopSignals.Enabled("island.badge");
  noticeSeconds=DesktopSignals.Number("island.seconds",4,2,15);
  int days=DesktopSignals.Number("island.days",7,1,30);
  int limit=DesktopSignals.Number("island.limit",80,10,200);
  if(days!=retention||limit!=maxRecords){
   retention=days;maxRecords=limit;
   TrimHistory();UpdateInbox();
  }
  if(changed)NoticePrefsChanged();
  PaintBadge();
 }
 static void TrimHistory(){
  int removed=records.RemoveAll(n=>n.Time<DateTime.UtcNow.AddDays(-retention));
  if(records.Count>maxRecords){records.RemoveRange(maxRecords,records.Count-maxRecords);removed++;}
  if(removed>0)SaveHistory();
 }
 static void NoticePrefsChanged(){
  if(badge==null)return;
  if(!notices.IsChecked){pending.Clear();CloseInbox();initialPoll=true;since=DateTimeOffset.UtcNow;}
  if(!previews.IsChecked&&records.Any(n=>n.Body!="收到一条通知")){
   foreach(var item in records)item.Body="收到一条通知";
   SaveHistory();
  }
  UpdateInbox();PaintBadge();
 }
 static void InitNotices(ContextMenu menu){
  retention=DesktopSignals.Number("island.days",7,1,30);
  maxRecords=DesktopSignals.Number("island.limit",80,10,200);
  LoadHistory();
  TrimHistory();
  if(!previews.IsChecked)foreach(var n in records)n.Body="收到一条通知";
  badge=ActionButton("",ToggleInbox,37);
  badge.Height=37;
  badge.Margin=new Thickness(0);
  badge.Background=Brushes.Transparent;
  badge.HorizontalAlignment=HorizontalAlignment.Left;
  badge.VerticalAlignment=VerticalAlignment.Top;
  badgeLabel=Label("",12,Ink);
  badgeLabel.HorizontalAlignment=HorizontalAlignment.Center;
  badgeLabel.FontWeight=FontWeights.SemiBold;
  badgeCircle=new Border{Background=Tint("#FB06070C")};
  badgeCircle.Child=new Grid{Children={new Border{Background=islandTint,IsHitTestVisible=false},badgeLabel}};
  badge.Content=badgeCircle;
  badge.RenderTransform=badgeTransform;
  badge.RenderTransformOrigin=new Point(0,.5);
  badge.Visibility=Visibility.Collapsed;
  badge.ToolTip="通知历史";
  Get<Grid>("Canvas").Children.Add(badge);
  inbox=new Grid{Width=352,Height=318,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,24,0,0),
   RenderTransformOrigin=new Point(.5,0),RenderTransform=inboxTransform,Visibility=Visibility.Collapsed};
  inbox.RowDefinitions.Add(new RowDefinition{Height=new GridLength(40)});
  inbox.RowDefinitions.Add(new RowDefinition());
  var close=ActionButton("\uE70E",CloseInbox,30,true);Right(close);
  close.ToolTip="收起";
  var heading=Label("通知历史",17);heading.FontWeight=FontWeights.SemiBold;
  var settingsButton=ActionButton("\uE713",()=>{CloseInbox();Process.Start(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Blueprint.exe"),"notices");},30,true);
  settingsButton.ToolTip="灵动岛通知设置";Right(settingsButton);
  inbox.Children.Add(new DockPanel{Children={close,settingsButton,heading}});
  messages=new StackPanel();
  var scroll=new ScrollViewer{Content=messages,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
  Grid.SetRow(scroll,1);
  inbox.Children.Add(scroll);
  pill.Children.Add(inbox);
  inboxLeave=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(520)};
  inboxLeave.Tick+=(s,e)=>{inboxLeave.Stop();if(!pill.IsMouseOver&&!badge.IsMouseOver&&!pill.ContextMenu.IsOpen)CloseInbox();};
  pill.MouseLeave+=(s,e)=>{if(inboxOpen)inboxLeave.Start();};
  pill.MouseEnter+=(s,e)=>inboxLeave.Stop();
  badge.MouseLeave+=(s,e)=>{if(inboxOpen)inboxLeave.Start();};
  win.Closed+=(s,e)=>{inboxLeave.Stop();if(toastGuard!=null)toastGuard.Stop();};
  toastGuard=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(120)};
  toastGuard.Tick+=(s,e)=>SuppressWindowsToast();
  toastGuard.Start();
  win.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape&&inboxOpen)CloseInbox();};
  var open=new MenuItem{Header="通知历史"};
  open.Click+=(s,e)=>ShowInbox();
  menu.Items.Insert(0,open);
  var settings=new MenuItem{Header="Windows 通知设置"};
  settings.Click+=(s,e)=>Process.Start("ms-settings:notifications");
  menu.Items.Insert(1,settings);
  var options=new MenuItem{Header="通知与历史"};
  var configure=new MenuItem{Header="通知设置"};
  configure.Click+=(s,e)=>Process.Start(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Blueprint.exe"),"notices");
  options.Items.Add(configure);
  soundMenu=new MenuItem{Header="消息音效",IsCheckable=true};
  soundMenu.Click+=(s,e)=>{
   string path=DesktopSignals.PathFor("island.sound.off");
   if(soundMenu.IsChecked)File.Delete(path);else File.WriteAllText(path,"1");
  };
  options.Items.Add(soundMenu);
  var play=new MenuItem{Header="试听音效"};
  play.Click+=(s,e)=>DesktopSignals.PlayNotice();
  options.Items.Add(play);
  clearMenu=new MenuItem{Header="一键清除历史消息"};
  clearMenu.Click+=(s,e)=>ClearHistory();
  options.Items.Add(clearMenu);
  options.SubmenuOpened+=(s,e)=>{
   soundMenu.IsChecked=DesktopSignals.Enabled("island.sound");
   clearMenu.Visibility=DesktopSignals.Enabled("island.quickclear")?Visibility.Visible:Visibility.Collapsed;
   clearMenu.IsEnabled=records.Count>0;
  };
  menu.Items.Insert(1,options);
  badge.ContextMenu=menu;
  SyncNoticeOptions();
 }
 static void PaintInbox(){
  if(inbox==null)return;
  inbox.Visibility=inboxOpen?Visibility.Visible:Visibility.Collapsed;
  if(!inboxOpen)return;
  var amount=Smooth(60,320,height);
  inboxTransform.ScaleX=inboxTransform.ScaleY=.90+.10*amount;
  inbox.Opacity=amount;
  inbox.IsHitTestVisible=amount>.64;
  big.Opacity=small.Opacity=0;
  big.IsHitTestVisible=small.IsHitTestVisible=false;
 }
 static void PaintBadge(){
  if(badge==null)return;
  bool show=badgeEnabled&&records.Count>0&&notices.IsChecked&&!announcing&&!talking&&!ringing&&pending.Count==0;
  if(show!=noticeVisible){
   noticeVisible=show;
   if(!animating)Layout(expanded);
  }
  badge.Visibility=show||badgeScale>.02?Visibility.Visible:Visibility.Collapsed;
  badge.IsHitTestVisible=show;
  badgeTransform.ScaleX=badgeTransform.ScaleY=Math.Max(.01,badgeScale);
  badge.Opacity=Smooth(0,.8,badgeScale);
  if(!show)return;
  double radius=clip.RadiusX*.9;
  double diameter=radius*2;
  badge.Width=badge.Height=badgeCircle.Width=badgeCircle.Height=diameter;
  badgeCircle.CornerRadius=new CornerRadius(radius);
  ((Border)((Grid)badgeCircle.Child).Children[0]).CornerRadius=badgeCircle.CornerRadius;
  badge.Margin=new Thickness(255+width*.5+8,top+clip.RadiusX-radius,0,0);
  badgeLabel.Opacity=Smooth(8,16,radius);
  int unread=showCount?records.Count(n=>n.Unread):0;
  if(unread==shownUnread)return;
  shownUnread=unread;
  badgeLabel.FontFamily=unread>0?new FontFamily("Segoe UI Semibold"):new FontFamily("Segoe Fluent Icons");
  badgeLabel.Text=unread>0?unread.ToString():"\uE7E7";
  badgeLabel.Foreground=unread>0?Tint("#B2C7FF"):Muted;
  badge.ToolTip=unread>0?"通知历史 · "+unread+" 条未读":"通知历史";
 }
 static void CloseInbox(){
  if(!inboxOpen)return;
  inboxLeave.Stop();
  ClosePanel();
 }
 static void ToggleInbox(){
  if(inboxOpen)CloseInbox();
  else ShowInbox();
 }
 static void ShowInbox(){
  if(talking||ringing)return;
  if(announcing)Dismiss();
  pending.Clear();
  ClosePanel();
  if(shelf!=null)shelf.Reveal(false);
  inboxOpen=true;
  Position();
  Layout(true);
  UpdateInbox();
 }
 static void UpdateInbox(){
  if(inbox==null||!inboxOpen)return;
  messages.Children.Clear();
  if(records.Count==0)messages.Children.Add(Label("暂无通知",14,Muted));
  foreach(var n in records){
   var item=n;
   var title=Label(n.Title,14,n.Unread?Blue:Ink);
   title.FontWeight=FontWeights.SemiBold;
   var time=Label(n.Time.ToLocalTime().ToString(n.Time.ToLocalTime().Date==DateTime.Today?"HH:mm":"MM/dd HH:mm"),11,Muted);
   Right(time);
   var head=new DockPanel{Children={time,title}};
   var body=new TextBlock{Text=previews.IsChecked?n.Body:"收到一条通知",FontSize=13,Foreground=Tint("#D8DFF2"),
    Margin=new Thickness(0,6,0,0),TextWrapping=TextWrapping.Wrap,LineHeight=20,LineStackingStrategy=LineStackingStrategy.BlockLineHeight};
   var card=new Border{Background=Tint("#171B2A"),CornerRadius=new CornerRadius(14),
    Margin=new Thickness(0,0,0,7),Padding=new Thickness(13,10,13,10),
    Cursor=System.Windows.Input.Cursors.Hand,ToolTip="点击打开来源："+n.Title,
    Child=new StackPanel{Children={head,body}}};
   card.MouseEnter+=(s,e)=>card.Background=Tint("#232B44");
   card.MouseLeave+=(s,e)=>card.Background=Tint("#171B2A");
   card.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;OpenNoticeSource(item);};
   messages.Children.Add(card);
  }
  if(records.Any(n=>n.Unread)){
   foreach(var n in records)n.Unread=false;
   SaveHistory();
  }
  PaintBadge();
 }
 static void LoadHistory(){
  if(!File.Exists(historyPath))return;
  try{
   var bytes=ProtectedData.Unprotect(File.ReadAllBytes(historyPath),null,DataProtectionScope.CurrentUser);
   using(var stream=new MemoryStream(bytes)){
    foreach(var item in XElement.Load(stream).Elements("notice")){
     var time=new DateTime((long)item.Attribute("time"),DateTimeKind.Utc);
     if(time<DateTime.UtcNow.AddDays(-retention))continue;
     records.Add(new Notice{Id=(string)item.Attribute("id"),AppId=(string)item.Attribute("appId")??"",Title=(string)item.Element("app"),
      Body=(string)item.Element("body"),Time=time,Unread=(bool)item.Attribute("unread")});
    }
   }
  }catch(Exception){records.Clear();}
 }
 static void SaveHistory(){
  try{
   var xml=new XElement("history",records.Select(n=>new XElement("notice",new XAttribute("id",n.Id),
    new XAttribute("appId",n.AppId??""),
    new XAttribute("time",n.Time.Ticks),new XAttribute("unread",n.Unread),
    new XElement("app",n.Title),new XElement("body",previews.IsChecked?n.Body:"收到一条通知"))));
   using(var stream=new MemoryStream()){
    xml.Save(stream);
    var encrypted=ProtectedData.Protect(stream.ToArray(),null,DataProtectionScope.CurrentUser);
    var file=historyPath+".tmp";
    File.WriteAllBytes(file,encrypted);
    if(File.Exists(historyPath))File.Replace(file,historyPath,null);
    else File.Move(file,historyPath);
   }
   lastSaved=DateTime.UtcNow;
  }catch(Exception){}
 }
 static string NoticeText(UserNotification notification){
  if(!previews.IsChecked)return "收到一条通知";
  var bind=notification.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric);
  if(bind==null)return "收到一条通知";
  var text=String.Join(" · ",bind.GetTextElements().Select(e=>e.Text).Where(t=>!String.IsNullOrWhiteSpace(t)));
  return text.Length==0?"收到一条通知":text.Substring(0,Math.Min(text.Length,2048));
 }
 static void Record(Notice n,bool fresh){
  if(n.Time.Ticks<=clearedUntil||records.Any(x=>x.Id==n.Id))return;
  records.Insert(0,n);
  if(records.Count>maxRecords)records.RemoveAt(maxRecords);
  if(fresh&&!inboxOpen&&displayMode!=2){
   if(pending.Count>=maxRecords)pending.Dequeue();
   pending.Enqueue(n);
  }
 }
 static void NextNotice(){
  if(announcing||talking||ringing||inboxOpen||manual||hide||bench||pill.ContextMenu.IsOpen)return;
  while(pending.Count>0&&DateTime.UtcNow-pending.Peek().Time>TimeSpan.FromMinutes(2))pending.Dequeue();
  if(pending.Count==0)return;
  var item=pending.Peek();
  Alert(item.Title,item.Body,"\uE715",false,noticeSeconds*1000,notification:true);
  pending.Dequeue();
  if(DesktopSignals.Enabled("island.sound"))DesktopSignals.PlayNotice();
 }
 static async void Poll(){
  if(reading||testing||bench||!notices.IsChecked)return;
  SuppressWindowsToast();
  reading=true;
  try{
   var listener=UserNotificationListener.Current;
   if(listener.GetAccessStatus()!=UserNotificationListenerAccessStatus.Allowed)return;
   var items=await Run(listener.GetNotificationsAsync(NotificationKinds.Toast));
   if(!notices.IsChecked)return;
   int changed=0;
   var now=DateTime.UtcNow;
   foreach(var item in items.OrderByDescending(n=>n.CreationTime).Take(maxRecords).Reverse()){
    var time=item.CreationTime.UtcDateTime;
    if(time.Ticks<=clearedUntil||time<now.AddDays(-retention))continue;
    string id=item.Id+"-"+time.Ticks;
    if(records.Any(n=>n.Id==id))continue;
    string title="Windows 通知",body="收到一条通知",appId="";
    try{title=item.AppInfo.DisplayInfo.DisplayName;appId=item.AppInfo.AppUserModelId??"";body=NoticeText(item);}catch(Exception){}
    bool fresh=!initialPoll||time>=since.UtcDateTime;
    Record(new Notice{Id=id,AppId=appId,Title=title,Body=body,Time=time,Unread=fresh},fresh);
    changed++;
   }
   initialPoll=false;
   if(changed>0||now-lastSaved>TimeSpan.FromHours(1)){
    changed+=records.RemoveAll(n=>n.Time<now.AddDays(-retention));
    lastSaved=now;
   }
   if(changed>0){
    SaveHistory();
    UpdateInbox();
   }
   NextNotice();
   PaintBadge();
  }catch(Exception){}finally{reading=false;}
 }
}