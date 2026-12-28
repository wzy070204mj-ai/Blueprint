using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Diagnostics;
using Microsoft.Win32;
class Project{
 public string Source,Entry,Title,Kind,Preview;
 public static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BlueDesktop");
 public static readonly string Library=Path.Combine(Root,"Library");
 public static readonly string Steam=(string)Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null)??@"C:\Program Files (x86)\Steam";
 public static readonly string Engine=Path.GetFullPath(Path.Combine(Steam,@"steamapps\common\wallpaper_engine\wallpaper32.exe"));
 public static bool Image(string file){return new[]{".jpg",".jpeg",".webp",".bmp",".gif",".png"}.Contains(Path.GetExtension(file).ToLowerInvariant());}
 static string Child(string dir,string file){
  if(String.IsNullOrWhiteSpace(file))return "";
  if(Path.IsPathRooted(file)||file.Contains(":"))return "";
  var full=Path.GetFullPath(Path.Combine(dir,file));
  return full.StartsWith(dir.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase)?full:"";
 }
 public static Project Load(string src){
  if(Directory.Exists(src))src=Path.Combine(src,"project.json");
  src=Path.GetFullPath(src);
  if(!File.Exists(src))throw new IOException("找不到文件，请重新选择。");
  var dir=Path.GetDirectoryName(src);
  var q=new Project{Source=src,Title=Path.GetFileNameWithoutExtension(src),Entry=src,Preview=""};
  if(Path.GetFileName(src).ToLowerInvariant()=="project.json"){
   if(new FileInfo(src).Length>8388608)throw new InvalidDataException("项目描述过大");
   var d=new JavaScriptSerializer{MaxJsonLength=8388608}.Deserialize<Dictionary<string,object>>(File.ReadAllText(src));
   Func<string,string> val=k=>d.ContainsKey(k)?Convert.ToString(d[k]):"";
   q.Title=String.IsNullOrWhiteSpace(val("title"))?Path.GetFileName(dir):val("title");
   q.Preview=Child(dir,val("preview"));var kind=val("type").ToLowerInvariant();
   if(kind=="scene"){q.Kind="Scene";return q;}
   if(kind!="web"&&kind!="video"&&kind!="image")throw new Exception("此项目不是可播放的壁纸。");
   q.Entry=Child(dir,val("file"));
   if(!File.Exists(q.Entry))throw new IOException("找不到项目入口，可能是打包或缺失的资源。");
  }
  var ext=Path.GetExtension(q.Entry).ToLowerInvariant();
  if(new[]{".mp4",".webm",".m4v",".mov"}.Contains(ext))q.Kind="视频";
  else if(Image(q.Entry)){q.Kind="图片";q.Preview=q.Entry;}
  else if((ext==".html"||ext==".htm")&&Path.GetFileName(src).ToLowerInvariant()=="project.json")q.Kind="网页";
  else throw new InvalidDataException("请选择 project.json、视频或图片。");
  return q;
 }
 public string Save(){
  Directory.CreateDirectory(Library);
  foreach(var file in Directory.GetFiles(Library,"*.path"))if(string.Equals(File.ReadAllText(file),Source,StringComparison.OrdinalIgnoreCase))return Path.GetFileNameWithoutExtension(file);
  string id="we-"+Guid.NewGuid().ToString("N");File.WriteAllText(Path.Combine(Library,id+".path"),Source);return id;
 }
 public static Project ById(string id){
  if(!System.Text.RegularExpressions.Regex.IsMatch(id,@"^we-[a-f0-9]{32}$"))return null;
  return Load(File.ReadAllText(Path.Combine(Library,id+".path")));
 }
 public static List<Project> Scan(){
  var result=new List<Project>();
  var files=new List<string>();
  if(Directory.Exists(Library))foreach(var p in Directory.GetFiles(Library,"*.path"))try{files.Add(File.ReadAllText(p));}catch{}
  foreach(var folder in new[]{@"steamapps\workshop\content\431960",@"steamapps\common\wallpaper_engine\projects\myprojects"}){
   string dir=Path.Combine(Steam,folder);
   if(Directory.Exists(dir))foreach(var sub in Directory.GetDirectories(dir))files.Add(Path.Combine(sub,"project.json"));
  }
  foreach(var f in files)try{var q=Load(f);if(!result.Any(p=>p.Source.Equals(q.Source,StringComparison.OrdinalIgnoreCase)))result.Add(q);}catch{}
  return result;
 }
 public static void Command(string args){
  if(!File.Exists(Engine))throw new FileNotFoundException("未找到 Wallpaper Engine");
  Process.Start(new ProcessStartInfo(Engine,args){WorkingDirectory=Path.GetDirectoryName(Engine),UseShellExecute=false,CreateNoWindow=true});
 }
}
