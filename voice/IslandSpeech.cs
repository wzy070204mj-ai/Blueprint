using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
partial class Island{
 static bool talking;
 static VoiceLink link;
 static Grid speech;
 static Border[] levels=new Border[13];
 static double[] history=new double[13];
 static TranslateTransform shift=new TranslateTransform();
 static void SpeechInit(){
  speech=Get<Grid>("Speech");var row=Get<StackPanel>("Wave");
  for(int i=0;i<levels.Length;i++){
   var bar=levels[i]=new Border{Width=3,Height=3,CornerRadius=new CornerRadius(2),Margin=new Thickness(1.2,0,1.2,0),VerticalAlignment=VerticalAlignment.Center,Background=new SolidColorBrush(Color.FromRgb((byte)(74+10*i),(byte)(230-6*i),255))};row.Children.Add(bar);
  }
  speech.RenderTransform=shift;
  B("VoiceDone").Click+=(s,e)=>link.Command(1);
  B("VoiceCancel").Click+=(s,e)=>link.Command(2);
  if(testing||bench)return;
  link=new VoiceLink();
  var pulse=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(125)};
  pulse.Tick+=(s,e)=>{DisplaySpeech(link.Read());pulse.Interval=TimeSpan.FromMilliseconds(talking?33:125);};
  pulse.Start();win.Closed+=(s,e)=>{pulse.Stop();link.Dispose();};
 }
 static void DisplaySpeech(VoiceLink.Frame frame){
  if(frame==null){
   if(!talking)return;
   talking=false;speech.Visibility=Visibility.Collapsed;Txt("Words").Text="";Txt("MicTitle").Text="";
   Array.Clear(history,0,history.Length);
   Layout(announcing);Paint();Position();SyncDisplay();return;
  }
  if(!talking){
   CloseInbox();
   talking=true;leave.Stop();autoMedia=false;
   speech.Visibility=Visibility.Visible;Layout(false);SyncDisplay();Paint();
  }
  var label=Txt("MicTitle");label.Text=frame.Title;
  label.Foreground=frame.Mode==3?Brushes.PeachPuff:frame.Mode==2?Brushes.Aquamarine:Brushes.LightSkyBlue;
  var words=Txt("Words");
  if(frame.Text!=words.Text){words.Text=frame.Text;Get<ScrollViewer>("WordsView").ScrollToEnd();}
  B("VoiceDone").Visibility=frame.Mode==1?Visibility.Visible:Visibility.Collapsed;
  B("VoiceCancel").Visibility=frame.Mode==2?Visibility.Collapsed:Visibility.Visible;
  for(int i=12;i>0;i--)history[i]=history[i-1];
  history[0]=Math.Min(1,Math.Sqrt(frame.Level/60.0));
  for(int i=0;i<13;i++){
   double h=3+(frame.Mode==1?1.6*(1+Math.Sin(clock.Elapsed.TotalSeconds*5-i*.62)):0)+30*history[12-i]*(1-.055*Math.Abs(i-6));
   levels[i].Height=levels[i].Height*.43+h*.57;
  }
 }
}

