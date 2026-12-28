using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
class LibraryUI {
 static SolidColorBrush C(string h){return (SolidColorBrush)new BrushConverter().ConvertFromString(h);}
 public static void Show(Window owner,Action<string> set){
  var w=new Window{Title="Blueprint  ·  壁纸库",WindowStartupLocation=WindowStartupLocation.CenterOwner,Owner=owner,Width=808,Height=564,WindowStyle=WindowStyle.None,AllowsTransparency=true,ResizeMode=ResizeMode.NoResize,Background=Brushes.Transparent,Foreground=Brushes.White,FontFamily=owner.FontFamily,AllowDrop=true};
  w.Resources.MergedDictionaries.Add(owner.Resources);
  var layout=new DockPanel();w.Content=new Border{CornerRadius=new CornerRadius(20),BorderThickness=new Thickness(1),BorderBrush=C("#465877"),Background=C("#111A2E"),Padding=new Thickness(22),Child=layout};
  var header=new DockPanel{Height=55,Background=Brushes.Transparent};header.MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==System.Windows.Input.MouseButtonState.Pressed)w.DragMove();};DockPanel.SetDock(header,Dock.Top);layout.Children.Add(header);
  var close=new Button{Content="✕",Width=36,Padding=new Thickness(0)};close.Click+=(s,e)=>w.Close();DockPanel.SetDock(close,Dock.Right);header.Children.Add(close);
  var load=new Button{Content="＋  导入本地壁纸",Margin=new Thickness(0,0,12,0),Background=C("#415999")};DockPanel.SetDock(load,Dock.Right);header.Children.Add(load);
  header.Children.Add(new TextBlock{Text="Blueprint   /   壁纸库",FontSize=22,VerticalAlignment=VerticalAlignment.Center,FontWeight=FontWeights.SemiBold});
  var tip=new TextBlock{Text="自动读取创意工坊和本地项目，也可拖入文件夹、project.json、视频或图片。导入后请保留源文件。",Foreground=C("#B2C5DD"),Margin=new Thickness(0,7,0,15),TextWrapping=TextWrapping.Wrap};DockPanel.SetDock(tip,Dock.Top);layout.Children.Add(tip);
  var apply=new Button{Content="应用壁纸",Background=C("#90D8FF"),Foreground=C("#0C162B"),IsEnabled=false,Padding=new Thickness(14,0,14,0),Margin=new Thickness(12,0,0,0)};
  var foot=new DockPanel{Height=60};DockPanel.SetDock(foot,Dock.Bottom);layout.Children.Add(foot);DockPanel.SetDock(apply,Dock.Right);foot.Children.Add(apply);
  var message=new TextBlock{Foreground=C("#BBCDEA"),VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};foot.Children.Add(message);
  var list=new ListBox{Background=C("#141F35"),BorderThickness=new Thickness(0),Padding=new Thickness(6)};
  ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);layout.Children.Add(list);
  var style=new Style(typeof(ListBoxItem));style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch));style.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(7)));style.Setters.Add(new Setter(Control.ForegroundProperty,Brushes.White));
  var active=new Trigger{Property=ListBoxItem.IsSelectedProperty,Value=true};active.Setters.Add(new Setter(Control.ForegroundProperty,C("#091F36")));style.Triggers.Add(active);list.ItemContainerStyle=style;
  Action<Project> add=p=>{
   var grid=new DockPanel{Height=60};
   var im=new Image{Width=96,Height=58,Stretch=Stretch.UniformToFill,Margin=new Thickness(0,0,16,0)};
   if(Project.Image(p.Preview)&&File.Exists(p.Preview))try{var bmp=new BitmapImage();bmp.BeginInit();bmp.DecodePixelWidth=192;bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.UriSource=new Uri(p.Preview);bmp.EndInit();im.Source=bmp;}catch{}
   grid.Children.Add(im);var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
   stack.Children.Add(new TextBlock{Text=p.Title,FontSize=14,TextTrimming=TextTrimming.CharacterEllipsis});
   stack.Children.Add(new TextBlock{Text=p.Kind+"    ·    "+(p.Kind=="Scene"?"需要 Wallpaper Engine":"Blue 独立播放"),Opacity=.74,FontSize=12,Margin=new Thickness(0,5,0,0)});
   grid.Children.Add(stack);list.Items.Add(new ListBoxItem{Tag=p,Content=grid,ToolTip=p.Source});
  };
  Action<string> import=f=>{try{
   Project p=Project.Load(f);p.Save();var it=list.Items.Cast<ListBoxItem>().FirstOrDefault(i=>((Project)i.Tag).Source==p.Source);
   if(it==null){add(p);it=(ListBoxItem)list.Items[list.Items.Count-1];}
   list.SelectedItem=it;list.ScrollIntoView(it);tip.Text="已加入壁纸库  ·  "+p.Title;
  }catch(Exception ex){message.Text=ex.Message;}};
  load.Click+=(s,e)=>{var picker=new OpenFileDialog{Title="导入 Wallpaper Engine 项目或媒体",Filter="壁纸文件|project.json;*.webm;*.mp4;*.m4v;*.mov;*.jpg;*.jpeg;*.gif;*.bmp;*.png;*.webp",Multiselect=true};if(picker.ShowDialog(w)==true)foreach(string f in picker.FileNames)import(f);};
  w.Drop+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))foreach(string f in (string[])e.Data.GetData(DataFormats.FileDrop))import(f);};
  list.SelectionChanged+=(s,e)=>{if(list.SelectedItem==null)return;var p=(Project)((ListBoxItem)list.SelectedItem).Tag;
   apply.IsEnabled=p.Kind!="Scene"||File.Exists(Project.Engine);apply.Content=p.Kind=="Scene"?"用 Wallpaper Engine 播放":"应用壁纸";
   message.Text=p.Kind=="网页"?"仅应用可信项目。网页以离线模式运行，部分音频响应和专用接口可能不可用。":p.Kind=="Scene"?"Scene 需要原引擎。换回内置壁纸后，Blue 会停止原引擎的壁纸播放。":p.Kind=="视频"?"视频默认静音循环播放，支持的编码取决于 WebView2。":"图片将居中铺满桌面。";};
  apply.Click+=(s,e)=>{try{var p=(Project)((ListBoxItem)list.SelectedItem).Tag;Project.Load(p.Source);set(p.Save());w.Close();}catch(Exception ex){message.Text=ex.Message;}};
  foreach(var p in Project.Scan())add(p);
  message.Text="已找到 "+list.Items.Count+" 个项目。选择壁纸查看播放方式。";
  w.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape)w.Close();};w.ShowDialog();
 }
}

