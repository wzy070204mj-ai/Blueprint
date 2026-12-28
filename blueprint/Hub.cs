using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Collections.Generic;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
class Hub {
 [StructLayout(LayoutKind.Sequential)]struct SZ{public int x,y;}
 [ComImport,Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ImageFactory{[PreserveSig]int GetImage(SZ size,int flags,out IntPtr h);}
 [DllImport("shell32.dll",PreserveSig=false)]static extern void SHGetIDListFromObject([MarshalAs(UnmanagedType.IUnknown)] object item,out IntPtr id);
 [DllImport("shell32.dll",PreserveSig=false)]static extern void SHCreateItemFromIDList(IntPtr p,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out ImageFactory item);
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]static extern void SHCreateItemFromParsingName(string p,IntPtr bind,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out ImageFactory item);
 [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr h);
 static BitmapSource ReadIcon(IntPtr id,string path){
  IntPtr h=IntPtr.Zero;ImageFactory item=null;
  try{Guid g=typeof(ImageFactory).GUID;
   if(id!=IntPtr.Zero)SHCreateItemFromIDList(id,ref g,out item);else SHCreateItemFromParsingName(path,IntPtr.Zero,ref g,out item);
   if(item.GetImage(new SZ{x=96,y=96},4,out h)==0&&h!=IntPtr.Zero){
    var img=Imaging.CreateBitmapSourceFromHBitmap(h,IntPtr.Zero,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());img.Freeze();return img;}
  }catch{}finally{if(h!=IntPtr.Zero)DeleteObject(h);if(item!=null)Marshal.ReleaseComObject(item);}
  return null;
 }
 class Entry{public string Name,Path;public object ShellItem;public bool Folder;public Button Tile;public IntPtr Id;public Image Image;public TextBlock Glyph;}
 static Window w;static TextBox query;static List<Entry> data=new List<Entry>(),shown;
 static int mode,revision,cols=8; static bool test;static string error="";
 static T At<T>(string n)where T:class{return w.FindName(n) as T;}
 static Button B(string n){return At<Button>(n);}
 static TextBlock T(string n){return At<TextBlock>(n);}
 static SolidColorBrush ColorOf(string hex){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));}
 static void Open(Entry e){
  try{
   if(!e.Folder&&(e.Name=="DeepSeek Harness"||e.Name=="MiniMax Code"))Client.Open(e.Name=="MiniMax Code"?"MiniMax":"DeepSeek",false);else if(e.Folder)Process.Start(new ProcessStartInfo(e.Path){UseShellExecute=true});
   else if(e.ShellItem==null)Client.Open("GLM",false);else ((dynamic)e.ShellItem).InvokeVerb("");
   w.Close();
  }catch{T("Tip").Text="无法打开该项目，请刷新后重试";} 
 }
 static void Tile(Entry e){
  var layout=new StackPanel{Width=110,Height=98};
  var icon=new Grid{Width=54,Height=54,Margin=new Thickness(0,4,0,5)};
  e.Glyph=new TextBlock{FontFamily=new FontFamily("Segoe Fluent Icons"),Text=e.Folder?"\uE8B7":"\uECAA",FontSize=39,Foreground=ColorOf(e.Folder?"#FFE19D":"#ADB4EE"),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
  icon.Children.Add(e.Glyph);
  e.Image=new Image{Stretch=Stretch.Uniform};RenderOptions.SetBitmapScalingMode(e.Image,BitmapScalingMode.HighQuality);icon.Children.Add(e.Image);layout.Children.Add(icon);
  layout.Children.Add(new TextBlock{Text=e.Name,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center,Width=108,MaxHeight=35,FontSize=12.5,LineHeight=17,LineStackingStrategy=LineStackingStrategy.BlockLineHeight,Foreground=ColorOf("#EFF2FF")});
  e.Tile=new Button{Content=layout,Width=119,Height=105,Padding=new Thickness(0),ToolTip=e.Name,Tag=e};
  e.Tile.Click+=(s,a)=>Open(e);
  var scale=new ScaleTransform(1,1);icon.RenderTransformOrigin=new Point(.5,.5);icon.RenderTransform=scale;
  Action<double> zoom=v=>{var a=new DoubleAnimation(v,TimeSpan.FromMilliseconds(146)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};scale.BeginAnimation(ScaleTransform.ScaleXProperty,a);scale.BeginAnimation(ScaleTransform.ScaleYProperty,a);};
  e.Tile.MouseEnter+=(s,a)=>zoom(1.11);e.Tile.MouseLeave+=(s,a)=>zoom(1);
 }
 static void Filter(){
  var tokens=query.Text.Split(new[]{' ','　'},StringSplitOptions.RemoveEmptyEntries);
  shown=data.Where(e=>(mode==0||(mode==2)==e.Folder)&&tokens.All(t=>e.Name.IndexOf(t,StringComparison.CurrentCultureIgnoreCase)>=0)).ToList();
  var f=At<WrapPanel>("FolderList");var p=At<WrapPanel>("AppList");
  f.Children.Clear();p.Children.Clear();
  foreach(var e in shown){if(e.Tile==null)Tile(e);(e.Folder?f:p).Children.Add(e.Tile);}
  int i=0;foreach(var name in new[]{"Both","Apps","Folders"}){var btn=B(name);btn.Background=i==mode?ColorOf("#44467A"):Brushes.Transparent;btn.Foreground=i==mode?Brushes.White:ColorOf("#B4BDDA");i++;}
  T("AppLabel").Visibility=p.Children.Count>0&&mode==0?Visibility.Visible:Visibility.Collapsed;
  T("FolderLabel").Visibility=f.Children.Count>0&&mode==0?Visibility.Visible:Visibility.Collapsed;
  At<Border>("Rule").Visibility=f.Children.Count*p.Children.Count>0?Visibility.Visible:Visibility.Collapsed;
  T("Count").Text=(tokens.Length>0?"找到 ":"共 ")+shown.Count+" 项";
  T("Hint").Visibility=query.Text.Length>0?Visibility.Hidden:Visibility.Visible;
  B("Clear").Visibility=query.Text.Length>0?Visibility.Visible:Visibility.Collapsed;
  T("Empty").Visibility=shown.Count==0?Visibility.Visible:Visibility.Collapsed;
  T("Empty").Text="没有匹配的项目";
  At<ScrollViewer>("Scroll").ScrollToTop();
 }
 static Dispatcher scanner;
 static volatile bool scanning;
 static void Scan(){
  if(scanning)return;
  scanning=true;
  revision++;
  int rev=revision;
  if(test){ReadApps(rev);return;}
  if(scanner==null){
   var worker=new Thread(()=>{
    scanner=Dispatcher.CurrentDispatcher;
    scanner.BeginInvoke(new Action(()=>ReadApps(rev)));
    Dispatcher.Run();
   }){IsBackground=true};
   worker.SetApartmentState(ApartmentState.STA);
   worker.Start();
  }else scanner.BeginInvoke(new Action(()=>ReadApps(rev)));
 }
 static void ReadApps(int rev){
  var sw=Stopwatch.StartNew();
  var records=new List<Entry>();
  string message="";
  foreach(var root in new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory}){
   try{foreach(var d in new DirectoryInfo(Environment.GetFolderPath(root)).GetDirectories()){
    if((d.Attributes&(FileAttributes.Hidden|FileAttributes.System))==0)records.Add(new Entry{Folder=true,Name=d.Name,Path=d.FullName});}}
   catch{message="部分桌面文件夹暂不可用";}
  }
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
  try{
   var apps=shell.NameSpace("shell:AppsFolder");
   foreach(dynamic app in apps.Items()){
    try{string label=app.Name;var e=new Entry{Name=label,Path=app.Path,ShellItem=app};records.Add(e);SHGetIDListFromObject((object)app,out e.Id);}catch{}
   }
  }catch{message="无法载入应用列表，请按 F5 重试";}
  foreach(var c in Client.Available().Where(x=>x.Id=="DeepSeek"||x.Id=="MiniMax"||x.Id=="GLM")){
   records.RemoveAll(x=>x.Folder&&x.Name==c.Name&&string.Equals(x.Path,System.IO.Path.GetDirectoryName(c.PathName),StringComparison.OrdinalIgnoreCase));
   if(!records.Any(x=>!x.Folder&&x.Name==c.Name))records.Add(new Entry{Name=c.Name,Path=c.PathName});
  }
  Action display=()=>{
  scanning=false;
  error=message;
  data=records.OrderByDescending(e=>e.Folder).ThenBy(e=>e.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
  T("Tip").Text=error.Length>0?error:"单击打开";
  int n=data.Count(e=>e.Folder);
  B("Both").Content="全部";B("Apps").Content="应用   "+(data.Count-n);B("Folders").Content="桌面文件夹   "+n;
  Filter();
  if(!test&&rev==1){
   var scroll=At<ScrollViewer>("Scroll");
   var shift=new TranslateTransform();
   scroll.RenderTransform=shift;
   var duration=TimeSpan.FromMilliseconds(230);
   shift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(34,0,duration){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
   scroll.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,duration){FillBehavior=FillBehavior.Stop});
  }
  var items=data;if(test)File.WriteAllText(@"work\speed.txt","Listed "+sw.ElapsedMilliseconds);
  Action icons=()=>{
   foreach(var e in items){
    var img=rev==revision?ReadIcon(e.Id,e.Path):null;
    if(e.Id!=IntPtr.Zero)Marshal.FreeCoTaskMem(e.Id);
    if(img==null)continue;
    Action draw=()=>{if(rev!=revision)return;if(e.Tile==null)Tile(e);e.Image.Source=img;e.Glyph.Visibility=Visibility.Hidden;};
    if(test)draw();else w.Dispatcher.BeginInvoke(draw,DispatcherPriority.Background);
   }
  };
  if(test){icons();File.AppendAllText(@"work\speed.txt"," icons "+sw.ElapsedMilliseconds);}else{var t=new Thread(()=>icons()){IsBackground=true};t.SetApartmentState(ApartmentState.STA);t.Start();}
  };
  if(test)display();
  else w.Dispatcher.BeginInvoke(display,DispatcherPriority.Background);
 }
 static void Init(){
  using(var f=typeof(Hub).Assembly.GetManifestResourceStream("Hub.xaml"))w=(Window)XamlReader.Load(f);
  w.Height=Math.Min(766,SystemParameters.WorkArea.Height-64);w.Width=Math.Min(1032,SystemParameters.WorkArea.Width-40);
  cols=Math.Max(1,(int)((w.Width-69)/119));
  query=At<TextBox>("Query");query.TextChanged+=(s,a)=>Filter();
  B("Quit").Click+=(s,a)=>w.Close();B("Reload").Click+=(s,a)=>Scan();B("Clear").Click+=(s,a)=>{query.Clear();query.Focus();};
  At<Grid>("Head").MouseLeftButtonDown+=(s,a)=>{if(a.LeftButton==MouseButtonState.Pressed)w.DragMove();};
  int id=0;foreach(string name in new[]{"Both","Apps","Folders"}){int k=id++;B(name).Click+=(s,a)=>{mode=k;Filter();query.Focus();};}
  w.PreviewKeyDown+=(s,a)=>{
   if(a.Key==Key.Escape){if(query.Text.Length>0)query.Clear();else w.Close();}
   else if(a.Key==Key.F5)Scan();
   else if(a.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control){query.Focus();query.SelectAll();}
   else if(shown!=null&&shown.Count>0){
    int index=shown.FindIndex(e=>e.Tile.IsKeyboardFocused);
    if(a.Key==Key.Enter&&query.IsKeyboardFocused){a.Handled=true;Open(shown[0]);return;}
    if(a.Key==Key.Down||a.Key==Key.Up||(index>=0&&(a.Key==Key.Right||a.Key==Key.Left))){
     int j=index<0?0:index+(a.Key==Key.Down?cols:a.Key==Key.Up?-cols:a.Key==Key.Right?1:-1);
     if(j<0)query.Focus();else{var b=shown[Math.Min(j,shown.Count-1)].Tile;b.Focus();b.BringIntoView();}a.Handled=true;
    }
   }
  };
 }
 static void Test(){
  Scan();var count=data.Count;mode=1;Filter();if(shown.Any(e=>e.Folder)||shown.Count!=data.Count(e=>!e.Folder))throw new Exception("app filter");query.Text="cHroME";if(!shown.Any(e=>e.Name.Contains("Chrome")))throw new Exception("search");query.Clear();mode=2;Filter();if(shown.Any(e=>!e.Folder)||shown.Count!=data.Count(e=>e.Folder))throw new Exception("folder filter");query.Text="测试";if(!shown.Any(e=>e.Name=="测试"))throw new Exception("Chinese search");query.Clear();mode=0;Filter();var icons=data.Count(e=>e.Image.Source!=null);
  var ui=At<Border>("Surface");w.Content=null;
  ui.Measure(new Size(1032,766));ui.Arrange(new Rect(0,0,1032,766));ui.UpdateLayout();
  var bmp=new RenderTargetBitmap(1032,766,96,96,PixelFormats.Pbgra32);bmp.Render(ui);
  var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var f=File.Create(@"work\hub.png"))enc.Save(f);
  File.WriteAllText(@"work\checkhub.txt","count="+count+" icons="+icons+" apps="+data.Count(e=>!e.Folder)+" folders="+data.Count(e=>e.Folder)+" "+error);
 }
 [STAThread]static int Main(string[] args){
  test=args.Length>0&&args[0]=="test";
  try{Init();if(test){Test();return 0;}
   var app=new Application();
   var surface=At<Border>("Surface");
   bool closing=false,finished=false;
   surface.Opacity=0;
   w.Loaded+=(s,a)=>{
    query.Focus();
    Rise.Open(surface,true);
    w.Dispatcher.BeginInvoke(new Action(()=>{if(!closing)Scan();}),DispatcherPriority.Background);
   };
   w.Closing+=(s,e)=>{
    if(finished||!w.IsVisible)return;
    e.Cancel=true;
    if(closing)return;
    closing=true;
    Rise.Close(surface,true,()=>{finished=true;w.Close();});
   };
   w.Closed+=(s,e)=>{if(scanner!=null)scanner.BeginInvokeShutdown(DispatcherPriority.Send);};
   w.Deactivated+=(s,a)=>w.Dispatcher.BeginInvoke(new Action(()=>{if(w.IsVisible&&!w.IsActive)w.Close();}));
   return app.Run(w);
  }catch(Exception e){if(test)File.WriteAllText(@"work\checkhub.txt",e.ToString());else MessageBox.Show(e.Message,"应用中心");return 1;}
 }
}








