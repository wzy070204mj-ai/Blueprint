using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Animation;

internal static class DesktopSignals {
 public static readonly string Folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Config");
 public static string PathFor(string key){return Path.Combine(Folder,key);}
 public static string Read(string key,string fallback=""){
  try{return File.ReadAllText(PathFor(key)).Trim();}catch(IOException){return fallback;}
 }
 public static int Number(string key,int fallback,int min,int max){
  int n;
  return int.TryParse(Read(key),out n)?Math.Min(max,Math.Max(min,n)):fallback;
 }
 public static bool Enabled(string name){return !File.Exists(PathFor(name+".off"));}
 static readonly System.Media.SoundPlayer noticeSound=new System.Media.SoundPlayer(
  typeof(DesktopSignals).Assembly.GetManifestResourceStream("notice.wav"));
 public static bool PlayNotice(){
  try{
   if(noticeSound.Stream==null)return false;
   noticeSound.Play();
   return true;
  }catch(InvalidOperationException){return false;}
  catch(System.ComponentModel.Win32Exception){return false;}
 }
 public static long ClearTime(){
  long ticks;
  return Int64.TryParse(Read("island.cleared"),out ticks)&&ticks>0&&ticks<=DateTime.UtcNow.Ticks?ticks:0;
 }
 public static string IslandFlags(){
  string flags=Read("IslandPreferences.txt","1011");
  return flags.Length==4?flags:"1011";
 }
 public static void SetIslandFlag(int index,bool value){
  var flags=IslandFlags().ToCharArray();
  flags[index]=value?'1':'0';
  File.WriteAllText(PathFor("IslandPreferences.txt"),new string(flags));
 }
 public static int MotionSpeed(string component){
  // Older profiles have a single speed. Each component overrides it independently.
  return Number(component+".speed",Number("speed",100,40,180),40,180);
 }
 public static int WeatherCode(){
  if(!Enabled("weather")||!Enabled("weather.link"))return -1;
  int demo=Number("weather.demo",-1,-1,99);
  if(demo>=0)return demo;
  string path=PathFor("weather.live");
  if(DateTime.UtcNow-File.GetLastWriteTimeUtc(path)>TimeSpan.FromMinutes(35))return -1;
  var data=Read("weather.live").Split('\n');
  if(data.Length<3||data[0].Trim()!=Read("weather.city")||data[0].Trim()=="")return -1;
  int value;
  return int.TryParse(data[1],out value)?value:-1;
 }
 public static string WeatherDetail(){
  var lines=Read("weather.live").Split('\n');
  return lines.Length>=4?lines[3].Trim():"";
 }
 public static string WeatherSummary(){
  var lines=Read("weather.live").Split('\n');
  return lines.Length>=3&&lines[0].Trim()==Read("weather.city")&&DateTime.UtcNow-File.GetLastWriteTimeUtc(PathFor("weather.live"))<TimeSpan.FromMinutes(35)?lines[2].Trim():"";
 }
 static readonly string[] themes={"index","snow","orbit","rain","prairie","earth","summits"};
 static readonly string[] daylight={"#87AAFF","#9EDBFF","#9CA9FF","#91C9E7","#B2DB91","#67BEFF","#B8D9EE"};
 static readonly string[] dusk={"#C6ACFF","#FFBD99","#CBA3FE","#FF9EBF","#FFC087","#FCB597","#FFB978"};
 static readonly string[] night={"#8A96F9","#76E3D2","#A6A6FF","#C38AEC","#82B2FF","#80A9FF","#8EA8EF"};
 static Color Mix(Color a,Color b,double f){
  return Color.FromRgb((byte)(a.R+(b.R-a.R)*f),(byte)(a.G+(b.G-a.G)*f),(byte)(a.B+(b.B-a.B)*f));
 }
 static Color Parse(string hex){return (Color)ColorConverter.ConvertFromString(hex);}
 static double Fade(double hour,double start,double end){
  double amount=Math.Max(0,Math.Min(1,(hour-start)/(end-start)));
  return amount*amount*(3-2*amount);
 }
 public static Color Tone(DateTime local){
  string theme=Read("theme","index");
  int index=Math.Max(0,Array.IndexOf(themes,theme));
  int period=Number("light.mode",0,0,3);
  if(period==0)period=Number(theme+".period",0,0,3);
  double hour=local.TimeOfDay.TotalHours;
  double day=period==0?Fade(hour,5.5,7)-Fade(hour,16.5,18):period==1?1:0;
  double evening=period==0?Fade(hour,16.5,18)-Fade(hour,18.5,20):period==2?1:0;
  Color a=Parse(daylight[index]),b=Parse(dusk[index]),c=Parse(night[index]);
  Color tint=Mix(Mix(c,a,day),b,evening/Math.Max(.0001,1-day));
  if(index==1&&Number("snow.festival",0,0,2)==1)tint=Mix(tint,Parse("#FFCC80"),.2);
  return tint;
 }
 public static void Paint(SolidColorBrush brush,string part,double alpha){
  var tint=Tone(DateTime.Now);
  int strength=Enabled("light")&&Enabled("light."+part)?Number("light.strength",55,0,100):0;
  tint.A=(byte)(alpha*strength/100);
  if(tint==brush.Color)return;
  brush.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(brush.Color,tint,TimeSpan.FromMilliseconds(750)){FillBehavior=FillBehavior.Stop});
  brush.Color=tint;
 }
}