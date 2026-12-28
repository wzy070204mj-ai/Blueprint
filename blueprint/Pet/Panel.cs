using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace BlueprintPet {
 partial class Pet {
  Window panel;
  ContentControl page;
  readonly List<Button> tabs=new List<Button>();
  readonly Dictionary<int,List<KeyValuePair<string,string>>> histories=new Dictionary<int,List<KeyValuePair<string,string>>>();
  CancellationTokenSource request;
  int tab;
  static readonly Brush Surface=ColorOf("#202940"),Selected=ColorOf("#314974"),Night=ColorOf("#111725");
  static TextBlock Text(string line,double size=13,Brush color=null){
   return new TextBlock{Text=line,FontSize=size,Foreground=color??Snow,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
  }
  static Button Chip(object text,Action click,bool chosen=false,double height=34){
   var button=new Button{Content=text,Background=chosen?Selected:Surface,Foreground=chosen?Frost:Snow,FontSize=13,
    Height=height,Margin=new Thickness(3,3,3,3),Padding=new Thickness(10,2,10,2),Cursor=Cursors.Hand,FocusVisualStyle=null};
   var frame=new FrameworkElementFactory(typeof(Border));
   frame.SetValue(Border.CornerRadiusProperty,new CornerRadius(Math.Min(16,height*.5)));
   frame.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=System.Windows.Data.RelativeSource.TemplatedParent});
   var center=new FrameworkElementFactory(typeof(ContentPresenter));
   center.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
   center.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
   frame.AppendChild(center);button.Template=new ControlTemplate(typeof(Button)){VisualTree=frame};
   button.RenderTransformOrigin=new Point(.5,.5);var zoom=new ScaleTransform();button.RenderTransform=zoom;
   Action<double> animate=target=>{
    var anim=new DoubleAnimation(target,TimeSpan.FromMilliseconds(210)){EasingFunction=new BackEase{Amplitude=.42,EasingMode=EasingMode.EaseOut}};
    zoom.BeginAnimation(ScaleTransform.ScaleXProperty,anim);zoom.BeginAnimation(ScaleTransform.ScaleYProperty,anim);
   };
   button.MouseEnter+=(s,e)=>{animate(1.035);button.Foreground=Frost;};
   button.MouseLeave+=(s,e)=>{animate(1);button.Foreground=button.Background==Selected?Frost:Snow;};
   button.Click+=(s,e)=>click();
   return button;
  }
  static UniformGrid Group(int columns,params UIElement[] items){
   var row=new UniformGrid{Columns=columns};
   foreach(var item in items)row.Children.Add(item);
   return row;
  }
  static TextBox Input(string value,int height=38){
   var box=new TextBox{Text=value,Background=Night,Foreground=Snow,CaretBrush=Frost,FontSize=13,
    BorderThickness=new Thickness(0),Padding=new Thickness(10,8,10,7),Margin=new Thickness(3,2,3,5),Height=height,
    VerticalContentAlignment=VerticalAlignment.Center,MaxLength=4096};
   if(height>40){box.AcceptsReturn=true;box.VerticalContentAlignment=VerticalAlignment.Top;box.TextWrapping=TextWrapping.Wrap;box.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;}
   return box;
  }
  static TextBlock Caption(string label){
   var text=Text(label,12,Hint);text.Margin=new Thickness(5,12,0,6);return text;
  }
  void ShowPanel(int which){
   if(panel!=null){panel.Activate();if(which!=tab)Page(which);return;}
   goal=x;wait=Now+5;until=0;
   panel=new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,
    ShowInTaskbar=false,Topmost=true,ResizeMode=ResizeMode.NoResize,Width=398,Height=556,
    Title="Blueprint · 桌宠",FontFamily=FontFamily,Foreground=Snow};
   var area=SystemParameters.WorkArea;
   double factor=Math.Min(1,Math.Min((area.Height-16)/556,(area.Width-16)/398));
   panel.Width*=factor;panel.Height*=factor;
   panel.Left=Clamp(x+(x>area.Left+area.Width/2?-panel.Width-body.Width*.42:body.Width*.42),area.Left+6,area.Right-panel.Width-6);
   panel.Top=Clamp(Top+Height-panel.Height,area.Top+6,area.Bottom-panel.Height-6);
   var layout=new DockPanel();
   var shell=new Border{Width=398,Height=556,Background=new LinearGradientBrush(Color.FromRgb(26,36,59),Color.FromRgb(10,14,26),70),
    CornerRadius=new CornerRadius(26),BorderBrush=ColorOf("#535A83B9"),BorderThickness=new Thickness(1),Padding=new Thickness(16,14,16,16),
    LayoutTransform=new ScaleTransform(factor,factor),Child=layout};
   panel.Content=shell;
   var top=new DockPanel{Height=36,Margin=new Thickness(4,0,0,8)};
   var close=Chip("×",()=>panel.Close(),false,29);close.Width=29;close.FontSize=19;DockPanel.SetDock(close,Dock.Right);top.Children.Add(close);
   var title=Text("Blueprint",19);title.FontWeight=FontWeights.SemiBold;top.Children.Add(title);
   var mark=Text("  /  桌宠",13,Frost);top.Children.Add(mark);
   top.MouseLeftButtonDown+=(s,e)=>{if(!close.IsMouseOver)panel.DragMove();};
   DockPanel.SetDock(top,Dock.Top);layout.Children.Add(top);
   var nav=Group(4);tabs.Clear();
   foreach(var label in new[]{"对话","形象","陪伴","人设 / API"}){
    int index=tabs.Count;var button=Chip(label,()=>{if(tab!=index||preview!=null)Page(index);},false,31);
    tabs.Add(button);nav.Children.Add(button);
   }
   nav.Margin=new Thickness(0,0,0,8);DockPanel.SetDock(nav,Dock.Top);layout.Children.Add(nav);
   page=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch};
   layout.Children.Add(page);
   panel.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)panel.Close();};
   panel.Closed+=(s,e)=>{StopVoiceMode();preview=null;panel=null;Schedule();wait=Now+4;};
   Page(which);panel.Show();panel.Activate();
   var rise=new TranslateTransform(0,22);shell.RenderTransform=rise;
   rise.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(0,TimeSpan.FromMilliseconds(370)){EasingFunction=new BackEase{Amplitude=.45,EasingMode=EasingMode.EaseOut}});
   shell.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(170)));
  }
  void Page(int which){
   preview=null;
   tab=which;
   for(int i=0;i<tabs.Count;i++){tabs[i].Background=i==tab?Selected:Surface;tabs[i].Foreground=i==tab?Frost:Snow;}
   FrameworkElement bodyPage=tab==0?ChatPage():tab==1?Gallery():tab==2?Care():Settings();
   page.Content=bodyPage;
   bodyPage.BeginAnimation(OpacityProperty,new DoubleAnimation(.18,1,TimeSpan.FromMilliseconds(170)));
  }
  FrameworkElement Gallery(){
   var stack=new StackPanel();
   var list=Group(3);
   for(int i=0;i<Preferences.Names.Length;i++){
    int index=i;
    var pose=new Image{Height=64,Source=Character.Sprite(i,0,135),Stretch=Stretch.Uniform};
    var label=Text(Preferences.Names[i],12,i==cfg.Actor?Frost:Snow);label.HorizontalAlignment=HorizontalAlignment.Center;
    list.Children.Add(Chip(new StackPanel{Children={pose,label}},()=>{
     if(cfg.Actor!=index){
      if(request!=null)request.Cancel();
      cfg.Actor=index;ChangeCharacter();Save();
     }
     Page(1);
    },i==cfg.Actor,87));
   }
   stack.Children.Add(list);
   stack.Children.Add(Caption("桌宠大小"));
   var sizeLabel=Text("",12,Frost);sizeLabel.Margin=new Thickness(5,2,5,2);
   var size=new Slider{Minimum=90,Maximum=384,Value=cfg.Size,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,6,0,0)};
   Action update=()=>sizeLabel.Text=cfg.Name+"   /   高度 "+Math.Round(size.Value)+" px";
   update();
   size.ValueChanged+=(s,e)=>{cfg.Size=(int)Math.Round(size.Value);ResizePet();update();};
   size.PreviewMouseLeftButtonUp+=(s,e)=>Save();size.LostKeyboardFocus+=(s,e)=>Save();size.PreviewKeyUp+=(s,e)=>Save();
   stack.Children.Add(sizeLabel);stack.Children.Add(size);
   stack.Children.Add(Group(2,Chip("打开对话",()=>Page(0),true),Chip("退出桌宠",()=>{Save();Close();})));
   return stack;
  }
  FrameworkElement Care(){
   var stack=new StackPanel();
   stack.Children.Add(Caption("桌面行为"));
   stack.Children.Add(Group(3,Chip(cfg.Wander?"自由散步":"原地休息",()=>{cfg.Wander=!cfg.Wander;goal=x;wait=Now+1;Save();Page(2);},cfg.Wander),
    Chip(cfg.Proactive?"主动搭话":"安静陪伴",()=>{cfg.Proactive=!cfg.Proactive;Schedule();Save();Page(2);},cfg.Proactive),
    Chip(cfg.OnTop?"始终置顶":"普通层级",()=>{Topmost=cfg.OnTop=!cfg.OnTop;Save();Page(2);},cfg.OnTop)));
   stack.Children.Add(Group(2,Chip(cfg.WalkDock?"沿 Dock 行走":"屏幕底部行走",()=>{
    cfg.WalkDock=!cfg.WalkDock;goal=x;wait=Now+1;PlacePet();Save();Page(2);
   },cfg.WalkDock),Text("Dock 隐藏时回到底部",12,Hint)));
   stack.Children.Add(Caption("主动搭话间隔  ·  随机浮动约 20%"));
   var times=Group(4);
   foreach(int period in new[]{1,5,15,30}){
    int minutes=period;times.Children.Add(Chip(minutes+" 分钟",()=>{cfg.Interval=minutes;cfg.Proactive=true;Schedule();Save();Page(2);},minutes==cfg.Interval&&cfg.Proactive));
   }
   stack.Children.Add(times);
   stack.Children.Add(Group(2,Chip(cfg.ScreenAware?"屏幕感知 · 开":"屏幕感知 · 关",()=>{
    cfg.ScreenAware=!cfg.ScreenAware;StopLive();WatchActivity();Save();Page(2);
   },cfg.ScreenAware),Text("本机实时识别应用\n画面分享需确认",12,Hint)));
   stack.Children.Add(Caption("屏幕感知仅在本机运行。要让模型看画面，请在对话中选择「看屏幕」。"));
   stack.Children.Add(Caption("全屏时暂时隐身。"));
   stack.Children.Add(Group(2,Chip("去散步",()=>{cfg.Wander=true;goal=x>(walkLeft+walkRight)*.5?walkLeft:walkRight;wait=Now+12;Save();panel.Close();until=0;}),
    Chip("退出桌宠",()=>{Save();Close();})));
   var credits=Text("角色原画与来源",12,Frost);credits.Cursor=Cursors.Hand;credits.Margin=new Thickness(6,13,0,0);
   credits.MouseLeftButtonUp+=(s,e)=>System.Diagnostics.Process.Start("notepad.exe","\""+Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Pet","Credits.txt")+"\"");
   stack.Children.Add(credits);
   return stack;
  }
  FrameworkElement Settings(){
   var bodyPanel=new StackPanel();
   var who=Caption(cfg.Name+"    /    角色设定   ·   每个角色单独保存");
   var role=Input(cfg.Persona,94);role.MaxLength=3200;
   bodyPanel.Children.Add(who);bodyPanel.Children.Add(role);
   bodyPanel.Children.Add(Caption("共享接口    /    OpenAI 兼容的 Chat Completions"));
   var endpoint=Input(cfg.Endpoint);var model=Input(cfg.Model);
   var key=new PasswordBox{Height=34,Margin=new Thickness(3),Background=Night,Foreground=Snow,CaretBrush=Frost,Padding=new Thickness(10,6,8,4),BorderThickness=new Thickness(0)};
   bool hasKey=!String.IsNullOrEmpty(cfg.Token);
   FrameworkElement keyField=key;
   if(hasKey){
    var keyHint=Text("已加密保存 · 留空沿用原密钥",12,ColorOf("#6F80A3"));
    keyHint.Margin=new Thickness(13,0,8,0);keyHint.IsHitTestVisible=false;
    key.PasswordChanged+=(s,e)=>keyHint.Visibility=key.Password.Length==0?Visibility.Visible:Visibility.Collapsed;
    var keyHost=new Grid();keyHost.Children.Add(key);keyHost.Children.Add(keyHint);
    keyField=keyHost;
   }
   foreach(var pair in new[]{new{title="接口地址",field=(FrameworkElement)endpoint},new{title="模型名称",field=(FrameworkElement)model},new{title=hasKey?"已存密钥":"密钥",field=keyField}}){
    var row=new DockPanel();var fieldName=Text(pair.title,12,Hint);fieldName.Width=66;fieldName.Margin=new Thickness(5,0,0,0);
    row.Children.Add(fieldName);row.Children.Add(pair.field);bodyPanel.Children.Add(row);
   }
   var status=Text("地址例 https://api.openai.com/v1 或 http://localhost:1234/v1。密钥在本机加密保存。"+(hasKey?"留空沿用原密钥。":""),12,Hint);
   status.Margin=new Thickness(5,5,5,5);bodyPanel.Children.Add(status);
   Action clear=()=>{StopLive();cfg.Model=cfg.Token=cfg.Endpoint="";Save();if(request!=null)request.Cancel();histories.Clear();Page(3);};
   bodyPanel.Children.Add(Group(3,Chip("恢复人设",()=>role.Text=Preferences.Prompts[cfg.Actor]),
    Chip("断开接口",clear),Chip("保存设置",()=>{
     string url=endpoint.Text.Trim(),which=model.Text.Trim();
     try{
      if(String.IsNullOrWhiteSpace(role.Text))throw new ArgumentException("请填写角色设定。");
      if(url!=""||which!=""){
       if(which=="")throw new ArgumentException("请填写模型名称。");
       url=Dialogue.Address(url).AbsoluteUri;
      }
      bool changed=url!=cfg.Endpoint||which!=cfg.Model;
      if(url!=cfg.Endpoint&&hasKey&&key.Password.Length==0&&url!="")throw new ArgumentException("更换地址时请重新输入密钥，或先断开接口。");
      string token=url==""?"":key.Password.Length==0?cfg.Token:Preferences.LockKey(key.Password.Trim());
      if(request!=null)request.Cancel();
      if(changed){StopLive();histories.Clear();}else if(cfg.Persona!=role.Text)histories.Remove(cfg.Actor);
      cfg.Endpoint=url;cfg.Model=which;cfg.Token=token;cfg.Roles[cfg.Name]=role.Text.Trim();
      Save();Page(0);Message("设置已保存。",false);
     }catch(ArgumentException ex){status.Text=ex.Message;}
     catch(CryptographicException){status.Text="密钥保存失败，请检查 Windows 账户。";}
    },true)));
   return bodyPanel;
  }
 }
}