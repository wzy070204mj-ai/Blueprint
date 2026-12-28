using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Xml.Linq;
using Forms=System.Windows.Forms;

partial class Island {
 sealed class PanelWindow : Window {
  public readonly StackPanel Body = new StackPanel();
  readonly Border shell;
  readonly RectangleGeometry shape=new RectangleGeometry();
  readonly bool side;
  SideSettings Settings{get{return this==linkPanel?linkSettings:options;}}
  readonly double baseWidth,baseHeight;
  double PanelHeight{get{return this==linkPanel?baseHeight:contentHeight;}}
  double extent,velocity,previous;
  public bool Opened { get; private set; }
  public PanelWindow(bool side,double width,double height){
   this.side=side;
   baseWidth=width;baseHeight=height;
   Title=side?"Blueprint · 控制舱":"Blueprint · 暂存岛";
   Width=width;Height=height;
   WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
   ShowInTaskbar=false;ShowActivated=false;Topmost=true;
   AllowsTransparency=true;Background=Brushes.Transparent;
   FontFamily=win.FontFamily;Foreground=Ink;UseLayoutRounding=true;
   shell=new Border{Background=Tint("#FB06070C"),CornerRadius=new CornerRadius(25),
    BorderBrush=Tint("#33BAC4E4"),BorderThickness=new Thickness(1),
    Padding=new Thickness(18,14,18,14),Child=Body,Clip=shape};
   Content=side?(UIElement)shell:new Grid{Background=Brushes.Transparent,Children={shell}};
   PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)Reveal(false);};
   Closed+=(s,e)=>CompositionTarget.Rendering-=Animate;
  }
  public void Place(){
   var bounds=SystemParameters.WorkArea;
   if(side){
    var options=Settings;
    double scale=Math.Min(options.Scale/100.0,Math.Min((bounds.Height-20)/PanelHeight,(bounds.Width-20)/baseWidth));
    Width=baseWidth*scale;Height=PanelHeight*scale;
    shell.LayoutTransform=new ScaleTransform(scale,scale);
    shell.CornerRadius=new CornerRadius(options.Radius);
    Left=options.Edge==1?bounds.Left+10:bounds.Right-Width-10;
    Top=Math.Max(bounds.Top+5,Math.Min(bounds.Bottom-Height-5,(bounds.Top+bounds.Bottom-Height)/2+options.Offset));
    Opacity=options.Opacity/100.0;
   }else{
    Left=Math.Max(0,Math.Min(SystemParameters.PrimaryScreenWidth-Width,win.Left+(win.Width-Width)/2));
    Top=win.Top+6;
   }
  }
  public void Reveal(bool show){
   if(Opened==show)return;
   Opened=show;
   if(show){
    Place();
    if(!IsVisible){extent=velocity=0;PaintPanel();Show();}
   }
   previous=clock.Elapsed.TotalSeconds;
   CompositionTarget.Rendering-=Animate;
   CompositionTarget.Rendering+=Animate;
  }
  void Animate(object sender,EventArgs e){
   double time=clock.Elapsed.TotalSeconds;
   double step=Math.Min(.05,time-previous)*(side&&Settings.Speed>0?Settings.Speed/100.0:motion);
   previous=time;
   bool moving=Spring(ref extent,ref velocity,Opened?1:0,step,Opened?20:25,Opened?.805:.91);
   PaintPanel();
   if(!moving){
    CompositionTarget.Rendering-=Animate;
    if(!Opened)Hide();
   }
  }
  void PaintPanel(){
   var f=Math.Max(.001,Math.Min(1,extent));
   double w=side?baseWidth*f:Math.Min(Width,168+(Width-168)*f);
   double h=side?PanelHeight*(.82+.18*f):Height*f;
   bool left=side&&Settings.Edge==1;
   shape.Rect=new Rect(side?(left?0:baseWidth-w):(Width-w)/2,side?(PanelHeight-h)/2:0,w,h);
   shape.RadiusX=shape.RadiusY=Math.Min(side?Settings.Radius:25,h*.5);
   if(side)shell.RenderTransform=new TranslateTransform((left?-1:1)*(1-extent)*baseWidth*.78,0);
   Body.Opacity=Smooth(.12,.84,f);
   shell.Opacity=Smooth(0,.38,f);
   shell.IsHitTestVisible=Opened;
  }
 }
 static Brush Tint(string color){return (Brush)new BrushConverter().ConvertFromString(color);}
 static readonly Brush Ink=Tint("#EFF2FF"),Muted=Tint("#AFB7CE"),Blue=Tint("#A4AEFF"),Tile=Tint("#212434");
 static TextBlock Label(string text,double size=13,Brush color=null){
  return new TextBlock{Text=text,FontSize=size,Foreground=color??Ink,VerticalAlignment=VerticalAlignment.Center,
   TextTrimming=TextTrimming.CharacterEllipsis};
 }
 static Button ActionButton(string text,Action click,double width=0,bool icon=false){
  var button=new Button{Content=text,FontSize=icon?16:13,Height=34,Background=Tile,Foreground=Ink,
   FontFamily=icon?new FontFamily("Segoe Fluent Icons"):win.FontFamily,Cursor=Cursors.Hand,
   Margin=new Thickness(0,0,6,0),Focusable=false,BorderThickness=new Thickness(0)};
  if(width>0)button.Width=width;
  var border=new FrameworkElementFactory(typeof(Border));
  border.SetValue(Border.CornerRadiusProperty,new CornerRadius(icon?20:12));
  border.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=System.Windows.Data.RelativeSource.TemplatedParent});
  var presenter=new FrameworkElementFactory(typeof(ContentPresenter));
  presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
  presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
  border.AppendChild(presenter);
  button.Template=new ControlTemplate(typeof(Button)){VisualTree=border};
  button.MouseEnter+=(s,e)=>button.Opacity=.75;
  button.MouseLeave+=(s,e)=>button.Opacity=1;
  if(click!=null)button.Click+=(s,e)=>click();
  return button;
 }
 static DockPanel Row(PanelWindow window,double height,params UIElement[] children){
  var row=new DockPanel{Height=height};
  foreach(var child in children)row.Children.Add(child);
  window.Body.Children.Add(row);
  return row;
 }
 static void Right(UIElement child){DockPanel.SetDock(child,Dock.Right);}
 static PanelWindow shelf,side;
 static TextBlock shelfTitle,dropHint,sideTime,sideMedia,sideBattery,sideStatus;
 static StackPanel items;
 static Button shelfButton,playButton,focusButton;
 static readonly List<string> paths=new List<string>();
 static readonly string shelfFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Stash.xml");
 static bool draggingOut,overFiles,peek,holdSide;
 static DateTime shelfUntil,sideUntil,edgeSince;
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
 static SideSettings options;
 static double contentHeight=480;
 static DateTime settingsStamp,previewStamp,nextSettingsCheck;
 static Button pin;
 static void PanelInit(ContextMenu menu){
  options=SideSettings.Load();
  settingsStamp=File.GetLastWriteTimeUtc(SideSettings.FileName);
  previewStamp=File.GetLastWriteTimeUtc(SideSettings.Preview);
  shelf=new PanelWindow(false,410,244);
  side=new PanelWindow(true,332,480);
  BuildShelf();BuildSide();
  InitLink(menu);
  side.IsVisibleChanged+=(s,e)=>{if(!side.IsVisible){holdSide=false;pin.Foreground=Ink;HidePreview();}};
  var open=new MenuItem{Header="暂存岛"};
  open.Click+=(s,e)=>OpenShelf();
  var controls=new MenuItem{Header="侧边控制舱"};
  controls.Click+=(s,e)=>OpenSide();
  menu.Items.Insert(0,controls);menu.Items.Insert(0,open);
  foreach(var name in new[]{"暂存岛","侧边控制舱"}){
   var option=new MenuItem{Header="启用"+name,IsCheckable=true};
   string path=Path.Combine(directory,name=="暂存岛"?"stash.off":"side.off");
   option.IsChecked=!File.Exists(path);
   menu.Opened+=(s,e)=>option.IsChecked=!File.Exists(path);
   option.Click+=(s,e)=>{
    if(option.IsChecked)File.Delete(path);
    else{
     File.WriteAllText(path,"1");
     (name=="暂存岛"?shelf:side).Reveal(false);
    }
   };
   menu.Items.Insert(2,option);
  }
  menu.Items.Insert(5,new Separator());
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(32)};
  timer.Tick+=(s,e)=>PanelTick();
  timer.Start();
  win.Closed+=(s,e)=>{timer.Stop();shelf.Close();side.Close();linkPanel.Close();};
 }
 static bool StashOn(){return !File.Exists(Path.Combine(directory,"stash.off"));}
 static bool previewing;
 static bool SideOn(){return SideSettings.Enabled;}
 static void OpenShelf(){
  if(!StashOn())return;
  CloseInbox();
  peek=false;
  shelfUntil=DateTime.Now.AddSeconds(4);
  shelf.Reveal(true);
 }
 static void OpenSide(){
  if(!SideOn()||options.Desktop&&!OnDesktop()&&!previewing)return;
  if(linkPanel.Opened&&linkSettings.Edge%2==options.Edge%2)linkPanel.Reveal(false);
  sideUntil=DateTime.Now.AddSeconds(3);
  side.Reveal(true);
  UpdateSide();
 }
 static void PanelTick(){
  var now=DateTime.Now;
  if(now>=nextSettingsCheck){
   nextSettingsCheck=now.AddMilliseconds(160);
   try{
    var stamp=File.GetLastWriteTimeUtc(SideSettings.FileName);
    if(stamp!=settingsStamp){
     options=SideSettings.Load();
     settingsStamp=stamp;
     BuildSide();
     if(side.Opened){side.Place();sideUntil=now.AddSeconds(3);UpdateSide();}
    }
    var request=File.GetLastWriteTimeUtc(SideSettings.Preview);
    if(request!=previewStamp){
     previewStamp=request;
     if(File.Exists(SideSettings.Preview)){previewing=!side.Opened;OpenSide();sideUntil=now.AddSeconds(8);}
    }
   }catch(IOException){}
  }
  var cursor=Forms.Cursor.Position;
  var screen=Forms.Screen.PrimaryScreen.Bounds;
  bool down=(GetAsyncKeyState(1)&0x8000)!=0;
  bool available=!fullMode&&(!hide||displayMode==2)&&!talking&&!ringing;
  LinkTick(now,cursor,screen,down,available);
  if(!available){
   edgeSince=DateTime.MinValue;
   if(!draggingOut)shelf.Reveal(false);
   side.Reveal(false);
   return;
  }
  if(shelf.Opened&&!draggingOut){
   if(overFiles&&down||shelf.IsMouseOver)
    shelfUntil=now.AddMilliseconds(380);
   if(!down&&peek||now>shelfUntil){
    peek=false;
    overFiles=false;
    shelf.Reveal(false);
   }
  }
  if(!side.Opened)previewing=false;
  if(!SideOn()||options.Desktop&&!OnDesktop()&&!side.IsActive&&!previewing){
   side.Reveal(false);edgeSince=DateTime.MinValue;return;
  }
  bool edge=(options.Edge==0?cursor.X>=screen.Right-2&&cursor.X<screen.Right:
   options.Edge==1&&cursor.X>=screen.Left&&cursor.X<screen.Left+2)
   &&Math.Abs(cursor.Y-screen.Top-screen.Height/2)<screen.Height*.26;
  if(!edge||down)edgeSince=DateTime.MinValue;
  else if(edgeSince==DateTime.MinValue)edgeSince=now;
  else if(!side.Opened&&(!linkPanel.Opened||linkSettings.Edge%2!=options.Edge%2)&&now-edgeSince>TimeSpan.FromMilliseconds(options.Delay))OpenSide();
  if(side.Opened){
   if(side.IsMouseOver||edge||holdSide||holdWeather){
    previewing=false;
    sideUntil=now.AddMilliseconds(options.Leave);
   }
   if((options.AutoHide||previewing)&&now>sideUntil)side.Reveal(false);
  }
 }
 static void BuildShelf(){
  try{
   if(File.Exists(shelfFile))paths.AddRange(XElement.Load(shelfFile).Elements("path").Select(x=>x.Value).Distinct(StringComparer.OrdinalIgnoreCase));
  }catch(IOException){}catch(System.Xml.XmlException){}
  var close=ActionButton("\uE8BB",()=>shelf.Reveal(false),30,true);Right(close);
  var clear=ActionButton("清空",()=>{paths.Clear();SaveShelf();},54);Right(clear);
  shelfTitle=Label("",16);shelfTitle.FontWeight=FontWeights.SemiBold;
  Row(shelf,36,close,clear,shelfTitle);
  items=new StackPanel();
  shelf.Body.Children.Add(new ScrollViewer{Content=items,Height=145,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
  dropHint=Label("",12,Muted);
  Row(shelf,32,dropHint);
  foreach(var target in new[]{win,(Window)shelf}){
   target.AllowDrop=true;
   target.PreviewDragOver+=CheckDrop;
   target.PreviewDragEnter+=CheckDrop;
   target.PreviewDragLeave+=(s,e)=>{overFiles=false;dropHint.Text="拖出复制   ·   点击 × 移除记录";};
   target.PreviewDrop+=ReceiveDrop;
  }
  RedrawShelf();
 }
 static void ReceiveDrop(object sender,DragEventArgs e){
   overFiles=false;
   if(StashOn()&&e.AllowedEffects.HasFlag(DragDropEffects.Copy)&&AcceptFiles(e.Data)){
    e.Effects=DragDropEffects.Copy;
    OpenShelf();
   }else e.Effects=DragDropEffects.None;
   e.Handled=true;
 }
 static void CheckDrop(object sender,DragEventArgs e){
  overFiles=StashOn()&&!draggingOut&&e.Data.GetDataPresent(DataFormats.FileDrop)&&e.AllowedEffects.HasFlag(DragDropEffects.Copy);
  e.Effects=overFiles?DragDropEffects.Copy:DragDropEffects.None;
  if(overFiles){
   dropHint.Text="松开鼠标，暂存文件和文件夹";
   if(!shelf.Opened){peek=true;shelfUntil=DateTime.Now.AddMilliseconds(450);shelf.Reveal(true);}
  }
  e.Handled=true;
 }
 static bool AcceptFiles(IDataObject data){
  if(draggingOut||!data.GetDataPresent(DataFormats.FileDrop))return false;
  var files=data.GetData(DataFormats.FileDrop) as string[];
  if(files==null||files.Length==0)return false;
  var valid=files.Where(file=>!String.IsNullOrEmpty(file)&&Path.IsPathRooted(file)).ToArray();
  if(valid.Length==0)return false;
  foreach(var file in valid.Reverse()){
   paths.RemoveAll(x=>String.Equals(x,file,StringComparison.OrdinalIgnoreCase));
   paths.Insert(0,file);
  }
  SaveShelf();
  return true;
 }
 static void SaveShelf(){
  RedrawShelf();
  try{
   var tmp=shelfFile+".tmp";
   new XElement("stash",paths.Select(x=>new XElement("path",x))).Save(tmp);
   if(File.Exists(shelfFile))File.Replace(tmp,shelfFile,null);
   else File.Move(tmp,shelfFile);
  }catch(Exception){dropHint.Text="暂存已更新，保存到磁盘失败";}
 }
 static void RedrawShelf(){
  shelfTitle.Text="暂存岛   "+paths.Count;
  if(shelfButton!=null)shelfButton.Content="暂存区  "+paths.Count;
  items.Children.Clear();
  dropHint.Text="拖出复制   ·   点击 × 移除记录";
  if(paths.Count==0)items.Children.Add(new TextBlock{Text="拖入文件或文件夹",FontSize=15,Foreground=Blue,TextAlignment=TextAlignment.Center,Margin=new Thickness(0,51,0,0)});
  foreach(string path in paths){
   var remove=ActionButton("\uE8BB",()=>{paths.Remove(path);SaveShelf();},28,true);
   remove.Height=28;Right(remove);
   var title=Label(Path.GetFileName(path.TrimEnd('\\')),13);
   var row=new DockPanel{Height=42,Background=Tint("#161927"),Margin=new Thickness(0,4,0,0),ToolTip=path,Cursor=Cursors.Hand};
   row.Children.Add(remove);
   var icon=Label(Directory.Exists(path)?"\uE8B7":"\uE8A5",16,Blue);
   icon.FontFamily=new FontFamily("Segoe Fluent Icons");icon.Margin=new Thickness(12,0,10,0);
   row.Children.Add(icon);row.Children.Add(title);
   items.Children.Add(row);
   Point startPoint=new Point();
   bool armed=false;
   row.MouseLeftButtonDown+=(s,e)=>{
    startPoint=e.GetPosition(row);
    armed=!remove.IsMouseOver&&row.CaptureMouse();
   };
   row.MouseLeftButtonUp+=(s,e)=>row.ReleaseMouseCapture();
   row.LostMouseCapture+=(s,e)=>armed=false;
   row.MouseMove+=(s,e)=>{
    if(!armed||e.LeftButton!=MouseButtonState.Pressed||remove.IsMouseOver||(e.GetPosition(row)-startPoint).Length<6)return;
    row.ReleaseMouseCapture();
    if(!File.Exists(path)&&!Directory.Exists(path)){dropHint.Text="原文件已移动或不可用";return;}
    draggingOut=true;
    try{
     DragDrop.DoDragDrop(row,new DataObject(DataFormats.FileDrop,new[]{path}),DragDropEffects.Copy);
    }finally{draggingOut=false;shelfUntil=DateTime.Now.AddMilliseconds(500);}
   };
  }
 }


 static readonly TextBlock[] readings=new TextBlock[3];
 static readonly Border[] meters=new Border[3];
 static string cpuText="—",ramText="—",gpuText="—";
 static DateTime nextGpu;
 static bool gpuBusy;
 [DllImport("nvml.dll",EntryPoint="nvmlInit_v2")]static extern int InitGpu();
 [DllImport("nvml.dll",EntryPoint="nvmlDeviceGetHandleByIndex_v2")]static extern int GetDevice(uint i,out IntPtr handle);
 [DllImport("nvml.dll",EntryPoint="nvmlDeviceGetUtilizationRates")]static extern int GetUsage(IntPtr handle,out long usage);
 [DllImport("nvml.dll",EntryPoint="nvmlShutdown")]static extern int ShutdownGpu();
 static string Gpu(){
  try{
   if(InitGpu()!=0)return "—";
   try{
    IntPtr handle;long usage;
    return GetDevice(0,out handle)==0&&GetUsage(handle,out usage)==0?(uint)usage+"%":"—";
   }finally{ShutdownGpu();}
  }catch{return "—";}
 }
 static void BuildSide(){
  HidePreview();
  side.Body.Children.Clear();
  var accent=Tint(SideSettings.Accents[options.Accent]);
  var close=ActionButton("\uE8BB",()=>side.Reveal(false),30,true);Right(close);
  pin=ActionButton("\uE718",null,30,true);Right(pin);
  pin.ToolTip="固定控制舱";
  pin.Foreground=holdSide?accent:Ink;
  pin.Click+=(s,e)=>{holdSide=!holdSide;pin.Foreground=holdSide?accent:Ink;};
  sideTime=Label("",23);sideTime.FontWeight=FontWeights.SemiBold;
  Row(side,39,close,pin,sideTime);
  var modules=new UIElement[SideSettings.Names.Length];
  var weatherRow=new DockPanel{Height=38};
  weather=Label(DesktopSignals.WeatherSummary(),13,Muted);
  if(weather.Text=="")weather.Text="设置城市";
  var edit=ActionButton("天气",EditCity,58);
  Right(edit);
  weatherRow.Children.Add(edit);
  weatherRow.Children.Add(weather);
  modules[0]=weatherRow;
  sideMedia=Label("",14);
  var play=playButton=ActionButton("\uE768",()=>Control("Toggle"),48,true);
  play.Background=accent;play.Foreground=Tint("#10152C");
  var media=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Height=38};
  media.Children.Add(ActionButton("\uE892",()=>Control("Prev"),38,true));
  media.Children.Add(play);media.Children.Add(ActionButton("\uE893",()=>Control("Next"),38,true));
  modules[1]=new StackPanel{Height=72,Children={new Border{Height=34,Child=sideMedia},media}};
  for(int i=0;i<3;i++){
   var name=Label(SideSettings.Names[i+2],13,Muted);name.Width=52;
   var value=readings[i]=Label("—",13);value.Width=46;value.TextAlignment=TextAlignment.Right;Right(value);
   var fill=meters[i]=new Border{Background=accent,CornerRadius=new CornerRadius(3),HorizontalAlignment=HorizontalAlignment.Left,Width=0};
   var track=new Border{Height=5,Background=Tint("#303246"),CornerRadius=new CornerRadius(3),Child=fill};
   modules[i+2]=new DockPanel{Height=29,Children={name,value,track}};
  }
  sideBattery=Label("",13,Muted);
  modules[5]=new Border{Height=38,Child=sideBattery};
  modules[6]=ActionButton("剪贴板",ReadClipboard);
  modules[7]=shelfButton=ActionButton("暂存区  "+paths.Count,OpenShelf);
  modules[8]=focusButton=ActionButton("",Focus);
  modules[9]=ActionButton("AI 对话",()=>Launch("BlueChat.exe",SelectedModel()));
  modules[10]=ActionButton("记事与闹钟",()=>Launch("BlueNotes.exe",""));
  modules[11]=ActionButton("控制中心",()=>Launch("Blueprint.exe","side"));
  modules[12]=ActionButton("设备中心",OpenLink);
  UniformGrid buttons=null;
  foreach(int id in options.Order){
   if(options.Hidden.Contains(id))continue;
   if(id<6){
    buttons=null;
    side.Body.Children.Add(modules[id]);
   }else{
    if(buttons==null){
     buttons=new UniformGrid{Columns=2,Margin=new Thickness(0,5,0,0)};
     side.Body.Children.Add(buttons);
    }
    ((Button)modules[id]).Margin=new Thickness(0,0,6,7);
    buttons.Children.Add(modules[id]);
   }
  }
  sideStatus=Label("",12,Muted);
  Row(side,28,sideStatus);
  side.Body.Measure(new Size(294,Double.PositiveInfinity));
  contentHeight=side.Body.DesiredSize.Height+30;
  FocusTick();
 }
 static string SelectedModel(){
  string file=Path.Combine(directory,"model");
  return File.Exists(file)?File.ReadAllText(file).Trim():"";
 }
 static void Launch(string app,string arg){
  try{
   Process.Start(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,app),arg);
   side.Reveal(false);
  }catch(Exception ex){sideStatus.Text=ex.Message;}
 }
 static async void UpdateSide(){
  if(side==null||!side.Opened)return;
  sideTime.Text=DateTime.Now.ToString("HH:mm");
  sideMedia.Text=hasMedia?Txt("TitleLine").Text:"媒体中心";
  playButton.Content=playing?"\uE769":"\uE768";
  var power=Forms.SystemInformation.PowerStatus;
  int left=power.BatteryLifeRemaining;
  sideBattery.Text="电量  "+battery+(power.PowerLineStatus==Forms.PowerLineStatus.Online?"    已接电源":
   left>=3600?String.Format("    预计续航  {0} 小时 {1} 分",left/3600,left/60%60):
   left>0?"    预计续航  "+Math.Ceiling(left/60.0)+" 分钟":"    使用电池");
  shelfButton.IsEnabled=StashOn();
  string[] data={cpuText,gpuText,ramText};
  for(int i=0;i<3;i++){
   readings[i].Text=data[i];
   int value;
   meters[i].Width=int.TryParse(data[i].TrimEnd('%'),out value)?Math.Min(1,Math.Max(0,value/100.0))*190:0;
  }
  if(!options.Hidden.Contains(3)&&!gpuBusy&&DateTime.Now>=nextGpu){
   gpuBusy=true;
   nextGpu=DateTime.Now.AddSeconds(3);
   gpuText=await Task.Run(()=>Gpu());
   gpuBusy=false;
  }
 }
 static DateTime focusEnd;
 static void Focus(){
  if(focusEnd==DateTime.MinValue){
   focusEnd=DateTime.Now.AddMinutes(options.Minutes);
   sideStatus.Text="专注中   ·   再次点击结束";
  }else{
   focusEnd=DateTime.MinValue;
   sideStatus.Text="专注已结束";
  }
  FocusTick();
 }
 static void FocusTick(){
  if(focusButton==null)return;
  if(focusEnd!=DateTime.MinValue&&DateTime.Now>=focusEnd){
   focusEnd=DateTime.MinValue;
   sideStatus.Text="专注时间到";
   if(!talking&&!ringing)Alert("专注时间到","休息一下吧","\uE823",true,4200,true);
   if(options.Sound)System.Media.SystemSounds.Exclamation.Play();
  }
  focusButton.Content=focusEnd==DateTime.MinValue?"专注 "+options.Minutes+" 分钟":"专注  "+Format((focusEnd-DateTime.Now).TotalSeconds);
 }
 static Border preview;
 static void HidePreview(){
  if(preview!=null)side.Body.Children.Remove(preview);
  preview=null;
 }
 static void ReadClipboard(){
  HidePreview();
  try{
   if(Clipboard.ContainsFileDropList()){
    if(!StashOn()){sideStatus.Text="请先启用暂存岛";return;}
    AcceptFiles(Clipboard.GetDataObject());
    OpenShelf();
    return;
   }
   UIElement value;
   if(Clipboard.ContainsImage())value=new Image{Source=Clipboard.GetImage(),Stretch=Stretch.Uniform};
   else if(Clipboard.ContainsText()){
    var text=Clipboard.GetText();
    value=new TextBlock{Text=text.Substring(0,Math.Min(4000,text.Length)),TextWrapping=TextWrapping.Wrap,FontSize=14};
   }else{sideStatus.Text="剪贴板暂无可预览的内容";return;}
   var dismiss=ActionButton("关闭预览",HidePreview);
   var body=new DockPanel();
   DockPanel.SetDock(dismiss,Dock.Bottom);
   body.Children.Add(dismiss);
   body.Children.Add(new ScrollViewer{Content=value,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
   preview=new Border{Background=Tint("#191D2E"),Padding=new Thickness(14),CornerRadius=new CornerRadius(18),Height=Math.Max(90,contentHeight-82),Child=body};
  side.Body.Children.Add(preview);
  preview.Margin=new Thickness(0,52-contentHeight,0,0);
   Panel.SetZIndex(preview,5);
  }catch(Exception){sideStatus.Text="剪贴板忙，请稍后重试";}
 }


 static TextBlock weather;
 static string cityFile{get{return Path.Combine(directory,"weather.city");}}
 static void EditCity(){
  var input=new TextBox{Text=File.Exists(cityFile)?File.ReadAllText(cityFile):"",MaxLength=40,
   Background=Tile,Foreground=Ink,BorderThickness=new Thickness(0),FontSize=14,Padding=new Thickness(10,7,0,0)};
  var form=new StackPanel();
  form.Children.Add(Label("城市名称",16));
  form.Children.Add(new TextBlock{Text="使用 Open-Meteo 查询天气。留空保存可关闭。",Foreground=Muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,12)});
  form.Children.Add(input);
  var dialog=new Window{Title="天气设置",Owner=side,Width=320,Height=208,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,
   WindowStyle=WindowStyle.None,Background=Tint("#101321"),Foreground=Ink,FontFamily=win.FontFamily,Content=new Border{Padding=new Thickness(18),Child=form}};
  var row=new DockPanel{Margin=new Thickness(0,12,0,0)};
  var cancel=ActionButton("取消",()=>dialog.Close(),90);
  cancel.IsCancel=true;
  row.Children.Add(cancel);
  var save=ActionButton("保存",()=>dialog.DialogResult=true);
  save.IsDefault=true;row.Children.Add(save);
  form.Children.Add(row);
  dialog.Loaded+=(s,e)=>input.Focus();
  holdWeather=true;
  try{
   if(dialog.ShowDialog()==true){
    File.WriteAllText(cityFile,input.Text.Trim());
    nextForecast=DateTime.MinValue;
    RefreshWeather();
   }
  }finally{holdWeather=false;}
 }
 static bool holdWeather;
}
