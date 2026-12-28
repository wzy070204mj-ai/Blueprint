using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Speech.Recognition;
using System.IO;
using System.Runtime.InteropServices;
class IslandDictation {
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int k);
 static void Banner(VoiceLink link,string name,string message,int mode,int ms){
  var sw=Stopwatch.StartNew();
  while(sw.ElapsedMilliseconds<ms&&link.Ready){
   if(link.Write(name,message,0,mode)!=0)break;
   Thread.Sleep(75);
  }
 }
 static bool Connect(VoiceLink link){
  if(link.Ready)return true;
  Thread.Sleep(185);
  if(!link.Ready)Process.Start(new ProcessStartInfo(Path.Combine(Client.Root,"BlueIsland.exe")){UseShellExecute=false,WorkingDirectory=Client.Root});
  for(int i=0;i<35&&!link.Ready;i++)Thread.Sleep(75);
  return link.Ready;
 }
 public static void Run(Client c,IntPtr target,string error=null){
  bool first;
  using(var gate=new Mutex(true,VoiceLink.Key+"Writer",out first)){
   if(!first)return;
   using(var link=new VoiceLink()){
    if(!Connect(link))return;
    link.Reset();
    try{
     if(error!=null){Banner(link,"Blueprint Voice",error,3,3300);return;}
     if(target==IntPtr.Zero){Banner(link,c.Name,"请先打开客户端主窗口",3,2800);return;}
     var title=Target.Title(target);
     var vcfg=VoiceConfig.Load();
     string text=vcfg.Ready?CloudSpeech.ListenCloud(link,c,target,vcfg):Listen(link,c,target);
     if(string.IsNullOrEmpty(text)||!link.Ready)return;
     var sw=Stopwatch.StartNew();bool clicked=false,initial=true;
     while(sw.ElapsedMilliseconds<20000&&link.Ready){
      bool attempt=initial;initial=false;
      if(attempt||clicked&&GetAsyncKeyState(1)>=0){
       clicked=false;
       if(Target.Find(c)!=target||Target.Title(target)!=title){
        Banner(link,c.Name+"   ·   会话已切换","已停止填入，避免写入其他会话",3,3100);return;
       }
       try{
        if(Composer.Fill(c,target,text,!attempt)){
         Banner(link,c.Name+"   ·   已填入",text,2,1450);return;
        }
       }catch{}
      }
      if(link.Write("请点击 "+c.Name+" 的空白输入框",text,0,4)==2)return;
      if(GetAsyncKeyState(1)<0&&Target.GetForegroundWindow()==target)clicked=true;
      Thread.Sleep(30);
     }
     Banner(link,c.Name+"   ·   未填入","未找到空白输入框，请重新听写",3,2900);
    }catch(Exception ex){Banner(link,"Blueprint Voice",string.IsNullOrWhiteSpace(ex.Message)?"听写未完成，请检查麦克风和识别配置":ex.Message,3,3600);}
    finally{link.Reset();}
   }
  }
 }
 static int SampleLevel(RecognitionResult result){
  try{
   var audio=result.Audio;
   if(audio==null||audio.Format.BitsPerSample!=16)return 0;
   using(var data=new MemoryStream()){
    audio.WriteToAudioStream(data);
    var b=data.GetBuffer();int count=(int)data.Length;
    double energy=0;int n=0;
    for(int i=Math.Max(0,count-6400);i+1<count;i+=2){double x=BitConverter.ToInt16(b,i);energy+=x*x;n++;}
    return Math.Min(100,(int)(Math.Sqrt(energy/Math.Max(1,n))/64));
   }
  }catch{return 0;}
 }
 static string Listen(VoiceLink link,Client c,IntPtr target){
  link.Write(c.Name+"   ·   本机听写","正在准备麦克风…",0,0);
  var rec=SpeechRecognitionEngine.InstalledRecognizers().First(x=>x.Culture.Name=="zh-CN");
  var guard=new object();int level=0;string final="",partial="";
  var sw=Stopwatch.StartNew();long finishAt=long.MaxValue,lastLevel=0;
  bool completed=false,failed=false,finishing=false,cancelled=false,explicitEnd=false;
  using(var meter=new VoiceMeter())using(var current=new SpeechRecognitionEngine(rec)){
   current.LoadGrammar(new DictationGrammar());
   current.InitialSilenceTimeout=TimeSpan.FromSeconds(12);
   current.AudioLevelUpdated+=(s,e)=>{lock(guard){level=e.AudioLevel;lastLevel=sw.ElapsedMilliseconds;}};
   current.SpeechDetected+=(s,e)=>{lock(guard)finishAt=long.MaxValue;};
   current.SpeechHypothesized+=(s,e)=>{int rms=SampleLevel(e.Result);lock(guard){if(level==0||sw.ElapsedMilliseconds-lastLevel>200){level=rms;lastLevel=sw.ElapsedMilliseconds;}partial=e.Result.Text;finishAt=long.MaxValue;}};
   current.SpeechRecognitionRejected+=(s,e)=>{lock(guard){partial="";if(final.Length>0)finishAt=sw.ElapsedMilliseconds+1800;}};
   current.SpeechRecognized+=(s,e)=>{int rms=SampleLevel(e.Result);lock(guard){if(level==0||sw.ElapsedMilliseconds-lastLevel>200){level=rms;lastLevel=sw.ElapsedMilliseconds;}final+=e.Result.Text;partial="";finishAt=sw.ElapsedMilliseconds+1800;}};
   current.RecognizeCompleted+=(s,e)=>{lock(guard){completed=true;failed=e.Error!=null;}};
   if(!link.Ready||link.Write(c.Name+"   ·   本机听写","正在准备麦克风…",0,0)==2)return null;
   current.SetInputToDefaultAudioDevice();
   current.RecognizeAsync(RecognizeMode.Multiple);
   long deadline=62000;
   while(true){
    string words;bool end;int volume;
    lock(guard){
     if(completed)break;
     words=final+partial;volume=sw.ElapsedMilliseconds-lastLevel<200?level:0;
     end=sw.ElapsedMilliseconds>=finishAt||sw.ElapsedMilliseconds>=60000;
    }
    volume=Math.Max(volume,meter.Peak());var cmd=link.Write(c.Name+(finishing?"   ·   正在识别":"   ·   正在听写"),words.Length>0?words:"请说话…",volume,finishing?0:1);
    if(cmd==2||!link.Ready){cancelled=true;current.RecognizeAsyncCancel();break;}
    if(!finishing&&(cmd==1||end)){
     finishing=true;explicitEnd=cmd==1;deadline=sw.ElapsedMilliseconds+2600;current.RecognizeAsyncStop();
    }
    if(sw.ElapsedMilliseconds>deadline){current.RecognizeAsyncCancel();break;}
    Thread.Sleep(30);
   }
  }
  if(cancelled)return null;
  if(failed||string.IsNullOrWhiteSpace(final)){Banner(link,c.Name,failed?"麦克风不可用，请检查设备":"没听清，请再试一次",3,2400);return null;}
  if(explicitEnd&&Target.Find(c)==target){Target.Focus(target);Thread.Sleep(120);}
  return final;
 }
}




