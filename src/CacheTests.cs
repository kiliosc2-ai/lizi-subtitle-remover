using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

namespace ZimuStudio {
 public static class CacheTests {
  static void Assert(bool value,string message){if(!value)throw new Exception(message);}
  static string Fixture(string prefix,string extension,int size){string p=Path.Combine(Paths.Cache,prefix+"-"+Guid.NewGuid().ToString("N")+extension);File.WriteAllBytes(p,new byte[size]);return p;}
  public static async Task Run(Studio studio){
   var results=new List<string>();string folder=Path.Combine(Paths.Data,"cache-test");Directory.CreateDirectory(folder);
   try{
    Assert(Path.GetFullPath(Paths.Data).IndexOf("cache-test",StringComparison.OrdinalIgnoreCase)>=0,"Use an isolated --data directory containing cache-test");
    studio.Save();string settings=File.ReadAllText(Path.Combine(Paths.Data,"settings.json"));
    string source=Path.Combine(folder,"original.mp4"),export=Path.Combine(folder,"finished.mp4"),model=Path.Combine(folder,"model.onnx"),wallpaper=Path.Combine(folder,"wallpaper.png");
    foreach(string p in new[]{source,export,model,wallpaper})File.WriteAllText(p,"KEEP");
    string arbitrary=Path.Combine(Paths.Cache,"my-own-video.mkv");File.WriteAllText(arbitrary,"KEEP");
    string stale=Path.Combine(folder,".abandoned.partial-"+Guid.NewGuid().ToString("N")+".mp4"),untracked=Path.Combine(folder,".untracked.partial-"+Guid.NewGuid().ToString("N")+".mp4");
    File.WriteAllText(stale,"REMOVE");File.WriteAllText(untracked,"KEEP");
    File.WriteAllText(Path.Combine(Paths.Data,"pending-outputs.json"),new JavaScriptSerializer().Serialize(new[]{stale,source,"relative.partial-00000000000000000000000000000000.mp4"}));
    string frame=Fixture("frame",".png",1024),clip=Fixture("clip",".mkv",2048),mask=Fixture("mask",".png",1024),alpha=Fixture("alpha",".png",1024),compare=Fixture("compare",".mkv",1024),locked=Fixture("clip",".mkv",4096),playing=Fixture("clip",".mkv",4096);
    CacheStore.Begin(playing);
    studio.C<Button>("StorageButton").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));await studio.RefreshCacheInfo();
    Assert(studio.C<ScrollViewer>("StoragePanel").Visibility==Visibility.Visible,"Storage navigation failed");
    using(var handle=new FileStream(locked,FileMode.Open,FileAccess.Read,FileShare.Read)){
     studio.Busy=true;await studio.CleanCache();Assert(File.Exists(frame),"Cleaner ran during processing");studio.Busy=false;
     studio.C<Button>("CleanCacheButton").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
     Assert(studio.CleaningCache,"Cleanup button is not wired");while(studio.CleaningCache)await Task.Delay(30);
     foreach(string p in new[]{frame,clip,mask,alpha,compare,stale})Assert(!File.Exists(p),"Cache remained: "+p);
     Assert(File.Exists(locked)&&File.Exists(playing),"In-use preview deleted");
     Assert(studio.C<TextBlock>("CacheStatusText").Text.Contains("跳过"),"Skipped files not reported");
    }
    foreach(string p in new[]{source,export,model,wallpaper,arbitrary,untracked})Assert(File.ReadAllText(p)=="KEEP","Protected file changed: "+p);
    Assert(File.ReadAllText(Path.Combine(Paths.Data,"settings.json"))==settings,"User settings changed");
    string selected=Fixture("clip",".mkv",512);var protectedReport=CacheStore.Clean(selected);Assert(File.Exists(selected),"Selected input in cache was deleted");CacheStore.DeleteTemporary(selected);
    string activeOutput=Path.Combine(folder,".running.partial-"+Guid.NewGuid().ToString("N")+".mp4");CacheStore.TrackOutput(activeOutput);File.WriteAllText(activeOutput,"RUNNING");CacheStore.Clean();Assert(File.Exists(activeOutput),"Active partial deleted");CacheStore.DeleteTemporary(activeOutput);
    results.Add("PASS one-click navigation, background cleanup, recorded partials, busy guard, active/locked skips, original/export/model/wallpaper/settings preservation");
    CacheStore.DeleteTemporary(playing);await studio.CleanCache();Assert(!File.Exists(locked),"Unlocked file not cleaned on retry");
    for(int i=0;i<90;i++)CacheStore.AppendLog("studio.log",new string('x',32000));
    Assert(new FileInfo(Path.Combine(Paths.Data,"studio.log")).Length<=CacheStore.LogLimit&&new FileInfo(Path.Combine(Paths.Data,"studio.previous.log")).Length<=CacheStore.LogLimit,"Log rotation not bounded");
    await studio.CleanCache();Assert(!File.Exists(Path.Combine(Paths.Data,"studio.previous.log")),"Old log not removed");results.Add("PASS log rotation capped at 1 MiB per file and manual deletion");
    string sample=Path.Combine(folder,"preview-source.mp4");
    Runner.Ensure(await Runner.Run(Paths.Ffmpeg,new[]{"-hide_banner","-v","error","-y","-f","lavfi","-i","color=c=blue:s=320x180:r=12:d=1.2","-c:v","libx264","-pix_fmt","yuv420p",sample},CancellationToken.None));
    await studio.Load(sample);studio.C<ComboBox>("ModeCombo").SelectedIndex=2;studio.C<ComboBox>("EngineCombo").SelectedIndex=0;studio.Boxes.Add(new Region(40,140,220,22));
    await studio.Run(2);
    Assert(studio.C<TextBlock>("StatusText").Text.Contains("预览片段已生成"),"Preview export failed");
    var finished=await Task.WhenAny(studio.PreviewCleanupTask,Task.Delay(20000));Assert(finished==studio.PreviewCleanupTask,"Preview did not close");await studio.PreviewCleanupTask;
    Assert(Directory.GetFiles(Paths.Cache,"clip-*.mkv").Length==0,"Played preview left behind");
    results.Add("PASS actual FFmpeg preview export, FFplay exit, and automatic file deletion");
    string output=Path.Combine(folder,"real-export.mp4");studio.C<TextBox>("OutputPath").Text=output;await studio.Run(0);Assert(File.Exists(output),"Normal export failed");
    await studio.CleanCache();Assert(File.Exists(sample)&&File.Exists(output),"Cleaner deleted real source/export");
    Assert(!Directory.GetFiles(folder).Any(p=>Path.GetFileName(p).Contains(".partial-")&&p!=untracked),"Successful export left partial");
    results.Add("PASS real output survives cleanup and successful tasks leave no tracked partial");
    studio.C<Button>("StorageButton").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    studio.C<ComboBox>("ThemeCombo").SelectedIndex=0;await Task.Delay(350);studio.Snapshot(Path.Combine(folder,"cleanup-dark.png"));
    studio.C<ComboBox>("ThemeCombo").SelectedIndex=1;await Task.Delay(350);studio.Snapshot(Path.Combine(folder,"cleanup-light.png"));
    studio.Window.Width=1100;studio.Window.Height=720;await Task.Delay(350);studio.Snapshot(Path.Combine(folder,"cleanup-compact.png"));
    results.Add("PASS dark/light/compact cleanup UI screenshots");results.Add("TOTAL 0 failures");
   }catch(Exception ex){results.Add("FAIL "+ex);Environment.ExitCode=1;}
   finally{File.WriteAllLines(Path.Combine(folder,"results.txt"),results);studio.Window.Close();}
  }
 }
}
