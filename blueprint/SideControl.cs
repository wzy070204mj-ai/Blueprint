using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Center {
 static int sidePage;
 static SideSettings preferences;
 static void SideChoice(string title,string[] values,int selectedIndex,Action<int> change){
  var row=new StackPanel{Orientation=Orientation.Horizontal,Height=40};
  var label=Txt(title,13,"#E1E6F9");
  label.Width=90;
  row.Children.Add(label);
  for(int i=0;i<values.Length;i++){
   int index=i;
   var choice=new Button{Content=values[i],Width=values.Length==4?83:110,Padding=new Thickness(0),
    Background=Color(i==selectedIndex?"#615FD3":"#30364E"),Margin=new Thickness(0,0,6,0)};
   choice.Click+=(s,e)=>{change(index);preferences.Save();SideOptions();};
   row.Children.Add(choice);
  }
  opts.Children.Add(row);
 }
 static void SideSlider(string title,int value,int min,int max,string unit,Action<int> change){
  Slide(title,value,min,max,unit,v=>{change(v);preferences.Save();});
 }
 static void SideOptions(){
  preferences=SideSettings.Load();
  var c=preferences;
  opts.Children.Clear();
  var tabs=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,8)};
  foreach(var name in new[]{"外观","交互","布局"}){
   int index=tabs.Children.Count;
   var btn=new Button{Content=name,Width=148,Margin=new Thickness(0,0,6,0),Background=Color(sidePage==index?"#615FD3":"#30364E")};
   btn.Click+=(s,e)=>{sidePage=index;SideOptions();};
   tabs.Children.Add(btn);
  }
  opts.Children.Add(tabs);
  if(sidePage==0){
   SideSlider("缩放",c.Scale,75,140,"%",v=>c.Scale=v);
   SideSlider("不透明度",c.Opacity,35,100,"%",v=>c.Opacity=v);
   SideSlider("垂直偏移",c.Offset,-600,600,"",v=>c.Offset=v);
   SideSlider("圆角",c.Radius,8,38,"",v=>c.Radius=v);
   SideChoice("强调色",new[]{"淡紫","冰蓝","薄荷","浅粉"},c.Accent,v=>c.Accent=v);
   Toggle("跟随灵动岛动效速度",c.Speed==0,v=>{c.Speed=v?0:100;c.Save();SideOptions();});
   if(c.Speed!=0)SideSlider("动效速度",c.Speed,40,180,"%",v=>c.Speed=v);
  }else if(sidePage==1){
   SideChoice("触发边缘",new[]{"右侧","左侧","仅手动"},c.Edge,v=>c.Edge=v);
   if(c.Edge!=2)SideSlider("悬停延迟",c.Delay,0,1200," ms",v=>c.Delay=v);
   Toggle("移开自动收起",c.AutoHide,v=>{c.AutoHide=v;c.Save();SideOptions();});
   if(c.AutoHide)SideSlider("收起延迟",c.Leave,0,3000," ms",v=>c.Leave=v);
   Toggle("仅在桌面显示",c.Desktop,v=>{c.Desktop=v;c.Save();});
   SideSlider("专注时长",c.Minutes,1,120," 分",v=>c.Minutes=v);
   Toggle("专注结束时播放提示音",c.Sound,v=>{c.Sound=v;c.Save();});
  }else{
   var columns=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Rows=7};
   for(int i=0;i<c.Order.Count;i++){
    int pos=i,id=c.Order[i];
    var row=new DockPanel{Margin=new Thickness(0,1,9,1),Height=29};
    foreach(int delta in new[]{1,-1}){
     var arrow=new Button{Content=delta==1?"↓":"↑",Width=28,Height=26,Padding=new Thickness(0),Margin=new Thickness(4,0,0,0),IsEnabled=pos+delta>=0&&pos+delta<c.Order.Count};
     arrow.Click+=(s,e)=>{c.Order.RemoveAt(pos);c.Order.Insert(pos+delta,id);c.Save();SideOptions();};
     DockPanel.SetDock(arrow,Dock.Right);
     row.Children.Add(arrow);
    }
    var enabled=new CheckBox{Content=SideSettings.Names[id],IsChecked=!c.Hidden.Contains(id),VerticalAlignment=VerticalAlignment.Center};
    enabled.Click+=(s,e)=>{if(enabled.IsChecked==true)c.Hidden.Remove(id);else c.Hidden.Add(id);c.Save();};
    row.Children.Add(enabled);
    columns.Children.Add(row);
   }
   opts.Children.Add(columns);
   var city=new TextBox{Text=Get("weather.city",""),MaxLength=40,Background=Color("#292E45"),Foreground=Brushes.White,BorderThickness=new Thickness(0),Padding=new Thickness(9,6,0,0),FontSize=13};
   var save=new Button{Content="保存城市",Width=94,Margin=new Thickness(6,0,0,0)};
   save.Click+=(s,e)=>{Put("weather.city",city.Text.Trim());At<TextBlock>("Hint").Text="天气城市已保存。";};
   var rowCity=new DockPanel{Height=34,Margin=new Thickness(0,12,0,0)};
   var caption=Txt("天气城市",13,"#E1E6F9");caption.Width=90;
   DockPanel.SetDock(save,Dock.Right);
   rowCity.Children.Add(caption);rowCity.Children.Add(save);rowCity.Children.Add(city);
   opts.Children.Add(rowCity);
  }
  At<TextBlock>("Hint").Text=sidePage==2?"按行从左到右排序。留空可关闭天气。":"设置即时生效。右键灵动岛也能打开。";
 }
 static void PreviewSide(){
  if(!SideSettings.Enabled){At<TextBlock>("Hint").Text="请先启用侧边控制舱。";return;}
  using(var island=Find(3)){
   if(island==null){At<TextBlock>("Hint").Text="请先启动灵动岛。";return;}
  }
  File.WriteAllText(SideSettings.Preview,DateTime.UtcNow.Ticks.ToString());
 }
}
