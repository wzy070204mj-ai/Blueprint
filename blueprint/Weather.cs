using System;
using System.IO;
using System.Threading.Tasks;
using System.Linq;
using System.Globalization;
using System.Web.Script.Serialization;
using System.Windows.Media;

partial class Island {
 static string lastCity="",lastNotice="";
 static bool weatherBusy;
 static DateTime nextForecast,refreshStamp;
 static string WeatherName(int code){
  return code==0?"晴":code<3?"多云":code==3?"阴":code<50?"雾":code<60?"毛毛雨":code<70?"雨":code<80?"雪":code<85?"阵雨":code<95?"阵雪":"雷雨";
 }
 static bool Rain(int code){return code>=51&&code<70||code>=80&&code<=82||code>=95;}
 static dynamic WeatherData(string url){
  System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
  var request=System.Net.WebRequest.Create(url);
  request.Timeout=9000;
  using(var result=request.GetResponse())
  using(var reader=new StreamReader(result.GetResponseStream())){
   return new JavaScriptSerializer().DeserializeObject(reader.ReadToEnd());
  }
 }
 internal static string[] Forecast(string city){
  var results=WeatherData("https://geocoding-api.open-meteo.com/v1/search?count=1&language=zh&name="+Uri.EscapeDataString(city));
  if(!results.ContainsKey("results"))return null;
  var site=results["results"][0];
  var url=String.Format(CultureInfo.InvariantCulture,
    "https://api.open-meteo.com/v1/forecast?latitude={0}&longitude={1}&current=temperature_2m,weather_code,wind_speed_10m&hourly=weather_code,precipitation_probability&forecast_hours=3&timezone=auto",site["latitude"],site["longitude"]);
  var response=WeatherData(url);
  var current=response["current"];
  int code=Convert.ToInt32(current["weather_code"]);
  string detail=site["name"]+"   "+WeatherName(code)+"   "+current["temperature_2m"]+" °C";
  string notice=Rain(code)?"当前有雨":null;
  var hours=response["hourly"];
  int chance=0;
  for(int i=1;i<hours["time"].Length;i++){
   int probability=Convert.ToInt32(hours["precipitation_probability"][i]);
   chance=Math.Max(chance,probability);
   if(notice==null&&Rain(Convert.ToInt32(hours["weather_code"][i]))&&probability>=55)
    notice="未来 "+i+" 小时可能降雨";
  }
  string outlook="未来两小时降水概率 "+chance+"%   ·   风速 "+current["wind_speed_10m"]+" km/h";
  return new[]{city,code.ToString(),detail,outlook,notice??""};
 }
 static async void RefreshWeather(){
  var city=DesktopSignals.Read("weather.city");
  var stamp=File.GetLastWriteTimeUtc(DesktopSignals.PathFor("weather.refresh"));
  if(stamp!=refreshStamp){refreshStamp=stamp;nextForecast=DateTime.MinValue;}
  if(!DesktopSignals.Enabled("weather")||city==""){
   weather.Text=city==""?"设置城市":"天气已关闭";
   lastCity="";lastNotice="";return;
  }
  if(city!=lastCity){lastCity=city;nextForecast=DateTime.MinValue;lastNotice="";}
  if(weatherBusy||DateTime.Now<nextForecast)return;
  weatherBusy=true;
  nextForecast=DateTime.Now.AddMinutes(15);
  try{
   weather.Text=city+"   ·   查询中";
   var data=await Task.Run(()=>Forecast(city));
   if(DesktopSignals.Read("weather.city")!=city||!DesktopSignals.Enabled("weather"))return;
   if(data==null){weather.Text="未找到城市";return;}
   File.WriteAllLines(DesktopSignals.PathFor("weather.live"),data);
   weather.Text=data[2];
   weather.ToolTip=data[3];
   if(data[4]!=""&&lastNotice==""&&DesktopSignals.Enabled("weather.alert")&&Allowed()&&!talking&&!announcing){
    Alert("降雨提醒   ·   "+city,data[4],"\uE753",false,4800);
   }
   lastNotice=data[4];
  }catch(Exception){
   weather.Text="天气暂不可用";
   nextForecast=DateTime.Now.AddMinutes(3);
  }finally{weatherBusy=false;}
 }
}
