using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Diagnostics;
class BlueChat {
 static Brush Ink(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
 static void Bind(){
  var picker=new Microsoft.Win32.OpenFileDialog{Title="选择 GLM 本机客户端",Filter="应用程序 (*.exe)|*.exe",CheckFileExists=true};
  if(picker.ShowDialog()!=true)return;
  var p=picker.FileName;
  if(!Client.LocalApp(p)){MessageBox.Show("请选择本机客户端 EXE。");return;}
  File.WriteAllText(Client.Config("glm.path"),p);File.WriteAllText(Client.Config("model"),"GLM");
 }
 public static FrameworkElement Build(double width){
  var scale=new ScaleTransform();
  var pill=new Border{Width=238,Height=46,CornerRadius=new CornerRadius(23),Cursor=Cursors.Hand,BorderThickness=new Thickness(1),BorderBrush=Ink("#928FCBFF"),Background=new LinearGradientBrush(Color.FromArgb(244,36,60,94),Color.FromArgb(242,20,24,52),80),RenderTransform=scale,RenderTransformOrigin=new Point(.5,.5),ToolTip="左键打开原生语音  ·  右键切换本机应用"};
  var row=new DockPanel{Margin=new Thickness(17,0,15,0)};pill.Child=row;
  var wave=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  int i=0;foreach(int n in new[]{7,16,24,12,19,9})wave.Children.Add(new Border{Height=n,Width=3,Margin=new Thickness(1),CornerRadius=new CornerRadius(2),Background=Ink(i++<3?"#68EAFF":"#A6ABFF")});
  row.Children.Add(wave);
  var mic=new TextBlock{FontFamily=new FontFamily("Segoe Fluent Icons"),Text="\uE720",FontSize=18,VerticalAlignment=VerticalAlignment.Center,Foreground=Ink("#BAE8FF")};DockPanel.SetDock(mic,Dock.Right);row.Children.Add(mic);
  var label=new TextBlock{FontSize=14,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=135};row.Children.Add(label);
  string id="DeepSeek";Client[] all=new Client[0];int generation=0;
  Action refresh=()=>{generation++;all=Client.Available();var path=Client.Config("model");if(File.Exists(path))id=File.ReadAllText(path).Trim();var c=all.FirstOrDefault(x=>x.Id==id);label.Text=c==null?"右键选择应用":c.Name;};
  var model=Client.Config("model");
  if(File.Exists(model))id=File.ReadAllText(model).Trim();
  label.Text=id;
  pill.Loaded+=(sender,args)=>{
   int token=++generation;
   var worker=new System.Threading.Thread(()=>{
    try{
     var found=Client.Available();
     pill.Dispatcher.BeginInvoke(new Action(()=>{
      if(token!=generation||!pill.IsLoaded)return;
      all=found;
      var choice=all.FirstOrDefault(x=>x.Id==id);
      label.Text=choice==null?"右键选择应用":choice.Name;
     }));
    }catch{}
   }){IsBackground=true};
   worker.SetApartmentState(System.Threading.ApartmentState.STA);
   worker.Start();
  };
  Action<double> move=z=>{var a=new DoubleAnimation(z,TimeSpan.FromMilliseconds(175)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};scale.BeginAnimation(ScaleTransform.ScaleXProperty,a);scale.BeginAnimation(ScaleTransform.ScaleYProperty,a);};
  pill.MouseEnter+=(s,e)=>{move(1.045);pill.BorderBrush=Ink("#87EEFF");};pill.MouseLeave+=(s,e)=>{move(1);pill.BorderBrush=Ink("#928FCBFF");};
  var menu=VoiceMenu.New(pill);pill.ContextMenu=menu;
  Action populate=()=>{
   refresh();
   VoiceMenu.Populate(menu,all,id,
    x=>{File.WriteAllText(Client.Config("model"),x);refresh();},
    ()=>{Bind();refresh();},()=>Client.Open(id,true),()=>Client.Open(id,false),
    ()=>Process.Start(Path.Combine(Client.Root,"BlueChat.exe"),id),
    ()=>Process.Start(Path.Combine(Client.Root,"BlueVoice.exe"),"settings"));
  };
  pill.ContextMenuOpening+=(s,e)=>{e.Handled=true;populate();menu.IsOpen=true;};
  pill.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;move(.96);pill.CaptureMouse();};
  pill.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;if(!pill.IsMouseCaptured)return;pill.ReleaseMouseCapture();if(!pill.IsMouseOver)return;move(1.04);try{if(all.Length==0)refresh();if(all.Any(x=>x.Id==id))Process.Start(Path.Combine(Client.Root,"BlueVoice.exe"),id+" voice");else {populate();menu.IsOpen=true;}}catch(Exception ex){MessageBox.Show(ex.Message);}};
  return pill;
 }
}





