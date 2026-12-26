using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace ZimuStudio {
 public static class DurationTests {
  static void Assert(bool ok,string message){if(!ok)throw new Exception(message);}
  public static async Task Run(Studio studio){
   var report=new List<string>();string folder=Path.Combine(Paths.Data,"duration-test");Directory.CreateDirectory(folder);
   try{
    Assert(Paths.Data.IndexOf("duration-test",StringComparison.OrdinalIgnoreCase)>=0,"Use isolated --data directory");
    Assert(Studio.FormatTime(52.0/120)=="00:00.433","Subsecond duration hidden");
    Assert(Studio.FormatTime(2.7)=="00:02.700","Fractional duration truncated");
    Assert(Studio.FormatTime(59.9996)=="01:00.000","Rounding carry incorrect");
    Assert(Studio.FormatTime(90061.125)=="25:01:01.125","Long duration wraps at 24 hours");
    report.Add("PASS milliseconds, fractional seconds, minute rollover, durations over 24 hours");
    string sample=Path.Combine(folder,"52-frames-120fps.mp4");
    Runner.Ensure(await Runner.Run(Paths.Ffmpeg,new[]{"-v","error","-y","-f","lavfi","-i","color=c=black:s=320x180:r=120","-vf","drawbox=x=0:y=0:w=iw:h=ih:color=white:t=fill:enable='eq(n,51)'","-frames:v","52","-c:v","libx264","-pix_fmt","yuv420p",sample},CancellationToken.None));
    await studio.Load(sample);Assert(studio.Media!=null,"Import failed");
    Assert(studio.C<TextBlock>("TimeText").Text.EndsWith("00:00.433"),"UI still truncates duration");
    Assert(Math.Abs(studio.C<Slider>("Timeline").Maximum-51.0/120)<.00001,"Last frame excluded from timeline");
    string last=await VideoEngine.Frame(studio.Media,studio.Media.LastPreviewTime,CancellationToken.None);
    using(var bitmap=new Bitmap(last))Assert(bitmap.GetPixel(100,80).R>220,"Last frame not reachable");VideoEngine.TryDelete(last);
    report.Add("PASS 52-frame / 120 fps import shows 00:00.433 and final white frame at 00:00.425");
    string output=Path.Combine(folder,"all-52-frames.mp4");
    await VideoEngine.Process(studio.Media,new Options{Mode=2,Engine=0,GpuEncode=false},new List<Region>{new Region(30,130,200,25)},output,CancellationToken.None,null);
    var count=await Runner.Run(Paths.Ffprobe,new[]{"-v","error","-select_streams","v:0","-count_frames","-show_entries","stream=nb_read_frames","-of","default=nw=1:nk=1",output},CancellationToken.None);
    Runner.Ensure(count);Assert(count.Output.Trim()=="52","Export lost frames: "+count.Output);
    report.Add("PASS full export retains all 52 frames");
    string one=Path.Combine(folder,"one-frame.mp4");
    Runner.Ensure(await Runner.Run(Paths.Ffmpeg,new[]{"-v","error","-y","-i",sample,"-frames:v","1","-c:v","libx264",one},CancellationToken.None));
    var single=await VideoEngine.Probe(one,CancellationToken.None);Assert(single.LastPreviewTime==0,"Single-frame seek out of bounds");last=await VideoEngine.Frame(single,99,CancellationToken.None);Assert(File.Exists(last),"Single frame unavailable");VideoEngine.TryDelete(last);
    report.Add("PASS single-frame 120 fps video can be previewed");
    string actualList=Path.Combine(Paths.Data,"actual-source.txt");
    if(File.Exists(actualList)){
     string actual=File.ReadAllText(actualList).Trim();await studio.Load(actual);
     Assert(studio.Media!=null&&studio.Media.Path==actual,"Actual input failed");
     Assert(Math.Abs(studio.Media.Duration-52.0/120)<.00001,"Actual input duration unexpected");
     studio.C<Slider>("Timeline").Value=studio.Media.LastPreviewTime;await studio.Extract();
     last=await VideoEngine.Frame(studio.Media,studio.Media.LastPreviewTime,CancellationToken.None);Assert(File.Exists(last),"Actual last frame unavailable");VideoEngine.TryDelete(last);
     report.Add("PASS actual 3840x1772 / 120 fps input: 0.433333 seconds, final frame accessible");
    }
    await Task.Delay(500);studio.Snapshot(Path.Combine(folder,"duration-dark.png"));
    studio.C<ComboBox>("ThemeCombo").SelectedIndex=1;studio.Window.Width=1100;studio.Window.Height=720;await Task.Delay(400);studio.Snapshot(Path.Combine(folder,"duration-light-compact.png"));
    var time=studio.C<TextBlock>("TimeText");time.Measure(new System.Windows.Size(double.PositiveInfinity,double.PositiveInfinity));Assert(time.DesiredSize.Width<=180,"Millisecond label clipped in compact UI");
    Assert(studio.Window.Title.Contains("2.1.3"),"Version missing in title");
    report.Add("PASS compact timeline layout and visible app version");report.Add("TOTAL 0 failures");
   }catch(Exception ex){report.Add("FAIL "+ex);Environment.ExitCode=1;}
   finally{File.WriteAllLines(Path.Combine(folder,"results.txt"),report);studio.Window.Close();}
  }
 }
}
