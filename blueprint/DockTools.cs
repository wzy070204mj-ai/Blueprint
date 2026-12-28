using System;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Threading;

internal sealed class DockTools {
 const int Start=0,Minimized=1,Hidden=2,Quick=3;
 internal static readonly string[] Names={"开始菜单","最小化窗口","隐藏图标","快捷控制"};
 static readonly string[] Shapes={
  "M3,3 H10 V10 H3 Z M14,3 H21 V10 H14 Z M3,14 H10 V21 H3 Z M14,14 H21 V21 H14 Z",
  "M4,4 H20 V15 H4 Z M8,20 H16 M12,8 V12 M9,10 L12,13 L15,10",
  "M4,7 L12,15 L20,7 M7,16 L12,21 L17,16",
  "M3,7 H8 M13,7 H21 M3,17 H12 M17,17 H21 M8,7 A2.5,2.5 0 1 0 13,7 A2.5,2.5 0 1 0 8,7 M12,17 A2.5,2.5 0 1 0 17,17 A2.5,2.5 0 1 0 12,17"
 };
 internal static Brush Ink(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
 internal static Image Icon(int index,double size){
  var drawing=new DrawingGroup();
  using(var dc=drawing.Open()){
   dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,32,32));
   dc.PushTransform(new TranslateTransform(4,4));
   var colors=new[]{"#91CEFF","#A8A5FF","#C7A9FB","#73DDEB"};
   var line=new Pen(new LinearGradientBrush(Colors.White,((SolidColorBrush)Ink(colors[index])).Color,82),2.1){
    StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
   dc.DrawGeometry(index==Start?line.Brush:null,line,Geometry.Parse(Shapes[index]));
   dc.Pop();
  }
  drawing.Freeze();
  return new Image{Width=size,Height=size,Source=new DrawingImage(drawing),IsHitTestVisible=false};
 }
 internal static TextBlock Label(string text,int size=13,string color="#E9F2FF"){
  return new TextBlock{Text=text,FontSize=size,Foreground=Ink(color),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
 }
 internal static Button Button(object content,Action click,int height=34){
  var button=new Button{Content=content,Height=height,Cursor=Cursors.Hand,Background=Ink("#26334B"),Foreground=Ink("#EDF7FF"),
   BorderThickness=new Thickness(0),Margin=new Thickness(3),Padding=new Thickness(10,0,10,0),RenderTransformOrigin=new Point(.5,.5)};
  var frame=new FrameworkElementFactory(typeof(Border));
  frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(13));
  frame.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=System.Windows.Data.RelativeSource.TemplatedParent});
  var holder=new FrameworkElementFactory(typeof(ContentPresenter));
  holder.SetValue(FrameworkElement.MarginProperty,new Thickness(9,0,9,0));
  holder.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
  holder.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
  frame.AppendChild(holder);
  button.Template=new ControlTemplate(typeof(Button)){VisualTree=frame};
  var scale=new ScaleTransform();button.RenderTransform=scale;
  Action<double> animate=v=>{
   var motion=new DoubleAnimation(v,TimeSpan.FromMilliseconds(210)){EasingFunction=new BackEase{Amplitude=.38,EasingMode=EasingMode.EaseOut}};
   scale.BeginAnimation(ScaleTransform.ScaleXProperty,motion);scale.BeginAnimation(ScaleTransform.ScaleYProperty,motion);
  };
  button.MouseEnter+=(s,e)=>animate(1.035);
  button.MouseLeave+=(s,e)=>animate(1);
  button.PreviewMouseLeftButtonDown+=(s,e)=>animate(.95);
  button.PreviewMouseLeftButtonUp+=(s,e)=>animate(1.035);
  button.Click+=(s,e)=>click();
  return button;
 }
 sealed class Entry{
  public IntPtr Handle;
  public int Pid;
  public string Title,App;
  public ImageSource Icon;
  public bool Valid(){
   int id;GetWindowThreadProcessId(Handle,out id);
   return id==Pid&&id!=0;
  }
 }
 delegate bool Callback(IntPtr handle,IntPtr param);
 [DllImport("user32.dll")]static extern bool EnumWindows(Callback cb,IntPtr data);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr handle);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr handle);
 [DllImport("user32.dll")]static extern bool IsWindowEnabled(IntPtr handle);
 [DllImport("user32.dll")]static extern IntPtr GetSystemMenu(IntPtr handle,bool revert);
 [DllImport("user32.dll")]static extern uint GetMenuState(IntPtr menu,uint id,uint flags);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetMenuString(IntPtr menu,uint id,StringBuilder label,int size,uint flags);
 [DllImport("user32.dll")]static extern bool PostMessage(IntPtr handle,uint message,IntPtr wparam,IntPtr lparam);
 const uint CloseCommand=0xF060;
 static bool CanClose(Entry item){
  if(!item.Valid()||!IsWindowVisible(item.Handle)||!IsIconic(item.Handle)||!IsWindowEnabled(item.Handle))return false;
  var title=new StringBuilder(512);
  if(GetWindowText(item.Handle,title,title.Capacity)==0||title.ToString()!=item.Title)return false;
  var menu=GetSystemMenu(item.Handle,false);
  if(menu==IntPtr.Zero)return false;
  uint state=GetMenuState(menu,CloseCommand,0);
  if(state==UInt32.MaxValue||(state&0x83)!=0)return false;
  var label=new StringBuilder(96);
  if(GetMenuString(menu,CloseCommand,label,label.Capacity,0)==0)return false;
  var text=label.ToString().Split('\t')[0].Replace("&","").Trim();
  return text=="关闭"||text=="关闭(C)"||text.Equals("Close",StringComparison.OrdinalIgnoreCase);
 }
 static bool RequestClose(Entry item){
  return CanClose(item)&&PostMessage(item.Handle,0x0010,IntPtr.Zero,IntPtr.Zero);
 }
 [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr handle,int command);
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr handle);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr handle,out int pid);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr handle,StringBuilder buffer,int size);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr handle,StringBuilder buffer,int size);
 [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr handle,int index);
 [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr handle,uint type);
 [DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr handle,int attr,out int value,int size);
 [DllImport("user32.dll")]static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr wp,IntPtr lp,uint flags,uint ms,out IntPtr value);
 [DllImport("user32.dll",EntryPoint="GetClassLongPtrW")]static extern IntPtr GetClassLongPtr(IntPtr h,int index);
 static ImageSource WindowIcon(IntPtr handle,Process process){
  try{
   IntPtr icon;
   SendMessageTimeout(handle,0x7f,new IntPtr(1),IntPtr.Zero,2,60,out icon);
   if(icon==IntPtr.Zero)icon=GetClassLongPtr(handle,-14);
   if(icon!=IntPtr.Zero)return Imaging.CreateBitmapSourceFromHIcon(icon,Int32Rect.Empty,BitmapSizeOptions.FromWidthAndHeight(40,40));
   using(var art=System.Drawing.Icon.ExtractAssociatedIcon(process.MainModule.FileName)){
    if(art!=null)return Imaging.CreateBitmapSourceFromHIcon(art.Handle,Int32Rect.Empty,BitmapSizeOptions.FromWidthAndHeight(40,40));
   }
  }catch(Exception){}
  return null;
 }
 int generation;
 readonly Window dock;
 Window panel;
 int mode;

 TextBlock count;
 internal DockTools(Window parent){
  dock=parent;
  dock.Closed+=(s,e)=>{
   if(panel!=null)panel.Close();
   generation++;
  };
 }
 List<Entry> Windows(){
  var result=new List<Entry>();
  EnumWindows((handle,data)=>{
   if(!IsWindowVisible(handle)||!IsIconic(handle))return true;
   int style=GetWindowLong(handle,-20),cloaked;
   if((style&0x80)!=0||(style&0x08000000)!=0)return true;
   if(GetWindow(handle,4)!=IntPtr.Zero&&(style&0x40000)==0)return true;
   if(DwmGetWindowAttribute(handle,14,out cloaked,4)==0&&cloaked!=0)return true;
   var buffer=new StringBuilder(512);
   GetClassName(handle,buffer,buffer.Capacity);
   if(buffer.ToString()=="Progman"||buffer.ToString()=="WorkerW"||buffer.ToString()=="Shell_TrayWnd")return true;
   if(GetWindowText(handle,buffer,buffer.Capacity)==0)return true;
   int pid;GetWindowThreadProcessId(handle,out pid);
   try{
    using(var process=Process.GetProcessById(pid)){
     if(process.Id==Process.GetCurrentProcess().Id||process.ProcessName=="BluePet"||process.ProcessName=="BlueIsland"||process.ProcessName=="BluePulse"||process.ProcessName=="BlueClock"||process.ProcessName=="BlueWallpaper")return true;

     result.Add(new Entry{Handle=handle,Pid=pid,Title=buffer.ToString(),App=process.ProcessName,Icon=WindowIcon(handle,process)});
    }
   }catch(ArgumentException){}catch(InvalidOperationException){}
   return true;
  },IntPtr.Zero);
  return result;
 }
 void Restore(Entry item){
  if(!item.Valid())return;
  if(IsIconic(item.Handle))ShowWindowAsync(item.Handle,9);
  SetForegroundWindow(item.Handle);
 }
 internal async void Open(int index,Point anchor){
  int serial=++generation;
  if(panel!=null){
   if(index==mode){panel.Close();return;}
   panel.Close();
  }
  if(index==Start){TrayItems.Start();return;}
  mode=index;
  List<DockOrbit.Item> data=null;
  if(index==Hidden){
   data=await TrayItems.Collect();
   if(serial!=generation||!dock.IsVisible)return;
  }
  if(index==Minimized){
   data=Windows().Select(item=>new DockOrbit.Item{
    Title=item.Title,Detail=item.Title,Subtitle=item.App,Icon=item.Icon,Open=()=>Restore(item),
    CanClose=()=>CanClose(item),Close=()=>RequestClose(item)
   }).ToList();
  }
  var area=SystemParameters.WorkArea;
  var scale=PresentationSource.FromVisual(dock).CompositionTarget.TransformFromDevice;
  anchor=scale.Transform(anchor);
  var view=new Window{Title="Blueprint · "+Names[index],Width=index==Quick?420:540,Height=index==Quick?472:615,
   WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,AllowsTransparency=true,Background=Brushes.Transparent,
   ShowInTaskbar=false,Topmost=true,FontFamily=new FontFamily("Microsoft YaHei UI")};
  panel=view;
  double fit=Math.Min(1,Math.Min((area.Width-16)/view.Width,(area.Height-16)/view.Height));
  view.Width*=fit;view.Height*=fit;
  view.Left=Math.Max(area.Left+8,Math.Min(area.Right-view.Width-8,anchor.X-view.Width/2));
  view.Top=Math.Max(area.Top+8,anchor.Y-view.Height-10);
  var root=new DockPanel();
  var shell=new Border{CornerRadius=new CornerRadius(26),BorderBrush=Ink("#52678EBE"),BorderThickness=new Thickness(1),
   Padding=new Thickness(17,13,17,17),Background=new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#FA202D49"),(Color)ColorConverter.ConvertFromString("#FA101624"),70),Child=root};
  shell.LayoutTransform=new ScaleTransform(fit,fit);
  view.Content=shell;
  var head=new DockPanel{Margin=new Thickness(4,0,0,10)};
  var close=Button("×",()=>view.Close(),30);close.Width=32;close.FontSize=18;
  DockPanel.SetDock(close,Dock.Right);head.Children.Add(close);
  count=Label("",12,"#A5C9ED");count.Margin=new Thickness(0,0,10,0);DockPanel.SetDock(count,Dock.Right);head.Children.Add(count);
  var label=Label(Names[index],18);label.FontWeight=FontWeights.SemiBold;head.Children.Add(label);
  DockPanel.SetDock(head,Dock.Top);root.Children.Add(head);
  if(index==Quick)root.Children.Add(new QuickControls(view,count));
  else root.Children.Add(new DockOrbit(view,index,data,count));
  view.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)view.Close();};
  view.Deactivated+=(s,e)=>view.Dispatcher.BeginInvoke(new Action(()=>{
   if(panel==view&&view.IsVisible&&!view.IsActive)view.Close();
  }));
  view.Closed+=(s,e)=>{if(panel==view)panel=null;};
  RiseWindow.Attach(view);
  view.Show();view.Activate();
 }
}