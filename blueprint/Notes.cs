using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;
using System.Windows.Markup;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Globalization;
class Notes{
 static string root=AppDomain.CurrentDomain.BaseDirectory,dir=Path.Combine(root,"Notes");
 static Window w;static ListBox list;static TextBox title,body,hour,search;static DatePicker date;static CheckBox todo,done,alarm;static string id="",initial="";static bool loading;
 static T E<T>(string name)where T:class{return w.FindName(name) as T;}
 static void Hint(string text){E<TextBlock>("Hint").Text=text;}
 static void Button(string key,Action a){E<Button>(key).Click+=(s,e)=>a();}
 static string Val(XElement x,string n){return (string)x.Element(n)??"";}
 static string Signature(){return string.Join("\t",title.Text,body.Text,todo.IsChecked,done.IsChecked,alarm.IsChecked,date.SelectedDate,hour.Text);}
 static bool Leave(){return initial==""||initial==Signature()||MessageBox.Show(w,"要放弃还没有保存的修改吗？","Blueprint Notes",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes;}
 static void Sync(){done.IsEnabled=todo.IsChecked==true;if(!done.IsEnabled)done.IsChecked=false;alarm.IsEnabled=done.IsChecked!=true;if(!alarm.IsEnabled)alarm.IsChecked=false;E<StackPanel>("When").IsEnabled=alarm.IsChecked==true;E<StackPanel>("When").Opacity=alarm.IsChecked==true?1:.42;}
 static void SetTime(DateTime t){date.SelectedDate=t.Date;hour.Text=t.ToString("HH:mm");}
 static void Load(string path){
  id=path;XElement x=path==""?new XElement("n"):XElement.Load(path);
  title.Text=Val(x,"title");body.Text=Val(x,"body");todo.IsChecked=Val(x,"todo")!="0";done.IsChecked=Val(x,"done")=="1";DateTime t;
  bool timed=DateTime.TryParse(Val(x,"due"),out t);alarm.IsChecked=timed;
  SetTime(timed?t:DateTime.Now.AddMinutes(10));Sync();initial=Signature();E<Button>("Delete").IsEnabled=path!="";
  Hint(timed?"提醒时间  "+t.ToString("yyyy-MM-dd HH:mm")+"    ·    点击灵动岛提醒可打开记录":"仅存于本机   ·   标题和正文至少填写一项");
 }
 static void Refresh(){
  loading=true;list.Items.Clear();int count=0,open=0;
  foreach(var f in new DirectoryInfo(dir).GetFiles("*.xml").OrderByDescending(f=>f.LastWriteTimeUtc)){
   try{
    var x=XElement.Load(f.FullName);string t=Val(x,"title"),b=Val(x,"body"),d=Val(x,"due");bool finished=Val(x,"done")=="1",task=Val(x,"todo")=="1";
    if((t+b).IndexOf(search.Text,StringComparison.CurrentCultureIgnoreCase)<0)continue;
    count++;if(task&&!finished)open++;
    var g=new StackPanel();g.Children.Add(new TextBlock{Text=t,Foreground=finished?Brushes.LightSlateGray:Brushes.White,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=14});
    string state=finished?"✓  已完成":task?"○  待办":"笔记";DateTime time;
    if(DateTime.TryParse(d,out time))state+="    ·    "+time.ToString("MM/dd  HH:mm")+(time<DateTime.Now?"  已到时":"");
    g.Children.Add(new TextBlock{Text=state,FontSize=12,Margin=new Thickness(0,4,0,0),Foreground=finished?Brushes.LightGreen:Brushes.LightSteelBlue});
    var item=new ListBoxItem{Tag=f.FullName,Content=g};list.Items.Add(item);if(f.FullName==id)item.IsSelected=true;
   }catch{}
  }
  E<TextBlock>("Count").Text=count+" 条记录   ·   "+open+" 项待办";E<TextBlock>("Empty").Visibility=count==0?Visibility.Visible:Visibility.Hidden;loading=false;
 }
 static void Save(){
  try{
   string t=title.Text.Trim(),b=body.Text.Trim();if(t==""&&b==""){Hint("请输入标题或内容");return;}
   if(t=="")t=b.Split('\n')[0].Trim();if(t.Length>150)t=t.Substring(0,150);
   string due="";
   if(alarm.IsChecked==true){
    DateTime tm;
    if(!date.SelectedDate.HasValue||!DateTime.TryParseExact(hour.Text.Trim(),new[]{"H:mm","HH:mm"},CultureInfo.InvariantCulture,DateTimeStyles.None,out tm)){Hint("请填写日期和 24 小时制时间，例如 18:30");return;}
    var at=date.SelectedDate.Value.Date+tm.TimeOfDay;due=at.ToString("yyyy-MM-ddTHH:mm:ss",CultureInfo.InvariantCulture);
    if(at<=DateTime.Now&&(id==""||Val(XElement.Load(id),"due")!=due)){Hint("请选择未来的提醒时间");return;}
   }
   string path=id==""?Path.Combine(dir,Guid.NewGuid().ToString("N")+".xml"):id;
   var x=new XElement("note",new XElement("title",t),new XElement("body",b),new XElement("todo",todo.IsChecked==true?"1":"0"),new XElement("done",done.IsChecked==true?"1":"0"),new XElement("due",due));
   x.Save(path+".tmp");if(File.Exists(path))File.Replace(path+".tmp",path,null);else File.Move(path+".tmp",path);
   Load(path);search.Clear();Refresh();
   if(due!=""){
    if(!Process.GetProcessesByName("BlueIsland").Any())Process.Start(Path.Combine(root,"BlueIsland.exe"));
    if(File.Exists(Path.Combine(root,@"Config\island.off")))Hint("已启动灵动岛，本次登录有效。请在控制中心开启常驻。");
   }else Hint("已保存   ·   "+DateTime.Now.ToString("HH:mm:ss"));
  }catch(Exception ex){Hint(ex.Message);}
 }
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
 [STAThread]static void Main(string[] args){
  Directory.CreateDirectory(dir);string path=args.Length>0&&System.Text.RegularExpressions.Regex.IsMatch(args[0],"^[a-f0-9]{32}$")?Path.Combine(dir,args[0]+".xml"):"";
  if(!File.Exists(path))path="";
  if(args.Length==0)foreach(var p in Process.GetProcessesByName("BlueNotes"))if(p.Id!=Process.GetCurrentProcess().Id&&p.MainWindowHandle!=IntPtr.Zero){SetForegroundWindow(p.MainWindowHandle);return;}
  using(var s=typeof(Notes).Assembly.GetManifestResourceStream("Notes.xaml"))w=(Window)XamlReader.Load(s);
  list=E<ListBox>("Items");title=E<TextBox>("Title");body=E<TextBox>("Body");hour=E<TextBox>("Hour");search=E<TextBox>("Search");date=E<DatePicker>("Date");todo=E<CheckBox>("Todo");done=E<CheckBox>("Done");alarm=E<CheckBox>("Alarm");
  foreach(var tb in new[]{title,body,search}){
   var holder=new Grid();var parent=tb.Parent as Panel;
   if(parent==null)continue;
   int ix=parent.Children.IndexOf(tb);Grid.SetRow(holder,Grid.GetRow(tb));DockPanel.SetDock(holder,DockPanel.GetDock(tb));parent.Children.RemoveAt(ix);parent.Children.Insert(ix,holder);holder.Children.Add(tb);
   var label=new TextBlock{Text=tb==title?"标题":tb==body?"记点什么…":"搜索记录",Margin=new Thickness(13,tb==body?15:0,0,0),Foreground=Brushes.SlateGray,IsHitTestVisible=false,VerticalAlignment=tb==body?VerticalAlignment.Top:VerticalAlignment.Center};
   holder.Children.Add(label);tb.TextChanged+=(s,e)=>label.Visibility=tb.Text.Length==0?Visibility.Visible:Visibility.Hidden;
  }
  E<DockPanel>("Bar").MouseLeftButtonDown+=(s,e)=>w.DragMove();Button("Quit",()=>w.Close());w.Closing+=(s,e)=>e.Cancel=!Leave();
  Button("New",()=>{if(Leave()){Load("");Refresh();title.Focus();}});
  Button("Later",()=>SetTime(DateTime.Now.AddMinutes(10)));Button("Next",()=>SetTime(DateTime.Today.AddDays(1).AddHours(9)));
  Button("Save",Save);Button("Delete",()=>{if(id!=""&&MessageBox.Show(w,"移到本机的已删除记录目录？","Blueprint Notes",MessageBoxButton.YesNo)==MessageBoxResult.Yes){var trash=Directory.CreateDirectory(Path.Combine(dir,"Trash"));File.Move(id,Path.Combine(trash.FullName,Path.GetFileName(id)));Load("");Refresh();}});
  foreach(var c in new[]{todo,done,alarm})c.Click+=(s,e)=>Sync();
  w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control){Save();e.Handled=true;}else if(e.Key==Key.Escape)w.Close();};
  search.TextChanged+=(s,e)=>Refresh();list.SelectionChanged+=(s,e)=>{if(!loading&&list.SelectedItem!=null){if(Leave())Load((string)((ListBoxItem)list.SelectedItem).Tag);else Refresh();}};
  Load(path);Refresh();
  if(args.Length>0&&args[0]=="preview"){
   title.Text="明天的计划";body.Text="整理桌面灵感，试试极光雪境。";alarm.IsChecked=true;Sync();
   var panel=(FrameworkElement)w.Content;w.Content=null;panel.Resources.MergedDictionaries.Add(w.Resources);TextElementStyle(panel);panel.Measure(new Size(812,536));panel.Arrange(new Rect(0,0,812,536));panel.UpdateLayout();
   var bmp=new RenderTargetBitmap(812,536,96,96,PixelFormats.Pbgra32);bmp.Render(panel);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var f=File.Create(Path.Combine(root,"notes-preview.png")))enc.Save(f);return;
  }
  new Application().Run(w);
 }
 static void TextElementStyle(FrameworkElement o){System.Windows.Documents.TextElement.SetForeground(o,Brushes.White);System.Windows.Documents.TextElement.SetFontFamily(o,new FontFamily("Microsoft YaHei UI"));}
}

