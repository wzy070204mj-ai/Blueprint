using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

sealed class VoiceConfig {
 public bool Enabled=true;
 public string Endpoint="https://api.siliconflow.cn/v1/audio/transcriptions";
 public string Model="FunAudioLLM/SenseVoiceSmall";
 public string Token="";
 public int SilenceMs=1400;

 public static string FilePath{get{return Client.Config("voice.json");}}
 public bool Ready{get{return Enabled&&!string.IsNullOrWhiteSpace(Endpoint)&&!string.IsNullOrWhiteSpace(Model)&&!string.IsNullOrWhiteSpace(Token);}}

 public static VoiceConfig Load(){
  try{
   if(File.Exists(FilePath)){
    var c=new JavaScriptSerializer().Deserialize<VoiceConfig>(File.ReadAllText(FilePath,Encoding.UTF8));
    if(c!=null){
     if(c.SilenceMs<600||c.SilenceMs>5000)c.SilenceMs=1400;
     return c;
    }
   }
  }catch{}
  return new VoiceConfig();
 }

 public void Save(){
  Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
  string json=new JavaScriptSerializer().Serialize(this);
  string tmp=FilePath+"."+Process.GetCurrentProcess().Id+".tmp";
  File.WriteAllText(tmp,json,new UTF8Encoding(false));
  if(File.Exists(FilePath))File.Replace(tmp,FilePath,null);
  else File.Move(tmp,FilePath);
 }

 public static string LockKey(string raw){
  return string.IsNullOrEmpty(raw)?"":Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(raw),null,DataProtectionScope.CurrentUser));
 }

 public string Unlock(){
  if(string.IsNullOrEmpty(Token))return "";
  return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(Token),null,DataProtectionScope.CurrentUser));
 }

 public static string NormalizeUrl(string raw){
  Uri uri;
  if(!Uri.TryCreate(raw.Trim(),UriKind.Absolute,out uri)||!(uri.Scheme=="https"||(uri.Scheme=="http"&&uri.IsLoopback)))
   throw new ArgumentException("请填写有效的 HTTPS 接口地址或本机 HTTP 地址。");
  string s=uri.AbsoluteUri.TrimEnd('/');
  if(!s.EndsWith("/audio/transcriptions",StringComparison.OrdinalIgnoreCase)&&!s.EndsWith("/transcriptions",StringComparison.OrdinalIgnoreCase))
   s+=uri.AbsolutePath=="/"?"/v1/audio/transcriptions":"/audio/transcriptions";
  return s;
 }
}

sealed class WaveRecorder:IDisposable {
 [StructLayout(LayoutKind.Sequential)]
 struct WaveFormatEx {
  public ushort FormatTag,Channels;
  public uint SamplesPerSec,AvgBytesPerSec;
  public ushort BlockAlign,BitsPerSample,Size;
 }
 [StructLayout(LayoutKind.Sequential)]
 struct WaveHdr {
  public IntPtr Data;
  public uint BufferLength,BytesRecorded;
  public IntPtr User;
  public uint Flags,Loops;
  public IntPtr Next,Reserved;
 }
 delegate void WaveInProc(IntPtr hwi,uint msg,IntPtr instance,IntPtr param1,IntPtr param2);

 [DllImport("winmm.dll")]static extern int waveInOpen(out IntPtr hwi,int deviceId,ref WaveFormatEx fmt,WaveInProc cb,IntPtr inst,uint flags);
 [DllImport("winmm.dll")]static extern int waveInPrepareHeader(IntPtr hwi,IntPtr hdr,int size);
 [DllImport("winmm.dll")]static extern int waveInUnprepareHeader(IntPtr hwi,IntPtr hdr,int size);
 [DllImport("winmm.dll")]static extern int waveInAddBuffer(IntPtr hwi,IntPtr hdr,int size);
 [DllImport("winmm.dll")]static extern int waveInStart(IntPtr hwi);
 [DllImport("winmm.dll")]static extern int waveInStop(IntPtr hwi);
 [DllImport("winmm.dll")]static extern int waveInReset(IntPtr hwi);
 [DllImport("winmm.dll")]static extern int waveInClose(IntPtr hwi);

 const uint CALLBACK_FUNCTION=0x00030000;
 const uint WIM_DATA=0x3C0;
 const int SampleRate=16000;
 const int ChunkBytes=1920; // 60ms @ 16kHz 16-bit mono
 const int BufferCount=6;

 IntPtr hWave;
 readonly WaveInProc callback;
 readonly IntPtr[] hdrPtrs=new IntPtr[BufferCount];
 readonly byte[][] rawBufs=new byte[BufferCount][];
 readonly GCHandle[] rawHandles=new GCHandle[BufferCount];
 readonly MemoryStream pcm=new MemoryStream();
 readonly object gate=new object();
 volatile bool stopping;
 public volatile int CurrentLevel;

 public WaveRecorder(){
  callback=OnData;
  var fmt=new WaveFormatEx{
   FormatTag=1,Channels=1,SamplesPerSec=SampleRate,BitsPerSample=16,BlockAlign=2,AvgBytesPerSec=SampleRate*2,Size=0
  };
  int res=waveInOpen(out hWave,-1,ref fmt,callback,IntPtr.Zero,CALLBACK_FUNCTION);
  if(res!=0)throw new InvalidOperationException("无法打开默认麦克风 (错误码 "+res+")");
  int hdrSize=Marshal.SizeOf(typeof(WaveHdr));
  for(int i=0;i<BufferCount;i++){
   rawBufs[i]=new byte[ChunkBytes];
   rawHandles[i]=GCHandle.Alloc(rawBufs[i],GCHandleType.Pinned);
   var hdr=new WaveHdr{Data=rawHandles[i].AddrOfPinnedObject(),BufferLength=(uint)ChunkBytes};
   hdrPtrs[i]=Marshal.AllocHGlobal(hdrSize);
   Marshal.StructureToPtr(hdr,hdrPtrs[i],false);
   waveInPrepareHeader(hWave,hdrPtrs[i],hdrSize);
   waveInAddBuffer(hWave,hdrPtrs[i],hdrSize);
  }
  waveInStart(hWave);
 }

 void OnData(IntPtr hwi,uint msg,IntPtr inst,IntPtr p1,IntPtr p2){
  if(msg!=WIM_DATA||p1==IntPtr.Zero)return;
  var hdr=(WaveHdr)Marshal.PtrToStructure(p1,typeof(WaveHdr));
  int recorded=(int)hdr.BytesRecorded;
  if(recorded>0){
   var buf=new byte[recorded];
   Marshal.Copy(hdr.Data,buf,0,recorded);
   double sum=0;int samples=recorded/2;
   for(int i=0;i+1<recorded;i+=2){double v=BitConverter.ToInt16(buf,i);sum+=v*v;}
   int rms=(int)Math.Sqrt(sum/Math.Max(1,samples));
   CurrentLevel=Math.Min(100,(int)(rms/55.0));
   lock(gate)pcm.Write(buf,0,recorded);
  }
  if(!stopping&&hWave!=IntPtr.Zero){
   try{waveInAddBuffer(hWave,p1,Marshal.SizeOf(typeof(WaveHdr)));}catch{}
  }
 }

 public byte[] StopAndGetWav(){
  stopping=true;
  if(hWave!=IntPtr.Zero){
   try{waveInStop(hWave);waveInReset(hWave);}catch{}
  }
  Thread.Sleep(40);
  byte[] raw;
  lock(gate)raw=pcm.ToArray();
  using(var ms=new MemoryStream(44+raw.Length))
  using(var bw=new BinaryWriter(ms)){
   bw.Write(Encoding.ASCII.GetBytes("RIFF"));
   bw.Write(36+raw.Length);
   bw.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
   bw.Write(16);
   bw.Write((short)1);
   bw.Write((short)1);
   bw.Write(SampleRate);
   bw.Write(SampleRate*2);
   bw.Write((short)2);
   bw.Write((short)16);
   bw.Write(Encoding.ASCII.GetBytes("data"));
   bw.Write(raw.Length);
   bw.Write(raw);
   return ms.ToArray();
  }
 }

 public void Dispose(){
  stopping=true;
  if(hWave!=IntPtr.Zero){
   try{waveInStop(hWave);waveInReset(hWave);}catch{}
   int hdrSize=Marshal.SizeOf(typeof(WaveHdr));
   for(int i=0;i<BufferCount;i++){
    if(hdrPtrs[i]!=IntPtr.Zero){
     try{waveInUnprepareHeader(hWave,hdrPtrs[i],hdrSize);}catch{}
     Marshal.FreeHGlobal(hdrPtrs[i]);hdrPtrs[i]=IntPtr.Zero;
    }
    if(rawHandles[i].IsAllocated)rawHandles[i].Free();
   }
   try{waveInClose(hWave);}catch{}
   hWave=IntPtr.Zero;
  }
  pcm.Dispose();
 }
}

static class CloudSpeech {
 static readonly HttpClient http=new HttpClient{Timeout=TimeSpan.FromSeconds(35)};
 static CloudSpeech(){
  try{ServicePointManager.SecurityProtocol|=(SecurityProtocolType)3072|(SecurityProtocolType)12288;}
  catch{try{ServicePointManager.SecurityProtocol|=(SecurityProtocolType)3072;}catch{}}
 }

 public static string Transcribe(VoiceConfig cfg,byte[] wavBytes){
  string url=VoiceConfig.NormalizeUrl(cfg.Endpoint);
  string key=cfg.Unlock();
  using(var form=new MultipartFormDataContent()){
   var file=new ByteArrayContent(wavBytes);
   file.Headers.ContentType=new MediaTypeHeaderValue("audio/wav");
   form.Add(file,"file","speech.wav");
   form.Add(new StringContent(cfg.Model.Trim()),"model");
   form.Add(new StringContent("zh"),"language");
   using(var req=new HttpRequestMessage(HttpMethod.Post,url){Content=form}){
    if(!string.IsNullOrEmpty(key))req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
    var res=http.SendAsync(req).GetAwaiter().GetResult();
    string raw=res.Content.ReadAsStringAsync().GetAwaiter().GetResult();
    if(!res.IsSuccessStatusCode){
     string msg=ExtractError(raw);
     throw new InvalidOperationException("云端语音返回 "+(int)res.StatusCode+(string.IsNullOrEmpty(msg)?"":"："+msg));
    }
    string text=ExtractText(raw);
    return CleanTags(text);
   }
  }
 }

 static string ExtractText(string raw){
  try{
   var obj=new JavaScriptSerializer().DeserializeObject(raw) as Dictionary<string,object>;
   if(obj!=null&&obj.ContainsKey("text"))return Convert.ToString(obj["text"])??"";
  }catch{}
  return raw!=null?raw.Trim():"";
 }

 static string ExtractError(string raw){
  try{
   var obj=new JavaScriptSerializer().DeserializeObject(raw) as Dictionary<string,object>;
   if(obj!=null){
    object e;
    if(obj.TryGetValue("error",out e)){
     var ed=e as Dictionary<string,object>;
     if(ed!=null&&ed.ContainsKey("message"))return Short(Convert.ToString(ed["message"]));
     if(e!=null)return Short(Convert.ToString(e));
    }
    if(obj.ContainsKey("message"))return Short(Convert.ToString(obj["message"]));
   }
  }catch{}
  return "";
 }

 static string Short(string s){
  if(string.IsNullOrWhiteSpace(s))return "";
  s=s.Trim();
  return s.Length>80?s.Substring(0,80)+"…":s;
 }

 static string CleanTags(string text){
  if(string.IsNullOrWhiteSpace(text))return "";
  // 去掉 SenseVoice 等模型可能附带的 <|zh|><|NEUTRAL|><|Speech|> 情感/语种标记
  string cleaned=Regex.Replace(text,@"<\|[^|>]+\|>","");
  return cleaned.Trim();
 }

 public static string ListenCloud(VoiceLink link,Client c,IntPtr target,VoiceConfig cfg){
  link.Write(c.Name+"   ·   云端听写","正在准备麦克风…",0,0);
  byte[] wav;
  bool cancelled=false,explicitEnd=false,spoke=false;
  var sw=Stopwatch.StartNew();
  long lastSpeech=0;
  double noiseFloor=4.0;

  using(var meter=new VoiceMeter())using(var rec=new WaveRecorder()){
   if(!link.Ready||link.Write(c.Name+"   ·   云端听写","请说话…",0,1)==2)return null;
   while(true){
    int lvl=Math.Max(rec.CurrentLevel,meter.Peak());
    if(!spoke){
     noiseFloor=noiseFloor*0.92+Math.Min(lvl,15)*0.08;
     if(lvl>Math.Max(10,noiseFloor*2.2+5)){spoke=true;lastSpeech=sw.ElapsedMilliseconds;}
    }else{
     if(lvl>Math.Max(8,noiseFloor*1.8+4))lastSpeech=sw.ElapsedMilliseconds;
    }

    string hint=spoke?string.Format("正在聆听… {0:F1}s（停顿自动结束）",sw.ElapsedMilliseconds/1000.0):"请说话…";
    int cmd=link.Write(c.Name+"   ·   云端听写",hint,lvl,1);
    if(cmd==2||!link.Ready){cancelled=true;break;}
    if(cmd==1){explicitEnd=true;break;}
    if(spoke&&sw.ElapsedMilliseconds-lastSpeech>=cfg.SilenceMs&&sw.ElapsedMilliseconds>=700)break;
    if(!spoke&&sw.ElapsedMilliseconds>=12000){cancelled=true;break;}
    if(sw.ElapsedMilliseconds>=58000)break;
    Thread.Sleep(35);
   }
   wav=rec.StopAndGetWav();
  }

  if(cancelled||wav.Length<4000){
   if(!cancelled)link.Write(c.Name,"没听清，请再试一次",0,3);
   return null;
  }

  link.Write(c.Name+"   ·   正在识别","云端转写中…",0,0);
  string result=Transcribe(cfg,wav);
  if(string.IsNullOrWhiteSpace(result))return null;
  if(explicitEnd&&Target.Find(c)==target){Target.Focus(target);Thread.Sleep(120);}
  return result;
 }

 public static void ShowSettings(){
  bool first;
  using(var gate=new Mutex(true,@"Local\BlueprintVoiceSettings",out first)){
   if(!first)return;
   var app=new Application();
   var cfg=VoiceConfig.Load();
   Func<string,Brush> Ink=s=>(Brush)new BrushConverter().ConvertFromString(s);

   var win=new Window{
    Title="Blueprint 语音识别设置",Width=480,Height=470,ResizeMode=ResizeMode.NoResize,
    WindowStartupLocation=WindowStartupLocation.CenterScreen,WindowStyle=WindowStyle.None,
    AllowsTransparency=true,Background=Brushes.Transparent,FontFamily=new FontFamily("Microsoft YaHei UI"),Foreground=Brushes.White
   };

   var shell=new Border{
    CornerRadius=new CornerRadius(22),BorderThickness=new Thickness(1),BorderBrush=Ink("#535A83B9"),
    Background=new LinearGradientBrush(Color.FromRgb(24,33,55),Color.FromRgb(11,15,28),70),
    Padding=new Thickness(22,18,22,18)
   };
   var root=new StackPanel();
   shell.Child=root;win.Content=shell;

   // Title bar
   var head=new DockPanel{Margin=new Thickness(0,0,0,12)};
   var closeBtn=new Button{Content="×",Width=28,Height=28,FontSize=18,Background=Ink("#24304C"),Foreground=Brushes.White,BorderThickness=new Thickness(0),Cursor=Cursors.Hand};
   closeBtn.Click+=(s,e)=>win.Close();
   DockPanel.SetDock(closeBtn,Dock.Right);head.Children.Add(closeBtn);
   var title=new TextBlock{Text="Blueprint  /  云端语音识别",FontSize=17,FontWeight=FontWeights.SemiBold,Foreground=Ink("#9EE4FF"),VerticalAlignment=VerticalAlignment.Center};
   head.Children.Add(title);
   head.MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==MouseButtonState.Pressed&&!closeBtn.IsMouseOver)win.DragMove();};
   root.Children.Add(head);

   var cbEnable=new CheckBox{Content="启用云端语音识别（关闭后自动回退 Windows 本机引擎）",IsChecked=cfg.Enabled,Foreground=Ink("#E6EEFF"),FontSize=13,Margin=new Thickness(0,0,0,12)};
   root.Children.Add(cbEnable);

   // Presets
   var presetLabel=new TextBlock{Text="一键填充推荐服务（支持任何 OpenAI 兼容 /audio/transcriptions 接口）",FontSize=11.5,Foreground=Ink("#95A6CA"),Margin=new Thickness(0,0,0,6)};
   root.Children.Add(presetLabel);
   var presets=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,12)};

   Func<string,string,TextBox> makeBox=(val,ph)=>{
    return new TextBox{Text=val,Height=34,Background=Ink("#111725"),Foreground=Brushes.White,CaretBrush=Ink("#8CE4FF"),BorderThickness=new Thickness(0),Padding=new Thickness(10,7,10,6),FontSize=13,VerticalContentAlignment=VerticalAlignment.Center};
   };
   var urlBox=makeBox(cfg.Endpoint,"");
   var modelBox=makeBox(cfg.Model,"");
   var keyBox=new PasswordBox{Height=34,Background=Ink("#111725"),Foreground=Brushes.White,CaretBrush=Ink("#8CE4FF"),BorderThickness=new Thickness(0),Padding=new Thickness(10,6,10,4),FontSize=13};
   bool hasKey=!string.IsNullOrEmpty(cfg.Token);

   Action<string,string,string> addPreset=(name,u,m)=>{
    var b=new Button{Content=name,Height=30,Padding=new Thickness(12,0,12,0),Margin=new Thickness(0,0,8,0),Background=Ink("#263554"),Foreground=Ink("#D9F1FF"),BorderThickness=new Thickness(0),Cursor=Cursors.Hand,FontSize=12};
    b.Click+=(s,e)=>{urlBox.Text=u;modelBox.Text=m;};
    presets.Children.Add(b);
   };
   addPreset("硅基流动 SenseVoice","https://api.siliconflow.cn/v1/audio/transcriptions","FunAudioLLM/SenseVoiceSmall");
   addPreset("Groq Whisper","https://api.groq.com/openai/v1/audio/transcriptions","whisper-large-v3-turbo");
   addPreset("OpenAI Whisper","https://api.openai.com/v1/audio/transcriptions","whisper-1");
   root.Children.Add(presets);

   Action<string,UIElement> addRow=(label,ctrl)=>{
    var r=new DockPanel{Margin=new Thickness(0,0,0,10)};
    var l=new TextBlock{Text=label,Width=74,FontSize=12.5,Foreground=Ink("#B5C4E3"),VerticalAlignment=VerticalAlignment.Center};
    r.Children.Add(l);r.Children.Add(ctrl);root.Children.Add(r);
   };

   addRow("接口地址",urlBox);
   addRow("模型名称",modelBox);

   FrameworkElement keyField=keyBox;
   if(hasKey){
    var hint=new TextBlock{Text="已加密保存 · 留空沿用原密钥",FontSize=12,Foreground=Ink("#6F80A3"),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0),IsHitTestVisible=false};
    keyBox.PasswordChanged+=(s,e)=>hint.Visibility=keyBox.Password.Length==0?Visibility.Visible:Visibility.Collapsed;
    var g=new Grid();g.Children.Add(keyBox);g.Children.Add(hint);keyField=g;
   }
   addRow(hasKey?"已存密钥":"API 密钥",keyField);

   // Silence timeout
   var silPanel=new StackPanel{Orientation=Orientation.Horizontal};
   int selectedSilence=cfg.SilenceMs;
   var silBtns=new List<Button>();
   Action refreshSil=()=>{
    int[] vals={900,1400,2200};
    for(int i=0;i<silBtns.Count;i++)silBtns[i].Background=Ink(vals[i]==selectedSilence?"#4462B8":"#222D48");
   };
   foreach(var pair in new[]{new{t="快速 (0.9秒)",v=900},new{t="标准 (1.4秒)",v=1400},new{t="从容 (2.2秒)",v=2200}}){
    int v=pair.v;
    var b=new Button{Content=pair.t,Height=30,Padding=new Thickness(12,0,12,0),Margin=new Thickness(0,0,8,0),Foreground=Brushes.White,BorderThickness=new Thickness(0),Cursor=Cursors.Hand,FontSize=12};
    b.Click+=(s,e)=>{selectedSilence=v;refreshSil();};
    silBtns.Add(b);silPanel.Children.Add(b);
   }
   refreshSil();
   addRow("停顿结束",silPanel);

   var status=new TextBlock{Text="密钥使用 Windows DPAPI 本机加密保存。推荐硅基流动 SenseVoiceSmall，中文和中英混说极准且国内直连。",FontSize=11.5,Foreground=Ink("#95A6CA"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,14)};
   root.Children.Add(status);

   var actions=new DockPanel();
   var saveBtn=new Button{Content="保存设置",Width=110,Height=36,Background=Ink("#4E67E8"),Foreground=Brushes.White,FontWeight=FontWeights.SemiBold,BorderThickness=new Thickness(0),Cursor=Cursors.Hand};
   var clearBtn=new Button{Content="清除密钥",Width=92,Height=36,Margin=new Thickness(0,0,10,0),Background=Ink("#28324C"),Foreground=Ink("#D3DCF2"),BorderThickness=new Thickness(0),Cursor=Cursors.Hand};
   DockPanel.SetDock(saveBtn,Dock.Right);
   DockPanel.SetDock(clearBtn,Dock.Right);
   actions.Children.Add(saveBtn);
   actions.Children.Add(clearBtn);
   actions.Children.Add(new Grid());
   root.Children.Add(actions);

   clearBtn.Click+=(s,e)=>{
    cfg.Token="";cfg.Save();hasKey=false;keyBox.Clear();
    status.Foreground=Ink("#9CE5C6");status.Text="已清除云端语音密钥。";
   };

   saveBtn.Click+=(s,e)=>{
    try{
     string u=urlBox.Text.Trim(),m=modelBox.Text.Trim();
     if(cbEnable.IsChecked==true){
      if(string.IsNullOrWhiteSpace(m))throw new ArgumentException("请填写模型名称。");
      u=VoiceConfig.NormalizeUrl(u);
      if(!hasKey&&keyBox.Password.Trim().Length==0)throw new ArgumentException("请填写 API 密钥。");
     }
     cfg.Enabled=cbEnable.IsChecked==true;
     cfg.Endpoint=u;
     cfg.Model=m;
     if(keyBox.Password.Trim().Length>0)cfg.Token=VoiceConfig.LockKey(keyBox.Password.Trim());
     cfg.SilenceMs=selectedSilence;
     cfg.Save();
     status.Foreground=Ink("#83E3C2");status.Text="设置已保存，下次点击灵动岛听写立即生效。";
     win.Close();
    }catch(Exception ex){
     status.Foreground=Ink("#FFAE99");status.Text=ex.Message;
    }
   };

   win.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)win.Close();};
   app.Run(win);
  }
 }
}
