using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

internal sealed class SideSettings {
 public static readonly string[] Names={"天气","媒体控制","CPU","GPU","内存","电量与续航","剪贴板","暂存区","专注计时","AI 对话","记事与闹钟","控制中心","设备中心"};
 public int Scale=100,Opacity=100,Offset=0,Speed=0,Radius=25,Accent=0;
 public int Edge=0,Delay=240,Leave=420,Minutes=25;
 public bool AutoHide=true,Desktop=false,Sound=true;
 public List<int> Order=Enumerable.Range(0,Names.Length).ToList();
 public HashSet<int> Hidden=new HashSet<int>();
 public static readonly string[] Accents={"#A4AEFF","#83D9FF","#8BE5CA","#F5B1CF"};
 public static string Folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Config");
 public static string FileName=Path.Combine(Folder,"side.cfg");
 public static string Preview=Path.Combine(Folder,"side.preview");
 public static string City=Path.Combine(Folder,"weather.city");
 public static bool Enabled{get{return !File.Exists(Path.Combine(Folder,"side.off"));}}
 static int Number(string[] parts,int i,int fallback,int low,int high){
  int value;
  return i<parts.Length&&int.TryParse(parts[i],out value)?Math.Max(low,Math.Min(high,value)):fallback;
 }
 public static SideSettings Load(bool device=false){
  var c=new SideSettings();
  if(device){c.Edge=1;c.Delay=320;c.Opacity=97;}
  string file=device?Path.Combine(Folder,"link.cfg"):FileName;
  if(!File.Exists(file))return c;
  var lines=File.ReadAllLines(file);
  if(lines.Length<2)return c;
  var data=lines[0].Split(',');
  c.Scale=Number(data,0,100,75,140);
  c.Opacity=Number(data,1,100,35,100);
  c.Offset=Number(data,2,0,-600,600);
  c.Speed=Number(data,3,0,0,180);
  c.Radius=Number(data,4,25,8,38);
  c.Accent=Number(data,5,0,0,Accents.Length-1);
  c.Edge=Number(data,6,0,0,2);
  c.Delay=Number(data,7,240,0,1200);
  c.Leave=Number(data,8,420,0,3000);
  c.Minutes=Number(data,9,25,1,120);
  c.AutoHide=Number(data,10,1,0,1)==1;
  c.Desktop=Number(data,11,0,0,1)==1;
  c.Sound=Number(data,12,1,0,1)==1;
  var ordered=new List<int>();
  foreach(string item in lines[1].Split(',')){
   int id;
   if(!int.TryParse(item.TrimStart('-'),out id)||id<0||id>=Names.Length||ordered.Contains(id))continue;
   ordered.Add(id);
   if(item.StartsWith("-"))c.Hidden.Add(id);
  }
  c.Order=ordered.Concat(c.Order.Except(ordered)).ToList();
  return c;
 }
 public void Save(bool device=false){
  string file=device?Path.Combine(Folder,"link.cfg"):FileName;
  var data=new[]{Scale,Opacity,Offset,Speed,Radius,Accent,Edge,Delay,Leave,Minutes,AutoHide?1:0,Desktop?1:0,Sound?1:0};
  string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  File.WriteAllLines(tmp,new[]{String.Join(",",data),String.Join(",",Order.Select(i=>(Hidden.Contains(i)?"-":"")+i))});
  if(File.Exists(file))File.Replace(tmp,file,null);
  else File.Move(tmp,file);
 }
}
