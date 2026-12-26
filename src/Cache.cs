using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Controls;

namespace ZimuStudio {
 public sealed class CacheReport {
  public long Bytes; public int Files,Skipped,Protected; public string Error="";
 }
 public static class CacheStore {
  static readonly object gate=new object();
  static readonly HashSet<string> active=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  static readonly Regex generated=new Regex(@"^(?:(?:frame|mask|alpha)-[0-9a-f]{32}\.png|(?:compare|clip)-[0-9a-f]{32}\.mkv|\.(?:compare|clip)-[0-9a-f]{32}\.partial-[0-9a-f]{32}\.mkv)$",RegexOptions.IgnoreCase);
  static readonly Regex partial=new Regex(@"^\..+\.partial-[0-9a-f]{32}\.(?:mp4|mkv|mov)$",RegexOptions.IgnoreCase);
  public const long LogLimit=1024*1024;
  static string Journal { get { return Path.Combine(Paths.Data,"pending-outputs.json"); } }
  static bool Safe(string path) {
   try { string p=Path.GetFullPath(path); while(!string.IsNullOrEmpty(p)) { if((File.Exists(p)||Directory.Exists(p))&&(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)return false; p=Path.GetDirectoryName(p); } return true; } catch{return false;}
  }
  static HashSet<string> Pending() {
   var result=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   if(!File.Exists(Journal))return result;
   if(!Safe(Journal))throw new IOException("未完成任务记录位于链接目录，已停止清理。");
   var paths=new JavaScriptSerializer().Deserialize<string[]>(File.ReadAllText(Journal));
   foreach(string p in paths??new string[0])if(!string.IsNullOrWhiteSpace(p)&&Path.IsPathRooted(p)&&partial.IsMatch(Path.GetFileName(p)))result.Add(Path.GetFullPath(p));
   return result;
  }
  static void SavePending(HashSet<string> paths) {
   if(!Safe(Journal))throw new IOException("无法安全保存未完成任务记录。");
   // Write through a temporary journal so interruption cannot lose known partial outputs.
   string temp=Journal+".tmp";
   if(!Safe(temp))throw new IOException("任务记录临时路径不可用。");
   File.WriteAllText(temp,new JavaScriptSerializer().Serialize(paths.ToArray()),Encoding.UTF8);
   if(File.Exists(Journal))File.Replace(temp,Journal,null);else File.Move(temp,Journal);
  }
  public static void Begin(string path){lock(gate)active.Add(Path.GetFullPath(path));}
  public static void TrackOutput(string path){lock(gate){var paths=Pending();paths.Add(Path.GetFullPath(path));SavePending(paths);active.Add(Path.GetFullPath(path));}}
  public static void DeleteTemporary(string path){
   if(string.IsNullOrEmpty(path))return;
   lock(gate){
    try{if(File.Exists(path))File.Delete(path);}catch{}
    active.Remove(Path.GetFullPath(path));
    if(partial.IsMatch(Path.GetFileName(path))&&!File.Exists(path))try{var paths=Pending();if(paths.Remove(Path.GetFullPath(path)))SavePending(paths);}catch{}
   }
  }
  static List<string> Candidates(HashSet<string> pending,CacheReport report){
   var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   if(Directory.Exists(Paths.Cache)){
    if(!Safe(Paths.Cache))report.Skipped++;
    else foreach(string p in Directory.GetFiles(Paths.Cache))if(generated.IsMatch(Path.GetFileName(p)))paths.Add(p);
   }
   foreach(string name in new[]{"studio.log","studio.previous.log","crash.log","crash.previous.log"})paths.Add(Path.Combine(Paths.Data,name));
   foreach(string p in pending)paths.Add(p);
   return paths.ToList();
  }
  public static CacheReport Inspect(params string[] keep){return Collect(false,keep);}
  public static CacheReport Clean(params string[] keep){return Collect(true,keep);}
  static CacheReport Collect(bool delete,string[] keep){
   lock(gate){
    var report=new CacheReport();HashSet<string> pending;var protectedPaths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach(string p in keep??new string[0])if(!string.IsNullOrWhiteSpace(p))try{protectedPaths.Add(Path.GetFullPath(p));}catch{}
    try{pending=Pending();}catch(Exception ex){pending=new HashSet<string>(StringComparer.OrdinalIgnoreCase);report.Error="未完成任务记录无法读取；只处理应用缓存和日志。";report.Skipped++;Debug.WriteLine(ex);}
    try{
     foreach(string path in Candidates(pending,report)){
      if(!File.Exists(path))continue;
      if(active.Contains(Path.GetFullPath(path))||protectedPaths.Contains(Path.GetFullPath(path))){report.Protected++;continue;}
      if(!Safe(path)){report.Skipped++;continue;}
      try{long length=new FileInfo(path).Length;if(delete)File.Delete(path);report.Bytes+=length;report.Files++;}
      catch(IOException){report.Skipped++;}catch(UnauthorizedAccessException){report.Skipped++;}
     }
     if(delete&&report.Error.Length==0){pending.RemoveWhere(p=>!File.Exists(p)&&!active.Contains(p));SavePending(pending);}
    }catch(Exception ex){report.Error=ex.Message;report.Skipped++;}
    return report;
   }
  }
  public static void AppendLog(string name,string text){lock(gate){try{
   if(name!="studio.log"&&name!="crash.log")return;
   string path=Path.Combine(Paths.Data,name),previous=Path.Combine(Paths.Data,Path.GetFileNameWithoutExtension(name)+".previous.log");
   if(!Safe(path)||!Safe(previous))return;
   if(text.Length>32000)text=text.Substring(text.Length-32000);
   long count=Encoding.UTF8.GetByteCount(text);
   if(File.Exists(path)&&new FileInfo(path).Length+count>LogLimit){if(File.Exists(previous))File.Delete(previous);File.Move(path,previous);}
   File.AppendAllText(path,text,Encoding.UTF8);
  }catch{}}}
  public static string Size(long bytes){return bytes>=1073741824?(bytes/1073741824.0).ToString("0.00")+" GB":bytes>=1048576?(bytes/1048576.0).ToString("0.0")+" MB":bytes>=1024?(bytes/1024.0).ToString("0.0")+" KB":bytes+" B";}
  public static async Task DeleteAfterPlayback(Process player,string path){
   try{await Task.Run(()=>player.WaitForExit());}catch{return;}finally{player.Dispose();}
   DeleteTemporary(path);
  }
 }
 public partial class Studio {
  bool cleaningCache; int cacheRefreshVersion;
  public bool CleaningCache {get{return cleaningCache;}}
  public Task PreviewCleanupTask=Task.FromResult(0);
  string[] ProtectedCachePaths(){return new[]{Media==null?null:Media.Path,Settings.Wallpaper,LastOutput,C<TextBox>("OutputPath").Text};}
  void ShowStorage(){ShowPanel("StoragePanel");var refresh=RefreshCacheInfo();}
  public async Task RefreshCacheInfo(){
   int version=++cacheRefreshVersion;
   var keep=ProtectedCachePaths();var report=await Task.Run(()=>CacheStore.Inspect(keep));
   if(Closing||version!=cacheRefreshVersion)return;
   C<TextBlock>("CacheSizeText").Text=CacheStore.Size(report.Bytes);
   C<TextBlock>("CacheCountText").Text=report.Files+" 个可清理文件"+(report.Protected>0?" · "+report.Protected+" 个受保护":"");
   if(report.Error.Length>0)C<TextBlock>("CacheStatusText").Text=report.Error;
   UpdateButtons();
  }
  public async Task CleanCache(){
   if(Busy||loading||cleaningCache||frameToken!=null||Closing)return;
   cleaningCache=true;++cacheRefreshVersion;UpdateButtons();
   C<Button>("CleanCacheButton").Content="正在清理…";C<TextBlock>("CacheStatusText").Text="正在后台清理，请稍候…";
   try{
    var keep=ProtectedCachePaths();var report=await Task.Run(()=>CacheStore.Clean(keep));if(Closing)return;
    C<TextBox>("LogBox").Clear();
    string message="已清理 "+report.Files+" 个文件，释放 "+CacheStore.Size(report.Bytes);
    if(report.Protected+report.Skipped>0)message+="；跳过 "+(report.Protected+report.Skipped)+" 个受保护、正在使用或无法删除的项目";
    if(report.Error.Length>0)message+="。"+report.Error;
    C<TextBlock>("CacheStatusText").Text=message;Status(message);Log(message);
   }catch(Exception ex){if(!Closing)C<TextBlock>("CacheStatusText").Text="清理未完成："+ex.Message;}
   finally{cleaningCache=false;if(!Closing){C<Button>("CleanCacheButton").Content="一键清理缓存";UpdateButtons();}}
   if(!Closing)await RefreshCacheInfo();
  }
  void PlayPreview(string path){
   string player=Path.Combine(Paths.Assets,"bin","ffplay.exe");
   if(!File.Exists(player))throw new FileNotFoundException("缺少预览播放器，请修复安装后重试。",player);
   var process=Process.Start(new ProcessStartInfo(player,string.Join(" ",new[]{"-hide_banner","-loglevel","error","-autoexit","-window_title","去字幕 · 5 秒预览","-x","960","-y","540",path}.Select(Runner.Quote))){UseShellExecute=false,CreateNoWindow=true});
   if(process==null)throw new IOException("无法启动预览播放器。");
   PreviewCleanupTask=CacheStore.DeleteAfterPlayback(process,path);
  }
 }
}
