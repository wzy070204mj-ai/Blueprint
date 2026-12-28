using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Drawing=System.Drawing;
using Forms=System.Windows.Forms;

namespace BlueprintPet {
 partial class Pet {
  string activity;
  int observed;
  byte[] preview;
  bool capturing;
  double liveUntil,nextSample;
  int lastFrameHash;
  static int FrameHash(byte[] frame){
   int hash=17;
   foreach(byte b in frame)hash=unchecked(hash*31+b);
   return hash;
  }
  readonly Button liveBadge=Chip("实时分享 · 停止",()=>{},true,26);
  void StopLive(){
   liveUntil=0;liveBadge.Visibility=Visibility.Collapsed;
   if(request!=null)request.Cancel();
  }
  void WatchLive(){
   if(liveUntil==0)return;
   if(!cfg.ScreenAware||!cfg.Configured||Now>=liveUntil){StopLive();return;}
   if(panel!=null||fullScreen||request!=null||Now<nextSample)return;
   nextSample=Now+60;
   try{
    var frame=CaptureScreen();
    int hash=FrameHash(frame);
    if(hash==lastFrameHash)return;
    lastFrameHash=hash;
    SendMessage("结合刚才的画面，和我正在做的事聊一句。",Convert.ToBase64String(frame));
   }catch(System.ComponentModel.Win32Exception){StopLive();}
    catch(System.Runtime.InteropServices.ExternalException){StopLive();}
    catch(ArgumentException){StopLive();}
  }
  void WatchActivity(){
   if(!cfg.ScreenAware){observed=0;activity=null;return;}
   int processId;
   GetWindowThreadProcessId(GetForegroundWindow(),out processId);
   if(processId==observed||processId==0)return;
   try{
    using(var process=Process.GetProcessById(processId)){
     string app=process.ProcessName.ToLowerInvariant();
     if(app.StartsWith("blue")||app=="petcheck")return;
     observed=processId;
     switch(app){
      case "code":case "cursor":case "devenv":case "idea64":case "pycharm64":
       activity="在写代码呀？要不要我陪你检查一下思路？";break;
      case "winword":case "wps":case "notepad":case "typora":
       activity="在写东西吗？我安静坐一会儿，等你写完这段。";break;
      case "chrome":case "msedge":case "firefox":case "brave":
       activity="在浏览网页呀，看到有趣的东西了吗？";break;
      case "blender":case "sldworks":case "photoshop":
       activity="在做设计呀？我想看看你的新作品。";break;
      case "codex":case "antigravity":case "orca":
       activity="在和另一个助手忙活呀？也给我留个小任务吧。";break;
      default:activity=null;break;
     }
    }
   }catch(ArgumentException){activity=null;}catch(InvalidOperationException){activity=null;}
  }
  static byte[] CaptureScreen(){
   var bounds=Forms.Screen.PrimaryScreen.Bounds;
   int width=Math.Min(1280,bounds.Width);
   int height=Math.Max(1,bounds.Height*width/bounds.Width);
   using(var screen=new Drawing.Bitmap(bounds.Width,bounds.Height))
   using(var output=new Drawing.Bitmap(width,height))
   using(var stream=new MemoryStream()){
#if !PET_TEST
    using(var g=Drawing.Graphics.FromImage(screen))
     g.CopyFromScreen(bounds.Location,Drawing.Point.Empty,bounds.Size);
#endif
    using(var g=Drawing.Graphics.FromImage(output)){
     g.InterpolationMode=Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
     g.DrawImage(screen,0,0,width,height);
    }
    output.Save(stream,Drawing.Imaging.ImageFormat.Jpeg);
    return stream.ToArray();
   }
  }
  async void SeeScreen(bool live){
   if(capturing||request!=null||panel==null)return;
   if(!cfg.ScreenAware){Message("先在「陪伴」里打开屏幕感知吧。",false);return;}
   if(!cfg.Configured){
    Message((activity??"我暂时没认出这个应用。")+" 接入支持图片的模型后，我就能看你分享的画面了。",false);
    return;
   }
   var owner=panel;
   var chat=page.Content;
   capturing=true;
   owner.Opacity=0;
   double before=Opacity;
   Opacity=0;
   byte[] picture=null;
   try{
    await Task.Delay(120);
    if(panel==owner&&cfg.ScreenAware)picture=CaptureScreen();
   }catch(System.ComponentModel.Win32Exception){}catch(ArgumentException){}catch(System.Runtime.InteropServices.ExternalException){}
   finally{
    Opacity=before;owner.Opacity=1;capturing=false;
   }
   if(panel!=owner||page.Content!=chat||request!=null||!cfg.ScreenAware)return;
   if(picture==null){Message("没能获取主屏画面，请再试一次。",false);return;}
   preview=picture;
   var bitmap=new BitmapImage();
   using(var stream=new MemoryStream(preview)){
    bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=stream;bitmap.EndInit();
   }
   var stack=new StackPanel();
   stack.Children.Add(Caption(live?"实时分享主屏 · 10 分钟后自动结束":"主屏幕预览  ·  仅发送这张图"));
   stack.Children.Add(new Border{Background=Night,CornerRadius=new CornerRadius(12),Padding=new Thickness(6),Child=new Image{Source=bitmap,Height=live?158:212,Stretch=Stretch.Uniform}});
   stack.Children.Add(Caption("确认后发给 "+Dialogue.Address(cfg.Endpoint).Host+"  ·  "+cfg.Model));
   if(live)stack.Children.Add(Text("开启后立即发送，之后每分钟检查一次，只分享有变化的画面。关闭对话后继续，点桌宠上方「停止」可结束。",12,Hint));
   var question=Input(draft.Text.Trim().Length>0?draft.Text.Trim():"看看我在做什么，跟我聊两句吧。",54);
   question.MaxLength=3500;
   stack.Children.Add(question);
   stack.Children.Add(Group(2,Chip("取消",()=>Page(0)),Chip(live?"开始实时分享":"发送这张图",()=>{
    if(preview==null||!cfg.ScreenAware||request!=null)return;
    string data=Convert.ToBase64String(preview);
    string prompt=question.Text.Trim();
    if(live){
     lastFrameHash=FrameHash(preview);
     liveUntil=Now+600;
     nextSample=Now+60;
     liveBadge.Visibility=Visibility.Visible;
    }
    Page(0);
    draft.Clear();
    SendMessage(prompt.Length>0?prompt:"看看我在做什么？",data);
   },true)));
   page.Content=stack;
  }
 }
}