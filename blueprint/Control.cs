using System;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;
partial class Center {
 static string root=AppDomain.CurrentDomain.BaseDirectory;
 static string P(string name){return Path.Combine(root,name);}
 static string F(string name){return P(@"Config\"+name);}
 static string Get(string k,string def){return File.Exists(F(k))?File.ReadAllText(F(k)):def;}
 static void Put(string k,object v){File.WriteAllText(F(k),v.ToString());}
 static void Flag(string k,bool yes){if(yes)Put(k,1);else if(File.Exists(F(k)))File.Delete(F(k));}
 static string[] keys={"wall","dock","clock","island","pulse"};
 static string[] titles={"动态壁纸","应用栏","桌面时钟","灵动岛","任务浮窗"};
 static string[] ids={"Wallpaper","Dock","Clock","Island","Pulse"};
 static string[] glyphs={"\uE91B","\uECA5","\uE823","\uE8D6","\uE9D9"};
 static string[] hints={"帧率为上限，实际表现取决于显示器和系统负载。","点击加号管理应用，眼睛按钮可切换桌面图标。","显示桌面文件图标时，时钟会自动避让并隐藏。","右键灵动岛可以管理媒体和消息提醒。","空闲时自动隐藏，任务结束后保留五分钟。"};
 static string exe(int i){return P((i==0?@"Wallpaper\":i==4?@"BluePulse\":"")+"Blue"+ids[i]+".exe");}
 static void Run(string path,string args=""){Process.Start(new ProcessStartInfo(path,args){WorkingDirectory=Path.GetDirectoryName(path)});}
 static Process Find(int i){
  foreach(var pr in Process.GetProcessesByName("Blue"+ids[i])){try{if(String.Equals(pr.MainModule.FileName,exe(i),StringComparison.OrdinalIgnoreCase))return pr;}catch{}pr.Dispose();}
  return null;
 }
 static void Set(int i,bool on){
  string k=keys[i];Flag(k+".off",!on);
  using(var p=Find(i)){
   if(on){Flag(k+".stop",false);if(p==null)Run(exe(i));}
   else if(p!=null){
    if(i==0||i==3)Run(exe(i),"stop");else Flag(k+".stop",true);
    if(!p.WaitForExit(3500)&&!p.HasExited)p.Kill();
   }
  }
 }
 static Window win;static int selected;static string key;
 static Button[] nav=new Button[10];static TextBlock[] labels=new TextBlock[6];static DateTime sample;static double[] cpu=new double[5];
 static T At<T>(string s) where T:class{return win.FindName(s) as T;}
 static Brush Color(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
 static TextBlock Txt(string s,double size,string color){return new TextBlock{Text=s,FontSize=size,VerticalAlignment=VerticalAlignment.Center,Foreground=Color(color)};}
 static StackPanel opts;
 static string[] themes={"index","snow","orbit","rain","prairie","earth","summits"},cn={"黑曜流光","雪境","深空星环","雨都","旷野","蓝星","云海"};
 static void ShowTheme(){
  try{
   var custom=Project.ById(Get("theme","index").Trim());
   if(custom!=null){
    At<TextBlock>("ThemeName").Text=custom.Title.Length>14?custom.Title.Substring(0,13)+"…":custom.Title;
    var thumb=Project.Image(custom.Preview)&&File.Exists(custom.Preview)?custom.Preview:P(@"Wallpaper\cover.jpg");
    At<Border>("Hero").Background=new ImageBrush(new BitmapImage(new Uri(thumb))){Stretch=Stretch.UniformToFill};return;
   }
  }catch{}
  var i=Math.Max(0,Array.IndexOf(themes,Get("theme","index").Trim()));
  At<TextBlock>("ThemeName").Text=cn[i];
  string pic=new[]{"cover.jpg","snow.png","orbit.jpg","rain.png","prairie.png","earth.jpg","summits.png"}[i];
  At<Border>("Hero").Background=new ImageBrush(new BitmapImage(new Uri(P(@"Wallpaper\"+pic)))){Stretch=Stretch.UniformToFill};
 }
 static void Refresh(){
  int running=0;var now=DateTime.UtcNow;var dt=(now-sample).TotalSeconds;
  for(int i=0;i<5;i++)using(var pr=Find(i)){
   bool active=pr!=null;string label=active?"运行中":"已停止";if(active)running++;
   labels[i].Text=label;labels[i].Foreground=Color(active?"#83E3C2":"#8D98B7");
   try{
    double t=active?pr.TotalProcessorTime.TotalSeconds:0;
    if(i==selected){
     At<CheckBox>("Active").IsChecked=active;
     At<TextBlock>("Status").Text=active?String.Format("主进程    CPU  {0:F1}%      内存  {1:F0} MB",dt>.1&&cpu[i]>0?Math.Max(0,(t-cpu[i])/dt/Environment.ProcessorCount*100):0,pr.WorkingSet64/1048576.0):"未运行";
    }
    if(dt>.1)cpu[i]=t;
   }catch{}
  }
  if(dt>.1)sample=now;
  At<TextBlock>("Count").Text=running+" / 5  个常驻组件运行中";
  bool sideEnabled=SideSettings.Enabled;
  bool islandRunning=labels[3].Text=="运行中";
  labels[5].Text=!sideEnabled?"已关闭":islandRunning?"已启用":"待启动";
  labels[5].Foreground=Color(sideEnabled&&islandRunning?"#83E3C2":"#8D98B7");
  if(selected==5){
   At<CheckBox>("Active").IsChecked=sideEnabled;
   At<TextBlock>("Status").Text=islandRunning?"随灵动岛运行    ·    设置自动保存":"启动灵动岛后生效";
  }
  if(selected==9){
   using(var pet=FindPet()){
    At<CheckBox>("Active").IsChecked=pet!=null;
    At<TextBlock>("Status").Text=pet==null?"已停止 · 设置会在启动后生效":"运行中 · 修改即时生效";
   }
  }else if(selected>=6){
   bool enabled=DesktopSignals.Enabled(plugins[selected-6]);
   At<CheckBox>("Active").IsChecked=enabled;
   At<TextBlock>("Status").Text=enabled?(selected==8?"按主题自动配色":islandRunning?"随灵动岛运行    ·    设置自动保存":"启动灵动岛后生效"):"已关闭";
   if(selected==7){
    var info=opts.Children.OfType<TextBlock>().FirstOrDefault(t=>t.Name=="WeatherInfo");
    if(info!=null){
     var summary=DesktopSignals.WeatherSummary();
     info.Text=!enabled?"天气已关闭":Get("weather.city","").Trim()==""?"输入城市获取实时天气":summary==""?"等待天气数据":summary;
     var detail=opts.Children.OfType<TextBlock>().FirstOrDefault(t=>t.Name=="WeatherDetail");
     if(detail!=null)detail.Text=enabled&&summary!=""?DesktopSignals.WeatherDetail():"";
    }
   }
  }
 }
 static void Toggle(string text,bool init,Action<bool> change){
  var cb=new CheckBox{Content=text,IsChecked=init,Margin=new Thickness(0,selected==9||selected==3?4:7,0,selected==9||selected==3?4:7)};cb.Click+=(s,e)=>change(cb.IsChecked==true);opts.Children.Add(cb);
 }
 static void Slide(string label,int value,int lo,int hi,string unit,Action<int> action){
   var d=new DockPanel{Height=selected>=5||selected==3?35:selected==1?36:selected==0?34:42};var kind=Txt(label,13,"#E1E6F9");kind.Width=90;d.Children.Add(kind);
  var num=Txt(value+unit,13,"#BDC6FF");num.TextAlignment=TextAlignment.Right;num.Width=63;DockPanel.SetDock(num,Dock.Right);d.Children.Add(num);
  var bar=new Slider{Minimum=lo,Maximum=hi,Value=value,IsSnapToTickEnabled=true,TickFrequency=1,VerticalAlignment=VerticalAlignment.Center,IsMoveToPointEnabled=true};
  bar.ValueChanged+=(s,e)=>{int v=(int)bar.Value;num.Text=v+unit;action(v);};d.Children.Add(bar);opts.Children.Add(d);
 }
 static void SeasonRow(string label,string setting,string[] values){
  var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,10,0,16)};
  var caption=Txt(label,13,"#BCC9ED");
  caption.Width=78;
  row.Children.Add(caption);
  for(int n=0;n<values.Length;n++){
   int index=n;
   var button=new Button{Content=values[n],Width=values.Length==4?83:113,
    Margin=new Thickness(0,0,7,0),Padding=new Thickness(0),
    Background=Color(Get(setting,"0").Trim()==n.ToString()?"#615FD3":"#30364E")};
   button.Click+=(s,e)=>{Put(setting,index);Seasons();};
   row.Children.Add(button);
  }
  opts.Children.Add(row);
 }
 static void Seasons(){
  string scene=Get("theme","index").Trim();
  if(scene!="rain" && scene!="snow" && scene!="earth" && scene!="prairie" && scene!="summits"){Select(0);return;}
  bool city=scene=="rain";
  bool festive=city||scene=="snow";
  bool earth=scene=="earth";
  opts.Children.Clear();
  At<TextBlock>("TitleText").Text=cn[Array.IndexOf(themes,scene)]+"   /   "+(festive?"节日氛围":earth?"视角与时段":"时段");
  At<TextBlock>("Hint").Text="设置即时生效，选择自动即可跟随电脑的日期和时间。";
  if(earth)SeasonRow("中心区域","earth.region",new[]{"东亚","欧洲","美洲"});
  if(festive)SeasonRow("节日氛围",scene+".festival",new[]{"自动",city?"春节":"圣诞","关闭"});
  SeasonRow("时段",scene+".period",new[]{"自动","白天","黄昏","夜晚"});
  if(earth)opts.Children.Add(Txt("昼夜跟随电脑本地时间，切换视角时会平滑转动地球。",13,"#D5DFFB"));
  if(festive)opts.Children.Add(Txt(city?"除夕至正月十五亮起红灯笼，入夜后燃放烟花。":"12 月 24 日和 25 日，松树和木屋亮起圣诞彩灯。",13,"#D5DFFB"));
  var time=Txt("05:30 渐亮     16:30 日落     20:00 入夜",12,"#ABB9D9");
  time.Margin=new Thickness(0,10,0,24);
  opts.Children.Add(time);
  var back=new Button{Content="返回动态壁纸",HorizontalAlignment=HorizontalAlignment.Left};
  back.Click+=(s,e)=>Select(0);
  opts.Children.Add(back);
 }
 static void Select(int i){
  selected=i;
  for(int j=0;j<nav.Length;j++)nav[j].Background=Color(i==j?"#33395B":"#1B2033");
  At<Button>("Restart").Content=i==5?"预览控制舱":"重新启动";
  At<Button>("SideReset").Visibility=i==5?Visibility.Visible:Visibility.Collapsed;
  if(i>=6){PluginOptions();Refresh();return;}
  if(i==5){
   At<TextBlock>("TitleText").Text="侧边控制舱";
   SideOptions();Refresh();return;
  }
  key=keys[i];var k=key;
  At<TextBlock>("TitleText").Text=titles[i];At<TextBlock>("Hint").Text=hints[i];opts.Children.Clear();
  if(i==0){
   ShowTheme();
   var choices=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,8)};
   for(int t=0;t<themes.Length;t++){int choice=t;
    var option=new Button{Content=cn[t],Width=cn[t].Length>2?75:52,Padding=new Thickness(0),Margin=new Thickness(0,0,6,0),Background=Color(Get("theme","index")==themes[t]?"#615FD3":"#30364E")};
    option.Click+=(s,e)=>{Put("theme",themes[choice]);Select(0);};choices.Children.Add(option);
   }
   opts.Children.Add(choices);
   var library=new Button{Content="壁纸库     ·     导入 Wallpaper Engine 项目",Background=Color("#273E62"),Margin=new Thickness(0,0,0,6)};
   library.Click+=(s,e)=>LibraryUI.Show(win,id=>{Put("theme",id);Set(0,true);Select(0);});
   string scene=Get("theme","index").Trim();
   if(scene=="snow" || scene=="rain" || scene=="earth" || scene=="prairie" || scene=="summits"){
    var tools=new DockPanel();
    var seasons=new Button{Content=scene=="earth"?"地球视角与时段":(scene=="prairie"||scene=="summits")?"昼夜时段":"节日氛围与时段",Width=147,Background=Color("#42548D"),Margin=new Thickness(8,0,0,6)};
    seasons.Click+=(s,e)=>Seasons();
    DockPanel.SetDock(seasons,Dock.Right);
    tools.Children.Add(seasons);
    library.Content="壁纸库   ·   导入 Wallpaper Engine";
    tools.Children.Add(library);
    opts.Children.Add(tools);
   }else opts.Children.Add(library);
   var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,3,0,12)};
   var cap=Txt("帧率上限",13,"#E1E6F9");cap.Width=90;row.Children.Add(cap);
   foreach(int rate in new[]{30,60,120,165}){
    var btn=new Button{Content=rate+" FPS",Width=80,Padding=new Thickness(0),Margin=new Thickness(0,0,7,0),Background=Color(Get("fps","60")==rate.ToString()?"#615FD3":"#30364E")};
    btn.Click+=(s,e)=>{Put("fps",rate);Select(0);};row.Children.Add(btn);
   }
   opts.Children.Add(row);Slide("光影色相",int.Parse(Get("hue","0")),-180,180,"°",v=>Put("hue",v));
   Toggle("全屏游戏时暂停动画",Get("game","1")=="1",v=>Put("game",v?1:0));
   Toggle("电池供电时限制为 30 FPS",Get("battery","1")=="1",v=>Put("battery",v?1:0));
  }else{
   var a=Get(k+".cfg","100,100,0,0").Split(',').Select(int.Parse).ToArray();
   Action save=()=>Put(k+".cfg",String.Join(",",a));
   if(i==3){
    int mode=DesktopSignals.Number("island.mode",0,0,2);
    PluginChoice("显示状态",new[]{"自动","常驻显示","隐藏"},mode,v=>Put("island.mode",v));
    At<TextBlock>("Hint").Text=mode==0?"窗口最大化时收起，退出后恢复。":mode==1?"常驻显示完整胶囊，悬停展开。":"隐藏灵动岛和通知圆圈，语音与闹钟可临时唤起。";
   }
   Slide("缩放",a[0],65,140,"%",v=>{a[0]=v;save();});
   Slide("不透明度",a[1],25,100,"%",v=>{a[1]=v;save();});
   if(i==1)Slide("玻璃底板",int.Parse(Get("glass","100")),0,100,"%",v=>Put("glass",v));
   Slide("水平偏移",a[2],i==4?-1250:-500,i==2?1100:500,"",v=>{a[2]=v;save();});
   Slide("垂直偏移",a[3],i==3?0:-780,780,"",v=>{a[3]=v;save();});
   if(i<3)Toggle("在其他窗口上方显示",File.Exists(F(k+".top")),v=>Flag(k+".top",v));
   else Toggle("仅在桌面显示",File.Exists(F(k+".desktop")),v=>Flag(k+".desktop",v));
  }
  if(i==0||i==1||i==3)Slide("动效速度",DesktopSignals.MotionSpeed(k),40,180,"%",v=>Put(k+".speed",v));
  var reset=new Button{Content="恢复默认外观",Margin=new Thickness(0,5,0,0),HorizontalAlignment=HorizontalAlignment.Left};
  reset.Click+=(s,e)=>{if(i==0){Put("hue",0);Put("fps",60);
   string scene=Get("theme","index").Trim();
   if(scene=="earth")Put("earth.region",0);
   if(scene=="snow"||scene=="rain")Put(scene+".festival",0);
   if(scene=="earth"||scene=="prairie"||scene=="summits"||scene=="snow"||scene=="rain")Put(scene+".period",0);}
   else Put(k+".cfg","100,100,0,0");
   if(i==1)Put("glass",100);
   if(i==3)Put("island.mode",0);
   if(i==0||i==1||i==3)Put(k+".speed",100);
   Select(i);
  };
  if(i==3){
   var row=new StackPanel{Orientation=Orientation.Horizontal};
   var noticePage=new Button{Content="通知与历史",Background=Color("#42548D"),Margin=new Thickness(10,5,0,0)};
   noticePage.Click+=(s,e)=>NoticeSettings();
   row.Children.Add(reset);row.Children.Add(noticePage);opts.Children.Add(row);
  }else opts.Children.Add(reset);
  Refresh();
 }
 static void NoticeSettings(){
  opts.Children.Clear();
  At<TextBlock>("TitleText").Text="灵动岛   /   通知与历史";
  var flags=DesktopSignals.IslandFlags();
  Toggle("接收应用通知",flags[0]=='1',v=>DesktopSignals.SetIslandFlag(0,v));
  Toggle("显示发送者和消息正文",flags[1]=='1',v=>DesktopSignals.SetIslandFlag(1,v));
  Toggle("显示历史圆圈",DesktopSignals.Enabled("island.badge"),v=>Flag("island.badge.off",!v));
  Toggle("显示未读数",DesktopSignals.Enabled("island.count"),v=>Flag("island.count.off",!v));
  Toggle("新消息音效",DesktopSignals.Enabled("island.sound"),v=>Flag("island.sound.off",!v));
  Toggle("右键菜单显示一键清除",DesktopSignals.Enabled("island.quickclear"),v=>Flag("island.quickclear.off",!v));
  Slide("展示时长",DesktopSignals.Number("island.seconds",4,2,15),2,15," 秒",v=>Put("island.seconds",v));
  Slide("保留时间",DesktopSignals.Number("island.days",7,1,30),1,30," 天",v=>Put("island.days",v));
  Slide("历史上限",DesktopSignals.Number("island.limit",80,10,200),10,200," 条",v=>Put("island.limit",v));
  At<Button>("Restart").Content="返回灵动岛";
  var play=new Button{Content="试听音效",Margin=new Thickness(0,5,0,0)};
  play.Click+=(s,e)=>{if(!DesktopSignals.PlayNotice())At<TextBlock>("Hint").Text="音效文件不可用。";};
  var clear=new Button{Content="清除历史消息",Margin=new Thickness(8,5,0,0),Background=Color("#42548D")};
  clear.Click+=(s,e)=>{
   using(var island=Find(3)){
    if(island==null){At<TextBlock>("Hint").Text="请先启动灵动岛。";return;}
    Put("island.cleared",DateTime.UtcNow.Ticks);
    At<TextBlock>("Hint").Text="已清除灵动岛历史。";
   }
  };
  opts.Children.Add(new StackPanel{Orientation=Orientation.Horizontal,Children={play,clear}});
  At<TextBlock>("Hint").Text="右键灵动岛或通知圆圈，打开「通知与历史」。清除仅影响灵动岛。";
 }
 static IEnumerable<string> Files(){
  foreach(var sub in new[]{"Config","Native","Apps"})foreach(var f in Directory.GetFiles(P(sub)))if(!f.EndsWith(".stop")&&!f.EndsWith(".tmp")&&!f.EndsWith(".preview")&&!f.EndsWith(".live")&&!f.EndsWith(".refresh"))yield return f;
  if(Directory.Exists(P("Library")))foreach(var f in Directory.GetFiles(P("Library"),"we-*.path"))yield return f;
  yield return P("Applications.xml");
 }
 static void Backup(){
  var stamp=DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");var dir=P("Backups");Directory.CreateDirectory(dir);
  using(var z=ZipFile.Open(Path.Combine(dir,stamp+".zip"),ZipArchiveMode.Create))foreach(var f in Files())z.CreateEntryFromFile(f,f.Substring(root.Length));
  At<TextBlock>("Hint").Text="已保存配置快照  "+stamp;
 }
 static void Restore(){
  var dir=P("Backups");Directory.CreateDirectory(dir);
  var d=new Microsoft.Win32.OpenFileDialog{InitialDirectory=dir,Filter="Blueprint 配置|*.zip"};
  if(d.ShowDialog(win)!=true)return;
  using(var z=ZipFile.OpenRead(d.FileName)){
   if(!z.Entries.Any(x=>x.FullName=="Applications.xml"))throw new Exception("没有找到应用栏配置。");
   foreach(var e in z.Entries)if(!System.Text.RegularExpressions.Regex.IsMatch(e.FullName,@"^(Applications\.xml|Library[\\/]we-[a-f0-9]{32}\.path|Config[\\/][a-zA-Z0-9.]+|Apps[\\/][a-z0-9]{32}\.(lnk|url|png)|Native[\\/][a-zA-Z0-9-]+\.png)$")||e.FullName.Contains(".."))throw new Exception("配置文件路径不正确。");
   Backup();Directory.CreateDirectory(P("Library"));foreach(var f in Directory.GetFiles(P("Config")))if(!f.EndsWith(".stop"))File.Delete(f);
   foreach(var e in z.Entries)e.ExtractToFile(P(e.FullName),true);
  }
  bool[] active=keys.Select(k=>!File.Exists(F(k+".off"))).ToArray();
  for(int i=0;i<5;i++){Set(i,false);if(active[i])Set(i,true);}
  Select(selected);At<TextBlock>("Hint").Text="已恢复配置，原配置已自动备份。";
 }
 static void Init(){
  using(var stream=typeof(Center).Assembly.GetManifestResourceStream("control.xaml"))win=(Window)XamlReader.Load(stream);
  opts=At<StackPanel>("Options");
  At<DockPanel>("Bar").MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==System.Windows.Input.MouseButtonState.Pressed)win.DragMove();};
  At<Button>("Close").Click+=(s,e)=>win.Close();At<Button>("Min").Click+=(s,e)=>win.WindowState=WindowState.Minimized;
  ShowTheme();
  At<Button>("Notes").Click+=(s,e)=>Run(P("BlueNotes.exe"));
  for(int j=0;j<labels.Length;j++){
   int i=j;var d=new DockPanel{Width=271};var ic=Txt(i==5?"\uE8A7":glyphs[i],20,"#B8C3FF");ic.FontFamily=new FontFamily("Segoe Fluent Icons");ic.Width=34;d.Children.Add(ic);
   var status=labels[i]=Txt("",12,"#9AA8C8");DockPanel.SetDock(status,Dock.Right);d.Children.Add(status);
   var label=new StackPanel{VerticalAlignment=VerticalAlignment.Center};label.Children.Add(Txt(i==5?"侧边控制舱":titles[i],14,"#EEF2FF"));label.Children.Add(Txt("Blueprint "+(i==5?"Side":ids[i]),11,"#A5B2D3"));d.Children.Add(label);
   var button=nav[i]=new Button{Content=d,Height=45,Margin=new Thickness(0,0,0,5)};
   button.Click+=(s,e)=>Select(i);At<StackPanel>("Nav").Children.Add(button);
  }
  var extra=new System.Windows.Controls.Primitives.UniformGrid{Columns=4,Margin=new Thickness(0,4,0,0)};
  for(int j=6;j<nav.Length;j++){
   int i=j;
   var button=nav[i]=new Button{Content=pluginTitles[i-6],Height=39,Padding=new Thickness(0),Margin=new Thickness(2,0,2,0)};
   button.Click+=(s,e)=>Select(i);extra.Children.Add(button);
  }
  At<StackPanel>("Nav").Children.Add(extra);
  At<Button>("Restart").Click+=(s,e)=>{if(selected==3&&At<TextBlock>("TitleText").Text.Contains("通知与历史")){Select(3);return;}if(selected>=6){PluginAction();return;}if(selected==5){PreviewSide();return;}Set(selected,false);Set(selected,true);Refresh();};
  At<Button>("SideReset").Click+=(s,e)=>{if(selected>=6)ResetPlugin();else{new SideSettings().Save();SideOptions();}};
  At<CheckBox>("Active").Click+=(s,e)=>{
   bool on=At<CheckBox>("Active").IsChecked==true;
   if(selected==9)SetPet(on);
   else if(selected>=6)Flag(plugins[selected-6]+".off",!on);
   else if(selected==5)Flag("side.off",!on);
   else Set(selected,on);
   Refresh();
  };
  At<CheckBox>("Boot").IsChecked=AutoStart.Enabled();At<CheckBox>("Boot").Click+=(s,e)=>AutoStart.Set(At<CheckBox>("Boot").IsChecked==true);
  At<Button>("Apps").Click+=(s,e)=>Run(P("BlueHub.exe"));At<Button>("Edit").Click+=(s,e)=>Run(P("BlueEditor.exe"));
  At<Button>("Backup").Click+=(s,e)=>Backup();At<Button>("Restore").Click+=(s,e)=>Restore();
  Select(0);var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};timer.Tick+=(s,e)=>Refresh();timer.Start();
 }
 [STAThread]static void Main(string[] args){
  Directory.CreateDirectory(P("Config"));
  try{
   if(args.Length>0&&args[0]=="boot"){AutoStart.Set(true);return;}
   if(args.Length>0&&args[0]=="start"){Environment.ExitCode=BlueprintStartup.Start();return;}
   if(args.Length>0&&args[0]=="stop"){for(int i=0;i<5;i++){bool off=File.Exists(F(keys[i]+".off"));Set(i,false);Flag(keys[i]+".off",off);}return;}
   var app=new Application();app.DispatcherUnhandledException+=(s,e)=>{MessageBox.Show(e.Exception.Message,"Blueprint");e.Handled=true;};Init();
   if(args.Length>0&&args[0]=="preview"){
    var panel=(FrameworkElement)win.Content;win.Content=null;panel.Resources.MergedDictionaries.Add(win.Resources);
    System.Windows.Documents.TextElement.SetForeground(panel,Brushes.White);System.Windows.Documents.TextElement.SetFontFamily(panel,new FontFamily("Microsoft YaHei UI"));
    for(int i=0;i<=nav.Length;i++){if(i==nav.Length){Select(3);NoticeSettings();}else Select(i);panel.Measure(new Size(884,625));panel.Arrange(new Rect(0,0,884,625));panel.UpdateLayout();
    var bmp=new RenderTargetBitmap(884,625,96,96,PixelFormats.Pbgra32);bmp.Render(panel);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var f=File.Create(P("panel"+i+".png")))enc.Save(f);}
    return;
   }
   if(args.Length>0&&args[0]=="backup"){Backup();return;}
   if(args.Length>0&&args[0]=="side")Select(5);
   if(args.Length>0&&args[0]=="notices"){Select(3);NoticeSettings();}
   if(args.Length>0&&plugins.Contains(args[0]))Select(6+Array.IndexOf(plugins,args[0]));
   RiseWindow.Attach(win);
   app.Run(win);
  }catch(Exception ex){File.WriteAllText(P("control-error.txt"),ex.ToString());if(args.Length==0)MessageBox.Show(ex.Message,"Blueprint");Environment.ExitCode=1;}
 }
}