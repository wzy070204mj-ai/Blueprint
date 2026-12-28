using System;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Center {
 static readonly string[] plugins={"link","weather","light","pet"};
 static readonly string[] pluginTitles={"设备中心","天气","环境光","桌宠"};
 static int linkPage;
 static void PluginChoice(string caption,string[] values,int current,Action<int> change){
  var row=new StackPanel{Orientation=Orientation.Horizontal,Height=42};
  var label=Txt(caption,13,"#E1E6F9");label.Width=90;
  row.Children.Add(label);
  for(int i=0;i<values.Length;i++){
   int choice=i;
   var button=new Button{Content=values[i],Width=values.Length==4?83:110,Padding=new Thickness(0),Margin=new Thickness(0,0,6,0),
    Background=Color(i==current?"#615FD3":"#30364E")};
   button.Click+=(s,e)=>{change(choice);Select(selected);};
   row.Children.Add(button);
  }
  opts.Children.Add(row);
 }
 static void PluginToggle(string title,string key){
  Toggle(title,DesktopSignals.Enabled(key),v=>Flag(key+".off",!v));
 }
 static void PluginOptions(){
  opts.Children.Clear();
  At<TextBlock>("TitleText").Text=pluginTitles[selected-6];
  At<Button>("Restart").Content=selected==6?"预览设备中心":selected==7?"刷新天气":"跟随时间";
  At<Button>("SideReset").Visibility=Visibility.Visible;
  if(selected==6)LinkOptions();
  if(selected==7)WeatherOptions();
  if(selected==8)LightOptions();
  if(selected==9)PetOptions();
 }
 static void LinkOptions(){
  var c=SideSettings.Load(true);
  var tabs=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,8)};
  foreach(string text in new[]{"外观","交互","设备"}){
   int page=tabs.Children.Count;
   var tab=new Button{Content=text,Width=148,Margin=new Thickness(0,0,6,0),Background=Color(page==linkPage?"#615FD3":"#30364E")};
   tab.Click+=(s,e)=>{linkPage=page;PluginOptions();};
   tabs.Children.Add(tab);
  }
  opts.Children.Add(tabs);
  if(linkPage==0){
   Slide("缩放",c.Scale,75,140,"%",v=>{c.Scale=v;c.Save(true);});
   Slide("不透明度",c.Opacity,35,100,"%",v=>{c.Opacity=v;c.Save(true);});
   Slide("垂直偏移",c.Offset,-600,600,"",v=>{c.Offset=v;c.Save(true);});
   Slide("圆角",c.Radius,8,38,"",v=>{c.Radius=v;c.Save(true);});
   PluginChoice("强调色",new[]{"淡紫","冰蓝","薄荷","浅粉"},c.Accent,v=>{c.Accent=v;c.Save(true);});
   Toggle("跟随灵动岛动效速度",c.Speed==0,v=>{c.Speed=v?0:100;c.Save(true);PluginOptions();});
   if(c.Speed!=0)Slide("动效速度",c.Speed,40,180,"%",v=>{c.Speed=v;c.Save(true);});
  }else if(linkPage==1){
   PluginChoice("触发边缘",new[]{"右侧","左侧","仅手动"},c.Edge,v=>{c.Edge=v;c.Save(true);});
   if(c.Edge!=2)Slide("悬停延迟",c.Delay,0,1200," ms",v=>{c.Delay=v;c.Save(true);});
   Toggle("移开自动收起",c.AutoHide,v=>{c.AutoHide=v;c.Save(true);PluginOptions();});
   if(c.AutoHide)Slide("收起延迟",c.Leave,0,3000," ms",v=>{c.Leave=v;c.Save(true);});
   Toggle("仅在桌面显示",c.Desktop,v=>{c.Desktop=v;c.Save(true);});
  }else{
   Toggle("显示已配对但未连接的蓝牙设备",File.Exists(F("link.paired")),v=>Flag("link.paired",v));
   PluginToggle("显示外设与扩展设备","link.peripherals");
   PluginToggle("显示电脑和设备电量","link.battery");
   PluginToggle("显示音频输出切换按钮","link.audio");
  }
  At<TextBlock>("Hint").Text=c.Edge<2&&SideSettings.Enabled&&c.Edge==SideSettings.Load().Edge?"同侧时，边缘上段打开设备中心，中段打开控制舱。":"右键灵动岛也能打开。点击图钉可固定。";
 }
 static void WeatherOptions(){
  var row=new DockPanel{Height=36,Margin=new Thickness(0,2,0,15)};
  var city=new TextBox{Text=Get("weather.city",""),MaxLength=40,Background=Color("#292E45"),Foreground=Brushes.White,
   BorderThickness=new Thickness(0),Padding=new Thickness(10,7,0,0),FontSize=14};
  var save=new Button{Content="保存城市",Width=100,Margin=new Thickness(8,0,0,0)};
  save.Click+=(s,e)=>{Put("weather.city",city.Text.Trim());Put("weather.demo",-1);Put("weather.refresh",DateTime.UtcNow.Ticks);PluginOptions();};
  DockPanel.SetDock(save,Dock.Right);
  var label=Txt("城市",13,"#E1E6F9");label.Width=90;
  row.Children.Add(label);row.Children.Add(save);row.Children.Add(city);
  opts.Children.Add(row);
  var info=Txt(DesktopSignals.WeatherSummary(),17,"#CAD7FF");info.Name="WeatherInfo";
  info.Margin=new Thickness(0,0,0,6);opts.Children.Add(info);
  var detail=Txt("",12,"#A7B6D8");detail.Name="WeatherDetail";detail.Margin=new Thickness(0,0,0,8);
  opts.Children.Add(detail);
  PluginToggle("灵动岛降雨提醒","weather.alert");
  PluginToggle("天气联动动态壁纸","weather.link");
  int[] codes={-1,61,73,95};
  PluginChoice("壁纸效果",new[]{"自动","雨","雪","雷雨"},Array.IndexOf(codes,DesktopSignals.Number("weather.demo",-1,-1,99)),v=>Put("weather.demo",codes[v]));
  opts.Children.Add(Txt("自动模式每 15 分钟更新，手动效果会持续到切回自动。",12,"#ACB9D8"));
  At<TextBlock>("Hint").Text="使用 Open-Meteo 查询。留空关闭城市查询。";
 }
 static void LightOptions(){
  var color=DesktopSignals.Tone(DateTime.Now);
  var sample=new Border{Height=52,Background=new SolidColorBrush(color),CornerRadius=new CornerRadius(13),Margin=new Thickness(0,0,0,14)};
  sample.Child=Txt("当前主题   ·   "+At<TextBlock>("ThemeName").Text,15,"#101321");
  ((TextBlock)sample.Child).Margin=new Thickness(15,0,0,0);
  opts.Children.Add(sample);
  PluginChoice("光照时段",new[]{"自动","白天","黄昏","夜晚"},DesktopSignals.Number("light.mode",0,0,3),v=>Put("light.mode",v));
  Slide("着色强度",DesktopSignals.Number("light.strength",55,0,100),0,100,"%",v=>Put("light.strength",v));
  PluginToggle("Dock 玻璃底板","light.dock");
  PluginToggle("灵动岛背景","light.island");
  At<TextBlock>("Hint").Text="按壁纸和时段调整光色。自动模式跟随壁纸设置。";
 }
 static Process FindPet(){
  foreach(var pr in Process.GetProcessesByName("BluePet")){
   try{if(String.Equals(pr.MainModule.FileName,P("BluePet.exe"),StringComparison.OrdinalIgnoreCase))return pr;}
   catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
   pr.Dispose();
  }
  return null;
 }
 static void SetPet(bool on){
  using(var pr=FindPet()){
   if(on&&pr==null)Run(P("BluePet.exe"));
   if(!on&&pr!=null)Run(P("BluePet.exe"),"stop");
  }
 }
 static void EditPet(Action<BlueprintPet.Preferences> update){
  try{
   var cfg=BlueprintPet.Preferences.Load();
   update(cfg);
   cfg.Save();
  }catch(IOException){At<TextBlock>("Hint").Text="保存失败，请重试。";}
  catch(UnauthorizedAccessException){At<TextBlock>("Hint").Text="配置文件不可写。";}
 }
 static void PetOptions(){
  var cfg=BlueprintPet.Preferences.Load();
  At<TextBlock>("TitleText").Text="Blueprint 桌宠";
  At<Button>("Restart").Content="打开桌宠设置";
  At<Button>("SideReset").Visibility=Visibility.Collapsed;
  var row=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Margin=new Thickness(0,0,0,3)};
  for(int i=0;i<BlueprintPet.Preferences.Names.Length;i++){
   int id=i;
   var choice=new Button{Content=BlueprintPet.Preferences.Names[i],Height=30,Margin=new Thickness(0,0,6,5),
    Background=Color(id==cfg.Actor?"#615FD3":"#30364E")};
   choice.Click+=(s,e)=>{EditPet(p=>p.Actor=id);PetOptions();};
   row.Children.Add(choice);
  }
  opts.Children.Add(row);
  Slide("角色大小",cfg.Size,90,384," px",v=>EditPet(p=>p.Size=v));
  Toggle("自由散步",cfg.Wander,v=>EditPet(p=>p.Wander=v));
  Toggle("始终置顶",cfg.OnTop,v=>EditPet(p=>p.OnTop=v));
  Toggle("主动搭话",cfg.Proactive,v=>EditPet(p=>p.Proactive=v));
  Toggle("屏幕感知",cfg.ScreenAware,v=>EditPet(p=>p.ScreenAware=v));
  Slide("搭话间隔",cfg.Interval,1,120," 分钟",v=>EditPet(p=>p.Interval=v));
  At<TextBlock>("Hint").Text="左键对话，右键换角色。人设和 API 在桌宠设置中管理。";
 }
 static void PluginAction(){
  if(selected==9){Run(P("BluePet.exe"),"settings");return;}
  if(selected==8){Put("light.mode",0);PluginOptions();return;}
  if(!DesktopSignals.Enabled(plugins[selected-6])){At<TextBlock>("Hint").Text="请先启用此功能。";return;}
  using(var island=Find(3)){
   if(island==null){At<TextBlock>("Hint").Text="请先启动灵动岛。";return;}
  }
  Put(selected==6?"link.preview":"weather.refresh",DateTime.UtcNow.Ticks);
 }
 static void ResetPlugin(){
  if(selected==6){
   new SideSettings{Edge=1,Opacity=97,Delay=320}.Save(true);
   Flag("link.paired",false);
   foreach(string part in new[]{"audio","battery","peripherals"})Flag("link."+part+".off",false);
  }else if(selected==7){
   Put("weather.demo",-1);Flag("weather.alert.off",false);Flag("weather.link.off",false);
  }else{
   Put("light.mode",0);Put("light.strength",55);Flag("light.dock.off",false);Flag("light.island.off",false);
  }
  PluginOptions();
 }
}