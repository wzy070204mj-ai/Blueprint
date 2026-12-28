using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Input;
using System.Xml.Linq;
using System.Collections.Generic;

class VoiceMenu {
 static Brush Ink(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
 static readonly ControlTemplate card=(ControlTemplate)XamlReader.Parse(@"
 <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ContextMenu'>
  <Grid><Border Margin='13,9,13,17' CornerRadius='24' Background='#FF101B30'><Border.Effect><DropShadowEffect BlurRadius='23' Direction='270' ShadowDepth='4' Opacity='.38' Color='#02091C'/></Border.Effect></Border><Border Margin='13,9,13,17' Padding='14,10,14,14' CornerRadius='24' BorderThickness='1'>

   <Border.BorderBrush><LinearGradientBrush StartPoint='0,0' EndPoint='.7,1'><GradientStop Color='#839DBFD9'/><GradientStop Color='#526E96C9' Offset='.62'/><GradientStop Color='#598798D8' Offset='1'/></LinearGradientBrush></Border.BorderBrush>
   <Border.Background><LinearGradientBrush StartPoint='.07,0' EndPoint='.48,1'><GradientStop Color='#FC203C59'/><GradientStop Color='#FC122239' Offset='.29'/><GradientStop Color='#FD101B30' Offset='.72'/><GradientStop Color='#FC172039' Offset='1'/></LinearGradientBrush></Border.Background>
   <ScrollViewer VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' CanContentScroll='False' Focusable='False'>
    <ItemsPresenter/>
   </ScrollViewer>
  </Border></Grid>
 </ControlTemplate>");
 static readonly ControlTemplate tile=(ControlTemplate)XamlReader.Parse(@"
 <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='MenuItem'>
  <Border x:Name='surface' CornerRadius='11' Margin='3,2' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1'>
   <ContentPresenter ContentSource='Header' HorizontalAlignment='Stretch' VerticalAlignment='Center' RecognizesAccessKey='False'/>
  </Border>
  <ControlTemplate.Triggers>
   <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='surface' Property='Background' Value='#435282A8'/><Setter TargetName='surface' Property='BorderBrush' Value='#506CACE1'/></Trigger>
   <Trigger Property='IsChecked' Value='True'><Setter TargetName='surface' Property='Background' Value='#36429FFF'/><Setter TargetName='surface' Property='BorderBrush' Value='#A466CFFF'/></Trigger>
  </ControlTemplate.Triggers>
 </ControlTemplate>");
 static readonly Dictionary<string,ImageSource> images=new Dictionary<string,ImageSource>();
 static ImageSource Logo(Client c){
  ImageSource src;
  if(images.TryGetValue(c.Id,out src))return src;
  try{
   var app=XElement.Load(Path.Combine(Client.Root,"Applications.xml")).Elements("app").FirstOrDefault(x=>(string)x.Attribute("name")==c.Name);
   if(app!=null){
    var path=Path.Combine(Client.Root,"Native",app.Attribute("id").Value+"-plain.png");
    if(File.Exists(path)){var bmp=new BitmapImage();bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.UriSource=new Uri(path);bmp.DecodePixelWidth=64;bmp.EndInit();bmp.Freeze();return images[c.Id]=bmp;}
   }
   if(File.Exists(c.PathName))using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(c.PathName)){
    if(icon!=null){src=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());src.Freeze();return images[c.Id]=src;}
   }
  }catch{}
  return null;
 }
 static TextBlock Text(string s,double size,string color,bool bold=false,bool glyph=false){
  return new TextBlock{Text=s,FontSize=size,FontFamily=new FontFamily(glyph?"Segoe Fluent Icons":"Segoe UI, Microsoft YaHei UI"),Foreground=Ink(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
 }
 static void Right(DockPanel d,FrameworkElement e){DockPanel.SetDock(e,Dock.Right);d.Children.Add(e);}
 public static ContextMenu New(FrameworkElement owner){
  var wrap=new FrameworkElementFactory(typeof(WrapPanel));wrap.SetValue(FrameworkElement.WidthProperty,408.0);
  var menu=new ContextMenu{Template=card,ItemsPanel=new ItemsPanelTemplate(wrap),HasDropShadow=false,PlacementTarget=owner,Placement=PlacementMode.Custom,MaxHeight=SystemParameters.WorkArea.Height-12,SnapsToDevicePixels=true};
  menu.CustomPopupPlacementCallback=(p,t,o)=>new[]{new CustomPopupPlacement(new Point((t.Width-p.Width)/2,-p.Height+8),PopupPrimaryAxis.Horizontal),new CustomPopupPlacement(new Point((t.Width-p.Width)/2,t.Height-1),PopupPrimaryAxis.Horizontal)};
  menu.Opened+=(s,e)=>{
   menu.Tag=null;
   Rise.Open(menu,false);
  };
  menu.PreviewKeyDown+=(s,e)=>{
   if(e.Key==Key.Escape){e.Handled=true;Dismiss(menu,null);}
  };
  return menu;
 }
 static void Dismiss(ContextMenu menu,Action command){
  if(menu.Tag!=null)return;
  object token=menu.Tag=new object();
  Rise.Close(menu,false,()=>{
   if(menu.Tag==token)menu.IsOpen=false;
   if(command!=null)try{command();}catch(Exception ex){MessageBox.Show(ex.Message,"Blueprint Voice");}
  });
 }
 public static void Populate(ContextMenu menu,Client[] all,string id,Action<string> select,Action bind,Action native,Action launch,Action panel,Action speechSettings){
  menu.Items.Clear();
  Action<FrameworkElement,double,double,string,Action,bool> add=(content,w,h,title,run,on)=>{
   bool live=run!=null;
   var item=new MenuItem{Template=tile,Width=w,Height=h,Header=content,IsChecked=on,IsEnabled=live,Focusable=live,IsHitTestVisible=live,Background=Brushes.Transparent,BorderBrush=Brushes.Transparent,Cursor=live?Cursors.Hand:Cursors.Arrow,Tag=title};
   System.Windows.Automation.AutomationProperties.SetName(item,title);
   if(live){item.StaysOpenOnClick=true;item.Click+=(s,e)=>Dismiss(menu,run);}
   menu.Items.Add(item);
  };
  var current=all.FirstOrDefault(c=>c.Id==id);
  var top=new DockPanel{Margin=new Thickness(9,0,9,0)};
  var wave=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,11,0),VerticalAlignment=VerticalAlignment.Center};
  int k=0;foreach(int h in new[]{7,16,25,13,20,8})wave.Children.Add(new Border{Height=h,Width=3,Margin=new Thickness(1),CornerRadius=new CornerRadius(2),Background=Ink(new[]{"#67EEFC","#62DEFF","#77CAFF","#8EAFFF","#A69AFF","#C4AEFF"}[k++])});
  top.Children.Add(wave);
  var selected=Text(current==null?"选择应用":current.Name,12,"#BAEEFF",true);
  Right(top,new Border{Background=Ink("#294185AE"),BorderBrush=Ink("#465DBDEC"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(14),Padding=new Thickness(12,4,12,5),Child=selected,MaxWidth=190,VerticalAlignment=VerticalAlignment.Center});
  top.Children.Add(Text("Blueprint Voice",20,"#F5FAFF",true));add(top,408,51,"Blueprint Voice",null,false);
  foreach(bool agent in new[]{false,true}){
   var entries=all.Where(c=>c.Agent==agent).ToArray();if(agent&&entries.Length==0)continue;
   string name=agent?"智能体":"对话助手";
   var group=Text(name,12,"#9CB6D3",true);group.Margin=new Thickness(10,1,0,0);add(group,agent?408:272,35,name,null,false);
   if(!agent){
    bool installed=all.Any(c=>c.Id=="GLM");
    var plus=Text(installed?"更换 GLM 程序":"＋  绑定 GLM",12,"#8FD8FF");plus.HorizontalAlignment=HorizontalAlignment.Right;plus.Margin=new Thickness(0,0,9,0);
    add(plus,136,35,"GLM",bind,false);
   }
   foreach(var c in entries){
    var client=c;bool on=client.Id==id;var row=new DockPanel{Margin=new Thickness(9,0,9,0)};
    var logo=Logo(client);
    FrameworkElement icon=logo!=null?(FrameworkElement)new Image{Source=logo,Width=25,Height=25,Stretch=Stretch.Uniform}:Text("\uECAA",21,"#A5D5FF",false,true);
    RenderOptions.SetBitmapScalingMode(icon,BitmapScalingMode.HighQuality);icon.Margin=new Thickness(0,0,10,0);row.Children.Add(icon);
    if(on)Right(row,Text("\uE73E",13,"#7AE6FF",true,true));
    row.Children.Add(Text(client.Name,13.5,on?"#DDF8FF":"#E4ECFB",true));
    add(row,204,46,client.Name,()=>select(client.Id),on);
   }
   if(entries.Length%2==1)add(new Grid(),204,46,"",null,false);
  }
  if(current==null)return;
  add(new Border{Height=1,Margin=new Thickness(8,0,8,0),Background=Ink("#2C9DB7D5")},408,21,"",null,false);
  Action<string,string,Action> shortcut=(g,name,run)=>{
   var content=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
   var mark=Text(g,15,"#97DCFF",false,true);mark.Margin=new Thickness(0,0,6,0);content.Children.Add(mark);content.Children.Add(Text(name,12,"#EFF5FF"));
   add(content,102,43,name,run,false);
   ((MenuItem)menu.Items[menu.Items.Count-1]).Background=Ink("#152D9FE8");
  };
  shortcut("\uE720","原生语音",native);shortcut("\uE8A7","打开应用",launch);shortcut("\uE713","听写设置",speechSettings);shortcut("\uE8A9","控制面板",panel);
 }
}



