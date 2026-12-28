using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Xml.Linq;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Path=System.IO.Path;

public class Entry {
 public string Name {get;set;}
 public string PathText {get;set;}
 public string Id {get;set;}
 public string Kind {get{return Custom ? "自选" : "预设";}}
 public bool Custom {get{return Id.Length==32;}}
 public BitmapSource Picture {get;set;}
 public string Pic {get{return (Custom ? @"Apps\" : "")+Id+".png";}}
 public string Pin {get{return @"Apps\"+Id+(Path.GetExtension(PathText).ToLowerInvariant()==".url"?".url":".lnk");}}
 public Entry(string id,string name,string path){Id=id;Name=name;PathText=path;}
}
public class Dock {
 static string root=AppDomain.CurrentDomain.BaseDirectory;
 static string data=Path.Combine(root,"Applications.xml");
 static string desk=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)+@"\";
 static List<Entry> entries;
 static Window win; static ListBox list;
 static List<Entry> Defaults() {
 return new List<Entry>{
 new Entry("Desktop","桌面文件","shell:Desktop"), new Entry("Files","文件资源管理器","explorer.exe"),
 new Entry("Chrome","Chrome",Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)+@"\Google Chrome.lnk"),
 new Entry("WeChat","微信",desk+"微信.lnk"), new Entry("ChatGPT","ChatGPT",desk+"ChatGPT.lnk"),new Entry("Obsidian","Obsidian",desk+"Obsidian.lnk"),
 new Entry("Solid","SOLIDWORKS",Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)+@"\SOLIDWORKS 2025.lnk"),
 new Entry("Bili","哔哩哔哩",desk+"哔哩哔哩.lnk")};
 }
 static List<Entry> Read(){
 if(!File.Exists(data))return Defaults();
 var result=new List<Entry>();var presets=Defaults();
 foreach(var row in XElement.Load(data).Elements("app")){
 string id=(string)row.Attribute("id");var preset=presets.FirstOrDefault(e=>e.Id==id);
 if(preset!=null)result.Add(preset);
 else if(Regex.IsMatch(id,"^[a-f0-9]{32}$"))result.Add(new Entry(id,(string)row.Attribute("name"),(string)row.Attribute("path")));
 }
 return result;
 }
 [StructLayout(LayoutKind.Sequential)]struct SZ{public int x,y;}
 [ComImport,Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ImageFactory{[PreserveSig]int GetImage(SZ size,int flags,out IntPtr h);}
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]static extern void SHCreateItemFromParsingName(string p,IntPtr bind,ref Guid iid,[MarshalAs(UnmanagedType.Interface)] out ImageFactory item);
 [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr h);
 static BitmapSource Picture(Entry e){
 string pic=Path.Combine(root,e.Pic);
 if((e.Custom||e.Id=="AllApps"||e.Id=="Manage"||e.Id=="Grid")&&File.Exists(pic))using(var f=File.OpenRead(pic)){var b=BitmapFrame.Create(f,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);b.Freeze();return b;}
 IntPtr h=IntPtr.Zero;
 try{
 ImageFactory item;Guid id=typeof(ImageFactory).GUID;SHCreateItemFromParsingName(Target(e),IntPtr.Zero,ref id,out item);
 if(item.GetImage(new SZ{x=108,y=108},4,out h)==0&&h!=IntPtr.Zero){
 var b=Imaging.CreateBitmapSourceFromHBitmap(h,IntPtr.Zero,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());b.Freeze();return b;}
 }catch{}finally{if(h!=IntPtr.Zero)DeleteObject(h);}
 using(var f=File.OpenRead(File.Exists(pic)?pic:Path.Combine(root,"Files.png"))){var fallback=BitmapFrame.Create(f,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);fallback.Freeze();return fallback;}
 }
 static string Target(Entry e){
 switch(e.Id){
 case "ChatGPT":return @"shell:AppsFolder\OpenAI.Codex_2p2nqsd0c76g0!App";
 case "Files":return Environment.GetFolderPath(Environment.SpecialFolder.Windows)+@"\explorer.exe";
 case "Desktop":return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
 case "Trash":return "shell:RecycleBinFolder";
 case "AllApps":return "shell:AppsFolder";
 default:return e.PathText;
 }
 }
 static BitmapSource Tile(BitmapSource src){
  var visual=new DrawingVisual();
  using(var dc=visual.RenderOpen()){



   double k=Math.Min(106.0/src.PixelWidth,106.0/src.PixelHeight);
   double w=k*src.PixelWidth,h=k*src.PixelHeight;
   dc.DrawImage(src,new Rect((128-w)/2,(128-h)/2,w,h));
  }
  var ret=new RenderTargetBitmap(128,128,96,96,PixelFormats.Pbgra32);ret.Render(visual);ret.Freeze();return ret;
 }
 static string IconPath(Entry e){return @"Native\"+e.Id+"-plain.png";}
 static void Cache(Entry e){
  var dest=Path.Combine(root,IconPath(e));
  if(!File.Exists(dest))WritePng(Tile(e.Picture??Picture(e)),dest);
 }
 static void WritePng(BitmapSource b,string file){
 var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(b));using(var f=File.Create(file))enc.Save(f);
 }
 static void Prepare(Entry e){
 if(!e.Custom)return;
 string pin=Path.Combine(root,e.Pin),pic=Path.Combine(root,e.Pic);
 if(!File.Exists(pin)){
 if(!File.Exists(e.PathText))throw new IOException("找不到文件  "+e.PathText);
 if(Path.GetExtension(e.PathText).ToLowerInvariant()==".exe"){
 dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
 dynamic link=shell.CreateShortcut(pin);link.TargetPath=e.PathText;link.WorkingDirectory=Path.GetDirectoryName(e.PathText);link.Save();
 }else File.Copy(e.PathText,pin);
 }
 if(!File.Exists(pic))WritePng(e.Picture??Picture(e),pic);
 }
 static void Replace(string temp,string target){if(File.Exists(target))File.Replace(temp,target,null);else File.Move(temp,target);}
 static void Save(bool refresh){
 Directory.CreateDirectory(Path.Combine(root,"Apps"));
 foreach(var e in entries)Prepare(e);
 var parent=new XElement("dock",entries.Select(e=>new XElement("app",new XAttribute("id",e.Id),new XAttribute("path",e.PathText),new XAttribute("name",e.Name))));
 Directory.CreateDirectory(Path.Combine(root,"Native"));foreach(var e in entries)Cache(e);
 parent.Save(data+".tmp");Replace(data+".tmp",data);
 }

 static Button Btn(string name){return (Button)win.FindName(name);}
 static void Note(string s){((TextBlock)win.FindName("Note")).Text=s;}
 static void Buttons(){
 int i=list.SelectedIndex;Btn("Up").IsEnabled=i>0;Btn("Down").IsEnabled=i>=0&&i<entries.Count-1;Btn("Remove").IsEnabled=i>=0;
 ((TextBlock)win.FindName("Count")).Text=entries.Count+" / 24";
 }
 static void Refresh(int pos){
 foreach(var e in entries)if(e.Picture==null)e.Picture=Picture(e);
 list.ItemsSource=null;list.ItemsSource=entries;
 list.SelectedIndex=Math.Min(pos,entries.Count-1);
 if(list.SelectedIndex>=0)list.ScrollIntoView(list.SelectedItem);
 Buttons();
 }
 static void Move(int d){
 int i=list.SelectedIndex,j=i+d;
 if(i<0||j<0||j>=entries.Count)return;
 Entry e=entries[i];entries.RemoveAt(i);entries.Insert(j,e);Refresh(j);
 }
 static void Add(string[] paths){
 int added=0;
 foreach(var s in paths){
 if(entries.Count>=24)break;
 string ext=Path.GetExtension(s).ToLowerInvariant();
 if(!File.Exists(s)||!(ext==".exe"||ext==".lnk"||ext==".url")||entries.Any(e=>String.Equals(e.PathText,s,StringComparison.OrdinalIgnoreCase)))continue;
 var preset=Defaults().FirstOrDefault(e=>String.Equals(e.PathText,s,StringComparison.OrdinalIgnoreCase));
 entries.Add(preset??new Entry(Guid.NewGuid().ToString("N"),Path.GetFileNameWithoutExtension(s),s));added++;
 }
 Refresh(entries.Count-1);
 Note("已添加 "+added+" 项"+(paths.Length==added?"，点击右下角保存。":"，已跳过重复、不支持或超出 24 项的文件。"));
 }
 static void Create(){
 using(var stream=typeof(Dock).Assembly.GetManifestResourceStream("manager.xaml"))win=(Window)XamlReader.Load(stream);
 list=(ListBox)win.FindName("Apps");
 ((Grid)win.FindName("Title")).MouseLeftButtonDown+=(s,a)=>{if(a.LeftButton==System.Windows.Input.MouseButtonState.Pressed)win.DragMove();};
 win.PreviewKeyDown+=(s,a)=>{if(a.Key==System.Windows.Input.Key.Escape)win.Close();};
 Btn("CloseWin").Click+=(s,a)=>win.Close();
 Btn("Default").Click+=(s,a)=>{entries=Defaults();Refresh(0);Note("已载入默认列表，保存后生效。");};
 Btn("Up").Click+=(s,a)=>Move(-1);Btn("Down").Click+=(s,a)=>Move(1);
 Btn("Remove").Click+=(s,a)=>{int i=list.SelectedIndex;if(i>=0){entries.RemoveAt(i);Refresh(i);Note("已从列表移除，保存后生效。");}};
 Btn("Add").Click+=(s,a)=>{
 var file=new Microsoft.Win32.OpenFileDialog{Title="选择要添加的程序或快捷方式",Filter="应用与快捷方式|*.exe;*.lnk;*.url",Multiselect=true,DereferenceLinks=false,InitialDirectory=desk};
 if(file.ShowDialog(win)==true)Add(file.FileNames);
 };
 win.PreviewDragOver+=(s,a)=>{a.Effects=a.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;a.Handled=true;};
 win.PreviewDrop+=(s,a)=>{if(a.Data.GetDataPresent(DataFormats.FileDrop)){Add((string[])a.Data.GetData(DataFormats.FileDrop));a.Handled=true;}};
 Btn("Save").Click+=(s,a)=>{try{Save(true);win.Close();}catch(Exception ex){MessageBox.Show(win,ex.Message,"未能保存");}};
 list.SelectionChanged+=(s,a)=>Buttons();
 Refresh(0);
 }
 [STAThread]public static int Main(string[] args){
 bool test=args.Length>0&&args[0]=="test";
 try{
 entries=Read();
 if(args.Length>0&&args[0]=="build"){Save(false);return 0;}
 if(test){
  if(!File.Exists(Path.Combine(root,"sandbox.flag")))return 2;
  entries=Defaults();Create();Add(new[]{@"C:\Windows\System32\notepad.exe",desk+"Microsoft Edge.lnk",desk+"Microsoft Edge.lnk"});
  Move(-1);Save(false);entries=Read();
  if(!entries.Any(e=>e.Custom))throw new Exception("No custom app");
  foreach(var e in entries.Where(t=>t.Custom)){if(!File.Exists(Path.Combine(root,e.Pin)))throw new Exception("Missing pin");}
  var ui=(FrameworkElement)win.Content;win.Content=null;ui.Resources.MergedDictionaries.Add(win.Resources);System.Windows.Documents.TextElement.SetForeground(ui,Brushes.White);ui.Measure(new Size(580,650));ui.Arrange(new Rect(0,0,580,650));ui.UpdateLayout();
  var b=new RenderTargetBitmap(580,650,96,96,PixelFormats.Pbgra32);b.Render(ui);WritePng(b,Path.Combine(root,"check.png"));
  
  entries=Defaults();Save(false);return 0;
 }
 using(var m=new System.Threading.Mutex(false,@"Local\BlueDockEdit")){
 if(!m.WaitOne(0))return 0;
 Create();RiseWindow.Attach(win);win.ShowDialog();m.ReleaseMutex();
 }
 return 0;
 }catch(Exception e){if(test)File.WriteAllText(Path.Combine(root,"failure.txt"),e.ToString());else MessageBox.Show(e.Message,"Blueprint · 应用栏");return 1;}
 }
}








