using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
using Windows.Devices.Radios;
using Windows.Foundation;

internal sealed class QuickControls:StackPanel {
 readonly Window panel;
 readonly TextBlock status;
 readonly Button[] tiles=new Button[6];
 readonly Border[] circles=new Border[6];
 readonly TextBlock[] captions=new TextBlock[6];
 readonly Slider[] sliders=new Slider[2];
 readonly TextBlock[] values=new TextBlock[2];
 readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
 bool refreshing,writing,closed,updating;
 int queued=-1;
 static readonly string[] names={"Wi-Fi","蓝牙","相机效果","飞行模式","辅助功能","实时字幕"};
 static readonly string[] settings={"network-wifi","bluetooth","camera","network-airplanemode","easeofaccess","easeofaccess-closedcaptioning"};
 static readonly string[] glyphs={"\uE701","\uE702","\uE722","\uE709","\uE776","\uE7F0"};
 IReadOnlyList<Radio> radios;
 static readonly ControlTemplate SliderTemplate=(ControlTemplate)XamlReader.Parse(@"
 <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Slider'>
  <Grid Height='26' Background='Transparent'>
   <Track x:Name='PART_Track' VerticalAlignment='Center'>
    <Track.DecreaseRepeatButton>
     <RepeatButton Command='Slider.DecreaseLarge' Focusable='False'>
      <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'>
       <Border Background='Transparent' Height='24'><Border Background='#7ED7FD' CornerRadius='3' Height='5'/></Border>
      </ControlTemplate></RepeatButton.Template>
     </RepeatButton>
    </Track.DecreaseRepeatButton>
    <Track.Thumb>
     <Thumb Width='18' Height='18' Cursor='Hand'>
      <Thumb.Template><ControlTemplate TargetType='Thumb'>
       <Border Background='#B5E7FF' BorderBrush='#5880AB' BorderThickness='3' CornerRadius='10'/>
      </ControlTemplate></Thumb.Template>
     </Thumb>
    </Track.Thumb>
    <Track.IncreaseRepeatButton>
     <RepeatButton Command='Slider.IncreaseLarge' Focusable='False'>
      <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'>
       <Border Background='Transparent' Height='24'><Border Background='#425270' CornerRadius='3' Height='5'/></Border>
      </ControlTemplate></RepeatButton.Template>
     </RepeatButton>
    </Track.IncreaseRepeatButton>
   </Track>
  </Grid>
  <ControlTemplate.Triggers><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.46'/></Trigger></ControlTemplate.Triggers>
 </ControlTemplate>");
 internal QuickControls(Window owner,TextBlock text){
  panel=owner;status=text;
  var grid=new UniformGrid{Columns=3};
  for(int i=0;i<tiles.Length;i++){
   int k=i;
   var icon=DockTools.Label(glyphs[i],23,"#C2E3FF");
   icon.FontFamily=new FontFamily("Segoe Fluent Icons");icon.HorizontalAlignment=HorizontalAlignment.Center;
   var label=DockTools.Label(names[i],13);label.HorizontalAlignment=HorizontalAlignment.Center;
   var detail=captions[i]=DockTools.Label(i<2?"读取中":i==5?"启动":"设置",11,"#9DB3D6");
   detail.HorizontalAlignment=HorizontalAlignment.Center;
   label.Margin=new Thickness(0,5,0,1);
   var circle=circles[i]=new Border{Width=55,Height=55,CornerRadius=new CornerRadius(28),BorderThickness=new Thickness(1),
    BorderBrush=DockTools.Ink("#52688AB2"),Background=new RadialGradientBrush(Color.FromRgb(49,65,98),Color.FromRgb(19,27,44)),Child=icon};
   var tile=tiles[i]=DockTools.Button(new StackPanel{Children={circle,label,detail}},()=>Activate(k),104);
   tile.Background=Brushes.Transparent;
   tile.MouseEnter+=(s,e)=>circle.BorderBrush=DockTools.Ink("#91DDFF");
   tile.MouseLeave+=(s,e)=>circle.BorderBrush=DockTools.Ink("#52688AB2");
   tile.ToolTip=names[i];
   if(i<2){
    var menu=new ContextMenu();
    var item=new MenuItem{Header=names[i]+"设置"};
    item.Click+=(s,e)=>OpenSetting(k);
    menu.Items.Add(item);tile.ContextMenu=menu;
   }
   grid.Children.Add(tile);
  }
  Children.Add(grid);
  Children.Add(new Border{Height=1,Background=DockTools.Ink("#33496486"),Margin=new Thickness(5,15,5,9)});
  for(int i=0;i<2;i++){
   int k=i;
   var row=new DockPanel{Height=48,Margin=new Thickness(4,0,4,0)};
   var icon=DockTools.Label(i==0?"\uE706":"\uE767",19,"#B6DCFF");
   icon.FontFamily=new FontFamily("Segoe Fluent Icons");icon.Width=32;
   row.Children.Add(icon);
   var val=values[i]=DockTools.Label("…",12,"#C6DBF6");val.Width=48;val.TextAlignment=TextAlignment.Right;
   DockPanel.SetDock(val,Dock.Right);row.Children.Add(val);
   var slider=sliders[i]=new Slider{Minimum=0,Maximum=100,TickFrequency=1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,
    VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4,0,5,0),IsEnabled=false,ToolTip=i==0?"屏幕亮度":"系统音量"};
   slider.Template=SliderTemplate;
   slider.ValueChanged+=(s,e)=>{
    if(updating)return;
    values[k].Text=(int)slider.Value+"%";
    if(!slider.IsMouseCaptureWithin)Apply(k);
   };
   slider.AddHandler(Thumb.DragCompletedEvent,new DragCompletedEventHandler((s,e)=>Apply(k)));
   row.Children.Add(slider);Children.Add(row);
  }
  var footer=new DockPanel{Margin=new Thickness(3,8,3,0)};
  var sound=DockTools.Button("音频输出",()=>OpenSetting(6),30);
  DockPanel.SetDock(sound,Dock.Right);footer.Children.Add(sound);
  footer.Children.Add(DockTools.Label("右键 Wi-Fi 或蓝牙可打开设备设置",11,"#A2B8DA"));
  Children.Add(footer);
  timer.Tick+=(s,e)=>Refresh();
  panel.Loaded+=(s,e)=>{Refresh();timer.Start();};
  panel.Closed+=(s,e)=>{closed=true;timer.Stop();};
 }
 void OpenSetting(int index){
  string target=index==6?"sound":settings[index];
  panel.Close();
  Process.Start("ms-settings:"+target);
 }
 static async Task<T> Run<T>(IAsyncOperation<T> op){
  for(int attempt=0;op.Status==AsyncStatus.Started&&attempt<120;attempt++)await Task.Delay(25);
  if(op.Status!=AsyncStatus.Completed)throw new InvalidOperationException();
  return op.GetResults();
 }
 async void Activate(int index){
  if(index==5){
   string path=Path.Combine(Environment.SystemDirectory,"LiveCaptions.exe");
   if(File.Exists(path)){panel.Close();Process.Start(path);return;}
  }
  if(index>1){OpenSetting(index);return;}
  var radio=FindRadio(index);
  if(radio==null||radio.State==RadioState.Disabled){OpenSetting(index);return;}
  tiles[index].IsEnabled=false;
  try{
   var access=await Run(Radio.RequestAccessAsync());
   if(access==RadioAccessStatus.Allowed){
    var result=await Run(radio.SetStateAsync(radio.State==RadioState.On?RadioState.Off:RadioState.On));
    if(result==RadioAccessStatus.Allowed){await Task.Delay(350);Refresh();return;}
   }
   if(!closed)OpenSetting(index);
  }catch(Exception){if(!closed)OpenSetting(index);}
  finally{tiles[index].IsEnabled=true;}
 }
 Radio FindRadio(int index){
  var kind=index==0?RadioKind.WiFi:RadioKind.Bluetooth;
  return radios==null?null:radios.FirstOrDefault(r=>r.Kind==kind);
 }
 async void Refresh(){
  if(refreshing||writing||closed)return;
  refreshing=true;
  try{
   try{radios=await Run(Radio.GetRadiosAsync());}catch(Exception){radios=null;}
   if(closed)return;
   for(int i=0;i<2;i++){
    var radio=FindRadio(i);
    bool enabled=radio!=null&&radio.State==RadioState.On;
    captions[i].Text=radio==null||radio.State==RadioState.Disabled?"设置":enabled?"已开启":"已关闭";
    circles[i].Background=enabled?new RadialGradientBrush(Color.FromRgb(51,105,155),Color.FromRgb(29,49,82)):new RadialGradientBrush(Color.FromRgb(49,65,98),Color.FromRgb(19,27,44));
    captions[i].Foreground=DockTools.Ink(enabled?"#A2EDFF":"#9DB3D6");
   }
   var levels=await Task.Run(()=>new[]{ReadLevel(0),ReadLevel(1)});
   if(closed||writing)return;
   updating=true;
   for(int i=0;i<2;i++){
    if(sliders[i].IsMouseCaptureWithin)continue;
    sliders[i].IsEnabled=levels[i]>=0;
    if(levels[i]>=0)sliders[i].Value=levels[i];
    values[i].Text=levels[i]>=0?levels[i]+"%":"不可用";
   }
  }finally{refreshing=false;updating=false;}
 }
 int ReadLevel(int index){
  try{return index==0?Brightness(null):Audio(null);}
  catch(Exception){return -1;}
 }
 async void Apply(int index){
  if(updating||closed||!sliders[index].IsEnabled)return;
  if(writing){queued=index;return;}
  int value=(int)sliders[index].Value;
  writing=true;
  try{
   await Task.Run(()=>{if(index==0)Brightness(value);else Audio(value);});
   status.Text="";
  }catch(Exception){status.Text="调整失败";}
  finally{
   writing=false;
   if(queued>=0){int next=queued;queued=-1;Apply(next);}else Refresh();
  }
 }
 static int Brightness(int? value){
  string kind=value.HasValue?"WmiMonitorBrightnessMethods":"WmiMonitorBrightness";
  using(var query=new ManagementObjectSearcher(@"root\wmi","SELECT * FROM "+kind+" WHERE Active=TRUE"))
  using(var devices=query.Get()){
   foreach(ManagementObject device in devices)using(device){
    if(!value.HasValue)return Convert.ToInt32(device["CurrentBrightness"]);
    var code=device.InvokeMethod("WmiSetBrightness",new object[]{0u,(byte)value.Value});
    if(Convert.ToInt32(code)!=0)throw new InvalidOperationException();
    return value.Value;
   }
  }
  throw new InvalidOperationException();
 }
 [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]class Enumerator{}
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Endpoints{
  void EnumAudioEndpoints();
  void GetDefaultAudioEndpoint(int flow,int role,out Endpoint endpoint);
 }
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Endpoint{
  void Activate(ref Guid id,int context,IntPtr parameters,[MarshalAs(UnmanagedType.IUnknown)]out object instance);
 }
 [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Volume{
  void RegisterControlChangeNotify();
  void UnregisterControlChangeNotify();
  void GetChannelCount();
  void SetMasterVolumeLevel();
  void SetMasterVolumeLevelScalar(float value,IntPtr context);
  void GetMasterVolumeLevel();
  void GetMasterVolumeLevelScalar(out float value);
 }
 static int Audio(int? value){
  var endpoints=(Endpoints)new Enumerator();
  Endpoint endpoint=null;object raw=null;
  try{
   endpoints.GetDefaultAudioEndpoint(0,1,out endpoint);
   Guid id=typeof(Volume).GUID;
   endpoint.Activate(ref id,23,IntPtr.Zero,out raw);
   var volume=(Volume)raw;
   if(value.HasValue)volume.SetMasterVolumeLevelScalar(value.Value/100f,IntPtr.Zero);
   float level;volume.GetMasterVolumeLevelScalar(out level);
   return (int)Math.Round(level*100);
  }finally{
   if(raw!=null)Marshal.ReleaseComObject(raw);
   if(endpoint!=null)Marshal.ReleaseComObject(endpoint);
   Marshal.ReleaseComObject(endpoints);
  }
 }
}