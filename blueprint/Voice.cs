using System;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Speech.Recognition;
using System.Threading;
using System.Text.RegularExpressions;
class Voice {
 static int Rank(string name){
  if(name==null)return 0;
  var n=Regex.Replace(Regex.Replace(name.Trim(),@"\s*[(（][\^⇧⌘A-Za-z+ ]+[)）]$",""),@"\s+"," ").ToLowerInvariant();
  if(Regex.IsMatch(n,@"^(进入|开启|启动|开始|打开|使用|切换到)?(语音模式|语音聊天|实时语音|语音通话|语音对话|实时语音对话|高级语音模式)$|^((open|start|enter|use|switch to) )?(voice mode|advanced voice mode|voice chat|voice conversation|gemini live|talk live|voice)$|^voice-mode-button$"))return 2;
  return Regex.IsMatch(n,@"^(开启|开始|使用|打开)?(语音输入|听写|语音转文字)$|^(start |use )?(voice dictation|dictation|dictate|voice input|speech to text)$|^dictate-button$")?1:0;
 }
 static bool Activate(IntPtr h,Client c,bool inspect,Stopwatch watch){
  var root=AutomationElement.FromHandle(h);
  var buttons=root.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button));
    bool qvoice=c.Id=="千问"&&!buttons.Cast<AutomationElement>().Any(x=>x.Current.Name=="登录"&&!x.Current.IsOffscreen);
  if(c.Id=="MiniMax"){
   var send=buttons.Cast<AutomationElement>().FirstOrDefault(x=>!x.Current.IsOffscreen&&x.Current.Name=="发送消息"&&!x.Current.IsEnabled);
   if(send!=null){
    var r=send.Current.BoundingRectangle;
    var near=buttons.Cast<AutomationElement>().Where(x=>{var t=x.Current;var a=t.BoundingRectangle;return t.IsEnabled&&!t.IsOffscreen&&String.IsNullOrEmpty(t.Name)&&a.Width>10&&Math.Abs(a.Top+a.Height/2-r.Top-r.Height/2)<5&&r.Left>=a.Right-1&&r.Left-a.Right<16;}).ToList();
    object mic;
    if(near.Count==1&&near[0].TryGetCurrentPattern(InvokePattern.Pattern,out mic)&&Target.GetForegroundWindow()==h&&Target.Find(c)==h&&watch.ElapsedMilliseconds<6000){
     if(!inspect)((InvokePattern)mic).Invoke();return true;
    }
   }
  }
  int best=0;AutomationElement hit=null;Action invoke=null;
  foreach(AutomationElement b in buttons){
   try{
    var v=b.Current;if(v.IsOffscreen||!v.IsEnabled)continue;
    if(Regex.IsMatch(v.Name,@"(?i)停止语音输入|停止听写|结束语音|退出语音|停止录音|stop dictation|end voice|stop recording|exit voice"))return true;
    if(inspect&&Regex.IsMatch(v.Name+v.HelpText+v.AutomationId,"(?i)语音|听写|麦克风|说话|voice|micr|dictat|speech"))Console.WriteLine(v.Name+" / "+v.HelpText+" / "+v.AutomationId);int r=Math.Max(Rank(v.Name),Rank(v.HelpText));if(qvoice&&v.Name=="开启 Voice Agent")r=2;if(string.IsNullOrWhiteSpace(v.Name))r=Math.Max(r,Rank(v.AutomationId));
        object obj;
    if(r>best){
     if(b.TryGetCurrentPattern(InvokePattern.Pattern,out obj))invoke=((InvokePattern)obj).Invoke;
     else if(b.TryGetCurrentPattern(TogglePattern.Pattern,out obj)){var toggle=(TogglePattern)obj;if(toggle.Current.ToggleState==ToggleState.On)return true;invoke=toggle.Toggle;}
     else continue;
     best=r;hit=b;
    }
   }catch(ElementNotAvailableException){}
  }
  if(inspect){Console.WriteLine("buttons="+buttons.Count+" rank="+best);return best>0;}
  if(hit==null||watch.ElapsedMilliseconds>6000||Target.Find(c)!=h||Target.GetForegroundWindow()!=h||hit.Current.IsOffscreen||!hit.Current.IsEnabled)return false;
  invoke.Invoke();return true;
 }
 [STAThread]static void Main(string[] args){
  if(args.Length>=1&&args[0]=="settings"){CloudSpeech.ShowSettings();return;}
  if(args.Length<2)return;
  try{
   var c=Client.Available().FirstOrDefault(x=>x.Id==args[0]);if(c==null){IslandDictation.Run(null,IntPtr.Zero,"找不到该本机客户端，请右键重新选择");return;}
   if(args[1]=="inspect"){Activate(Target.Find(c),c,true,Stopwatch.StartNew());return;}
   bool first;using(var gate=new Mutex(true,@"Local\BlueInvoke_"+c.Id,out first)){
    if(!first)return;
    var h=Target.Open(c);
    if(h==IntPtr.Zero){IslandDictation.Run(c,h);return;}
    if(args[1]=="local"){IslandDictation.Run(c,h);return;}if(args[1]!="voice")return;
    var watch=Stopwatch.StartNew();
    for(int i=0;i<5&&watch.ElapsedMilliseconds<5300;i++){
     Thread.Sleep(450);
     if(Target.GetForegroundWindow()!=h)break;
     try{if(Activate(h,c,false,watch))return;}catch(ElementNotAvailableException){}catch{break;}
    }
    if(Target.GetForegroundWindow()==h)IslandDictation.Run(c,h);
   }
  }catch{try{IslandDictation.Run(null,IntPtr.Zero,"无法打开客户端或语音服务");}catch{}}
 }
}






