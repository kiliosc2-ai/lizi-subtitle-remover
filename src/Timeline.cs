using System;
using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;

namespace ZimuStudio {
 public partial class Studio {
  public static string AppVersion {get{return Assembly.GetExecutingAssembly().GetName().Version.ToString(3);}}
  public static string FormatTime(double seconds){
   if(double.IsNaN(seconds)||double.IsInfinity(seconds)||seconds<0)seconds=0;
   long milliseconds=(long)Math.Round(seconds*1000,MidpointRounding.AwayFromZero);
   long hours=milliseconds/3600000,minutes=milliseconds/60000%60,wholeSeconds=milliseconds/1000%60,ms=milliseconds%1000;
   return hours>0?string.Format(CultureInfo.InvariantCulture,"{0:00}:{1:00}:{2:00}.{3:000}",hours,minutes,wholeSeconds,ms):string.Format(CultureInfo.InvariantCulture,"{0:00}:{1:00}.{2:000}",minutes,wholeSeconds,ms);
  }
  void UpdateTime(){
   double t=C<Slider>("Timeline").Value,d=Media==null?0:Media.Duration;
   var label=C<TextBlock>("TimeText");label.Text=FormatTime(t)+" / "+FormatTime(d);
   label.ToolTip="当前位置 / 完整时长（精确到毫秒）";
   C<Grid>("TimelineRow").ColumnDefinitions[1].Width=new GridLength(d>=3600?232:180);
  }
 }
}
