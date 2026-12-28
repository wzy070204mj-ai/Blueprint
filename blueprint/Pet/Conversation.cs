using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace BlueprintPet {
 partial class Pet {
  Button send;
  StackPanel log;
  ScrollViewer scroll;
  TextBox draft;
  Border voiceHost;
  TextBlock voiceBar;
  bool voiceMode;
  CancellationTokenSource voiceCancel;
  SenseVoiceEngine speechEngine;
  readonly Dictionary<int,string> drafts=new Dictionary<int,string>();
  void Message(string value,bool mine){
   var line=Text(value,14);
   line.LineHeight=22;line.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
   log.Children.Add(new Border{Background=mine?Selected:Surface,MaxWidth=308,
    HorizontalAlignment=mine?HorizontalAlignment.Right:HorizontalAlignment.Left,
    CornerRadius=mine?new CornerRadius(17,17,5,17):new CornerRadius(17,17,17,5),
    Margin=new Thickness(4,5,4,4),Padding=new Thickness(13,8,13,8),Child=line});
   scroll.ScrollToEnd();
  }
  FrameworkElement ChatPage(){
   int id=cfg.Actor;
   var area=new DockPanel();
   var head=new DockPanel{Margin=new Thickness(4,3,4,10)};
   var icon=new Image{Source=Character.Sprite(id,0,85),Width=45,Height=46,Margin=new Thickness(0,0,10,0)};
   head.Children.Add(icon);
   var clear=Chip("清空",()=>{if(request!=null)request.Cancel();histories.Remove(id);Page(0);},false,29);
   DockPanel.SetDock(clear,Dock.Right);head.Children.Add(clear);
   var name=Text(cfg.Name,16);name.FontWeight=FontWeights.SemiBold;
   var info=Text(cfg.Configured?cfg.Model:"本地互动  ·  点击配置对话接口",12,Frost);
   info.TextWrapping=TextWrapping.NoWrap;info.TextTrimming=TextTrimming.CharacterEllipsis;
   info.Cursor=Cursors.Hand;info.MouseLeftButtonUp+=(s,e)=>Page(3);
   head.Children.Add(new StackPanel{Children={name,info},VerticalAlignment=VerticalAlignment.Center});
   DockPanel.SetDock(head,Dock.Top);area.Children.Add(head);
   string value;drafts.TryGetValue(id,out value);
   draft=Input(value??"",53);draft.MaxLength=3500;
   draft.TextChanged+=(s,e)=>drafts[id]=((TextBox)s).Text;
   draft.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.None){e.Handled=true;Submit();}};
   draft.Loaded+=(s,e)=>((TextBox)s).Focus();
   send=Chip(request==null?"发送":"停止",Submit,true,44);send.Width=67;
   var entry=new DockPanel{Margin=new Thickness(0,8,0,0)};DockPanel.SetDock(send,Dock.Right);entry.Children.Add(send);entry.Children.Add(draft);
   DockPanel.SetDock(entry,Dock.Bottom);area.Children.Add(entry);
   var quick=Group(3,
    Chip(voiceMode?"关闭语音":"语音模式",ToggleVoiceMode,voiceMode),
    Chip("看屏幕",()=>SeeScreen(false)),
    Chip(liveUntil>Now?"停止实时":"实时互动",()=>{
     if(liveUntil>Now){StopLive();Page(0);}else SeeScreen(true);
    },liveUntil>Now));
   DockPanel.SetDock(quick,Dock.Bottom);area.Children.Add(quick);
   voiceBar=Text("语音模式 · SenseVoice 中文离线识别已开启",12,Frost);
   voiceHost=new Border{Background=ColorOf("#223254"),BorderBrush=ColorOf("#4E79B8"),BorderThickness=new Thickness(1),
    CornerRadius=new CornerRadius(12),Padding=new Thickness(10,5,10,5),Margin=new Thickness(3,4,3,4),
    Visibility=voiceMode?Visibility.Visible:Visibility.Collapsed,Child=voiceBar};
   DockPanel.SetDock(voiceHost,Dock.Bottom);area.Children.Add(voiceHost);
   log=new StackPanel();
   scroll=new ScrollViewer{Content=log,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Margin=new Thickness(0,0,0,6)};
   area.Children.Add(scroll);
   List<KeyValuePair<string,string>> history;
   if(!histories.TryGetValue(id,out history)||history.Count==0)Message(Preferences.Lines[id],false);
   else foreach(var turn in history)Message(turn.Value,turn.Key=="user");
   return area;
  }
  void Submit(){
   if(request!=null){request.Cancel();return;}
   string message=draft.Text.Trim();
   if(message.Contains("看屏幕")||message.Contains("我在干什么")||message.Contains("我在做什么")){
    SeeScreen(false);return;
   }
   SendMessage(message,null);
  }
  async void SendMessage(string message,string image){
   if(message.Length==0)return;
   int id=cfg.Actor;
   if(image==null)draft.Clear();
   if(panel!=null&&tab==0)Message(message,true);
   List<KeyValuePair<string,string>> history;
   if(!histories.TryGetValue(id,out history))histories[id]=history=new List<KeyValuePair<string,string>>();
   if(!cfg.Configured){
    string line=message.Contains("你好")||message.Contains("嗨")||message.Contains("早安")?
     "你好呀，我是 "+cfg.Name+"。"+Preferences.Lines[id]:
     "我现在用本机陪你聊天。去「人设 / API」接上模型后，就能自由对话了。";
    Message(line,false);
    return;
   }
   var call=new CancellationTokenSource();
   request=call;send.Content="停止";

   try{
    string reply=await Dialogue.Reply(cfg,history,message,"角色 "+cfg.Name+"，正在桌面上陪伴用户。",call.Token,image);
    if(call.IsCancellationRequested||id!=cfg.Actor)return;
    history.Add(new KeyValuePair<string,string>("user",message));
    history.Add(new KeyValuePair<string,string>("assistant",reply));
    if(history.Count>40)history.RemoveRange(0,2);
    if(panel!=null&&tab==0)Message(reply,false);
    if(panel==null)Say(reply,8);
   }catch(Exception ex){
    if(!call.IsCancellationRequested&&id==cfg.Actor){
     if(image==null)drafts[id]=message;
     string issue=ex is TaskCanceledException?"请求超时，可以重试。":ex is CryptographicException?"请重新保存 API 密钥。":
      ex is InvalidOperationException&&ex.Message.StartsWith("接口返回")?ex.Message:"没有收到可用回复，请检查接口和模型格式。";
     if(image!=null)issue+=" 请确认模型支持图片输入。";
     if(panel!=null&&tab==0){Message(issue,false);if(image==null&&draft.Text.Length==0)draft.Text=message;}
     if(panel==null)Say(issue,6);
     if(image!=null&&liveUntil>Now)StopLive();
    }
   }finally{
    request=null;call.Dispose();
    if(send!=null)send.Content="发送";
   }
  }
  void SetVoiceStatus(string text){
   Dispatcher.BeginInvoke((Action)(()=>{
    if(voiceBar!=null)voiceBar.Text=text;
    if(voiceHost!=null)voiceHost.Visibility=voiceMode?Visibility.Visible:Visibility.Collapsed;
   }));
  }
  void StopVoiceMode(){
   voiceMode=false;
   if(voiceCancel!=null){try{voiceCancel.Cancel();voiceCancel.Dispose();}catch{}voiceCancel=null;}
   if(voiceHost!=null)voiceHost.Visibility=Visibility.Collapsed;
  }
  void ToggleVoiceMode(){
   if(voiceMode){StopVoiceMode();if(panel!=null&&tab==0)Page(0);return;}
   if(!SenseVoiceEngine.Available){
    Message("尚未检测到本地中文语音模型（Speech\\sense-voice\\model.int8.onnx）。",false);
    return;
   }
   voiceMode=true;
   var cts=voiceCancel=new CancellationTokenSource();
   if(panel!=null&&tab==0)Page(0);
   SetVoiceStatus("🎙 正在加载 SenseVoice 中文模型…");
   if(speechEngine==null)speechEngine=new SenseVoiceEngine();
   Task.Run(()=>VoiceLoop(cts.Token));
  }
  void VoiceLoop(CancellationToken cancel){
   try{
    speechEngine.EnsureStarted(cancel);
    while(!cancel.IsCancellationRequested&&voiceMode){
     while(request!=null&&!cancel.IsCancellationRequested&&voiceMode){
      SetVoiceStatus("💬 等待桌宠回复中…");
      Thread.Sleep(120);
     }
     if(cancel.IsCancellationRequested||!voiceMode)break;
     string wav=null;
     bool spoke=false;
     double noise=4.0;
     var sw=System.Diagnostics.Stopwatch.StartNew();
     long lastSpeech=0;
     using(var rec=new PetRecorder()){
      SetVoiceStatus("🎙 正在聆听，请直接说话…");
      while(!cancel.IsCancellationRequested&&voiceMode){
       int lvl=rec.Level;
       if(!spoke){
        noise=noise*0.92+Math.Min(lvl,15)*0.08;
        if(lvl>Math.Max(10,noise*2.2+5)){spoke=true;lastSpeech=sw.ElapsedMilliseconds;}
       }else{
        if(lvl>Math.Max(8,noise*1.8+4))lastSpeech=sw.ElapsedMilliseconds;
        int bars=Math.Max(1,Math.Min(8,lvl/10));
        SetVoiceStatus("🎙 聆听中 "+new string('▮',bars)+string.Format("  {0:F1}s",sw.ElapsedMilliseconds/1000.0));
       }
       if(spoke&&sw.ElapsedMilliseconds-lastSpeech>=1250&&sw.ElapsedMilliseconds>=650)break;
       if(sw.ElapsedMilliseconds>=40000)break;
       Thread.Sleep(50);
      }
      if(!cancel.IsCancellationRequested&&voiceMode&&spoke)wav=rec.StopAndSaveWav();
     }
     if(cancel.IsCancellationRequested||!voiceMode)break;
     if(string.IsNullOrEmpty(wav))continue;
     try{
      SetVoiceStatus("✨ SenseVoice 正在识别…");
      string text=speechEngine.Transcribe(wav,cancel);
      if(!string.IsNullOrWhiteSpace(text)&&!cancel.IsCancellationRequested&&voiceMode){
       SetVoiceStatus("✓ 识别："+(text.Length>22?text.Substring(0,22)+"…":text));
       Dispatcher.Invoke(()=>{
        if(panel!=null&&tab==0){
         if(text.Contains("看屏幕")||text.Contains("我在干什么")||text.Contains("我在做什么"))SeeScreen(false);
         else SendMessage(text,null);
        }
       });
       Thread.Sleep(350);
      }
     }finally{
      try{if(System.IO.File.Exists(wav))System.IO.File.Delete(wav);}catch{}
     }
    }
   }catch(Exception ex){
    if(!cancel.IsCancellationRequested){
     Dispatcher.BeginInvoke((Action)(()=>{
      StopVoiceMode();
      if(panel!=null&&tab==0){Page(0);Message("语音模式已停止："+ex.Message,false);}
     }));
    }
   }
  }
 }
}