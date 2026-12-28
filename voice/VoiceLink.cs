using System;
using System.Threading;
using System.Text;
using System.IO.MemoryMappedFiles;
class VoiceLink:IDisposable{
 public const string Key=@"Local\BlueIslandSpeech3";
 public class Frame{public string Title,Text;public int Level,Mode;}
 readonly MemoryMappedFile file=MemoryMappedFile.CreateOrOpen(Key,8192);
 readonly MemoryMappedViewAccessor view;
 readonly Mutex gate=new Mutex(false,Key+"Lock");
 public VoiceLink(){view=file.CreateViewAccessor();}
 static long Now{get{return DateTime.UtcNow.Ticks/10000;}}
 void Locked(Action f){
  try{if(!gate.WaitOne(80))return;}catch(AbandonedMutexException){}
  try{f();}finally{gate.ReleaseMutex();}
 }
 public bool Ready{get{return Math.Abs(Now-view.ReadInt64(8))<950;}}
 public void Reset(){Locked(()=>{view.Write(16,0);view.Write(0,0L);view.WriteArray(32,new byte[8160],0,8160);});}
 public int Write(string title,string text,int level,int mode){
  int cmd=0;
  Locked(()=>{
   var bytes=Encoding.UTF8.GetBytes(title+"\n"+(text.Length>480?text.Substring(text.Length-480):text));
   int n=Math.Min(8100,bytes.Length);
   view.Write(20,mode);view.Write(24,level);view.Write(28,n);view.WriteArray(32,bytes,0,n);view.Write(0,Now);
   cmd=view.ReadInt32(16);view.Write(16,0);
  });return cmd;
 }
 public void Command(int n){Locked(()=>view.Write(16,n));}
 public Frame Read(){
  view.Write(8,Now);
  Frame frame=null;
  Locked(()=>{
   if(Math.Abs(Now-view.ReadInt64(0))>2100)return;
   int n=view.ReadInt32(28);if(n<=0||n>8100)return;
   var b=new byte[n];view.ReadArray(32,b,0,n);
   var s=Encoding.UTF8.GetString(b).Split(new[]{'\n'},2);if(s.Length<2)return;
   frame=new Frame{Title=s[0],Text=s[1],Mode=view.ReadInt32(20),Level=Math.Max(0,Math.Min(100,view.ReadInt32(24)))};
  });return frame;
 }
 public void Dispose(){view.Dispose();file.Dispose();gate.Dispose();}
}
