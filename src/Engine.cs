using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace ZimuStudio {
 public static class Paths {
  public static readonly string App = AppDomain.CurrentDomain.BaseDirectory;
  public static string Assets = App;
  public static string Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZimuStudio");
  public static string Cache { get { return Path.Combine(Data,"cache"); } }
  public static string Ffmpeg { get { return Path.Combine(Assets,"bin","ffmpeg.exe"); } }
  public static string Ffprobe { get { return Path.Combine(Assets,"bin","ffprobe.exe"); } }
  public static string Python { get { return Path.Combine(Assets,"py","python.exe"); } }
  public static string Model { get { return Path.Combine(Assets,"models","lama_fp32.onnx"); } }
  public static string Script { get { return Path.Combine(App,"lama_inpaint.py"); } }
  public static void Init() { Directory.CreateDirectory(Data); Directory.CreateDirectory(Cache); }
 }
 public class Config {
  public int Version=3, Theme=0, ColorTheme=0, Mode=0, Engine=0, Quality=1, Speed=0, Feather=4;
  public bool KeepDepth=false, Gpu=true, GpuEncode=true, Animation=true;
  public double Opacity=65, Blur=14, Tint=30, GradientStrength=32;
  public string Wallpaper="";
  public static Config Load() {
   string path=Path.Combine(Paths.Data,"settings.json");
   try { if(File.Exists(path)) { Config c=new JavaScriptSerializer().Deserialize<Config>(File.ReadAllText(path)); if(c!=null) { c.Clamp(); return c; } } }
   catch { try { File.Copy(path,path+".invalid-"+DateTime.Now.ToString("yyyyMMddHHmmss"),true); } catch {} }
   var result=new Config();
   try {
    string old=Path.Combine(Paths.Assets,"config.json");
    if(File.Exists(old)) {
     string raw=File.ReadAllText(old);
     if(raw.TrimStart().StartsWith("{")) {
      var d=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(raw);
      if(d.ContainsKey("bgPath")) result.Wallpaper=Convert.ToString(d["bgPath"]);
      if(d.ContainsKey("darkMode")) result.Theme=Convert.ToBoolean(d["darkMode"])?0:1;
     } else foreach(string line in raw.Split('\n')) { string[] kv=line.Trim().Split(new[]{'='},2); if(kv.Length!=2)continue; if(kv[0]=="bgPath")result.Wallpaper=kv[1]; if(kv[0]=="dark")result.Theme=kv[1]=="1"?0:1; }
    }
   } catch {} return result;
  }
  public void Clamp() { Theme=Math.Max(0,Math.Min(2,Theme)); ColorTheme=Math.Max(0,Math.Min(11,ColorTheme)); GradientStrength=Range(GradientStrength,0,70); Mode=Math.Max(0,Math.Min(2,Mode)); Engine=Math.Max(0,Math.Min(4,Engine)); Quality=Math.Max(0,Math.Min(2,Quality)); Speed=Math.Max(0,Math.Min(2,Speed)); Feather=Math.Max(0,Math.Min(24,Feather)); Opacity=Range(Opacity,0,100); Blur=Range(Blur,0,40); Tint=Range(Tint,0,90); }
  static double Range(double n,double min,double max){return Double.IsNaN(n)||Double.IsInfinity(n)?min:Math.Max(min,Math.Min(max,n));}
  public void Save() {
   Clamp(); string path=Path.Combine(Paths.Data,"settings.json"), temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
   File.WriteAllText(temp,new JavaScriptSerializer().Serialize(this),Encoding.UTF8);
   if(File.Exists(path)) File.Replace(temp,path,null); else File.Move(temp,path);
  }
 }
 public sealed class ProcessJob : IDisposable {
  [StructLayout(LayoutKind.Sequential)] struct Basic { public long ProcessTime,JobTime; public uint Flags; public UIntPtr MinWorking,MaxWorking; public uint ActiveLimit; public UIntPtr Affinity; public uint Priority,Scheduling; }
  [StructLayout(LayoutKind.Sequential)] struct Io { public ulong ReadOps,WriteOps,OtherOps,ReadBytes,WriteBytes,OtherBytes; }
  [StructLayout(LayoutKind.Sequential)] struct Extended { public Basic Basic; public Io Io; public UIntPtr ProcessMemory,JobMemory,PeakProcess,PeakJob; }
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr a,string name);
  [DllImport("kernel32.dll",SetLastError=true)] static extern bool SetInformationJobObject(IntPtr h,int kind,ref Extended data,uint length);
  [DllImport("kernel32.dll",SetLastError=true)] static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
  [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
  IntPtr handle;
  public ProcessJob(Process process) { handle=CreateJobObject(IntPtr.Zero,null); var info=new Extended(); info.Basic.Flags=0x2000; if(handle==IntPtr.Zero||!SetInformationJobObject(handle,9,ref info,(uint)Marshal.SizeOf(info))||!AssignProcessToJobObject(handle,process.Handle)) { Dispose(); try{process.Kill();}catch{} throw new InvalidOperationException("无法建立安全的后台任务，请关闭旧任务后重试。"); } }
  public void Dispose(){IntPtr h=Interlocked.Exchange(ref handle,IntPtr.Zero);if(h!=IntPtr.Zero)CloseHandle(h);}
 }
 public class CommandResult { public int Code; public string Output,Error; }
 public static class Runner {
  public static string Quote(string s) { if(s==null)s=""; var b=new StringBuilder("\"");int slashes=0;foreach(char c in s){if(c=='\\'){slashes++;continue;}if(c=='"'){b.Append('\\',slashes*2+1);b.Append(c);}else{b.Append('\\',slashes);b.Append(c);}slashes=0;}b.Append('\\',slashes*2);return b.Append('"').ToString(); }
  public static Task<CommandResult> Run(string exe,IEnumerable<string> args,CancellationToken token,Action<string> output=null,int timeout=0) {
   return Task.Run(()=> {
    token.ThrowIfCancellationRequested();
    var commandArgs=string.Equals(Path.GetFileName(exe),"python.exe",StringComparison.OrdinalIgnoreCase)?new[]{"-X","utf8"}.Concat(args):args;
    var psi=new ProcessStartInfo(exe,string.Join(" ",commandArgs.Select(Quote))) { UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8,WorkingDirectory=Paths.Assets };
    psi.EnvironmentVariables["PYTHONIOENCODING"]="utf-8";
    using(var p=new Process()) {
     p.StartInfo=psi; var so=new StringBuilder();var se=new StringBuilder();object gate=new object();
     p.OutputDataReceived+=(s,e)=>{if(e.Data==null)return;lock(gate){if(so.Length>150000)so.Remove(0,75000);so.AppendLine(e.Data);}if(output!=null)output(e.Data);};
     p.ErrorDataReceived+=(s,e)=>{if(e.Data==null)return;lock(gate){if(se.Length>150000)se.Remove(0,75000);se.AppendLine(e.Data);}};
     p.Start();
     using(var job=new ProcessJob(p)) {
      p.BeginOutputReadLine(); p.BeginErrorReadLine(); var clock=Stopwatch.StartNew();
      try { while(!p.WaitForExit(80)){token.ThrowIfCancellationRequested();if(timeout>0&&clock.ElapsedMilliseconds>timeout)throw new TimeoutException("处理超时，请检查文件是否损坏或存储设备是否可用。");} p.WaitForExit();token.ThrowIfCancellationRequested();lock(gate)return new CommandResult{Code=p.ExitCode,Output=so.ToString(),Error=se.ToString()}; }
      finally { job.Dispose(); try{p.WaitForExit(4000);}catch{} }
     }
    }
   },token);
  }
  public static void Ensure(CommandResult r) {if(r.Code!=0)throw new InvalidOperationException(string.IsNullOrWhiteSpace(r.Error)?"处理失败，退出代码 "+r.Code:r.Error.Substring(Math.Max(0,r.Error.Length-2500)));}
 }
 public class Media {
  public string Path,Codec,PixelFormat,FpsText="25/1",ColorSpace,ColorTransfer,ColorPrimaries,ColorRange;
  public int Width,Height,SubtitleCount; public double Duration,Fps; public bool Subtitles,VariableFps;
  public double LastPreviewTime {get{return Math.Max(0,Duration-1/Math.Max(1,Fps));}}
  public bool TenBit {get{return (PixelFormat??"").Contains("10")||(PixelFormat??"").Contains("12");}}
  public bool Hdr {get{return ColorTransfer=="smpte2084"||ColorTransfer=="arib-std-b67";}}
 }
 public class Region {public int X,Y,W,H; public Region(){} public Region(int x,int y,int w,int h){X=x;Y=y;W=w;H=h;} }
 public class Options {public int Mode,Engine,Crf=20,Feather=4; public string Preset="veryfast";public bool KeepDepth,Gpu=true,GpuEncode;}
 public static class VideoEngine {
  static string S(Dictionary<string,object>d,string key){return d.ContainsKey(key)?Convert.ToString(d[key],CultureInfo.InvariantCulture):"";}
  static double Num(string s){double n;return double.TryParse(s,NumberStyles.Any,CultureInfo.InvariantCulture,out n)?n:0;}
  static double Rate(string s){var p=s.Split('/');return p.Length==2&&Num(p[1])>0?Num(p[0])/Num(p[1]):Num(s);}
  public static string F(double n){return n.ToString("0.######",CultureInfo.InvariantCulture);}
  public static async Task<Media> Probe(string path,CancellationToken token){
   if(!File.Exists(path))throw new FileNotFoundException("找不到视频文件",path);
   var r=await Runner.Run(Paths.Ffprobe,new[]{"-v","error","-show_streams","-show_format","-of","json",path},token,null,30000);Runner.Ensure(r);
   var json=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(r.Output);var streams=(IEnumerable)json["streams"];
   Dictionary<string,object> video=null;bool subs=false;int subtitleCount=0;
   foreach(Dictionary<string,object> stream in streams){if(S(stream,"codec_type")=="subtitle"){subs=true;subtitleCount++;}if(S(stream,"codec_type")=="video"&&video==null){var disp=stream.ContainsKey("disposition")?stream["disposition"] as Dictionary<string,object>:null;if(disp==null||S(disp,"attached_pic")!="1")video=stream;}}
   if(video==null)throw new InvalidOperationException("文件中没有可读取的视频画面。");
   var m=new Media{Path=path,Width=(int)Num(S(video,"width")),Height=(int)Num(S(video,"height")),Codec=S(video,"codec_name"),PixelFormat=S(video,"pix_fmt"),Subtitles=subs,ColorSpace=S(video,"color_space"),ColorTransfer=S(video,"color_transfer"),ColorPrimaries=S(video,"color_primaries"),ColorRange=S(video,"color_range")};
   m.SubtitleCount=subtitleCount;m.FpsText=S(video,"avg_frame_rate");m.Fps=Rate(m.FpsText);if(m.Fps<=0){m.FpsText=S(video,"r_frame_rate");m.Fps=Rate(m.FpsText);}if(m.Fps<=0){m.Fps=25;m.FpsText="25/1";}
   m.VariableFps=Math.Abs(m.Fps-Rate(S(video,"r_frame_rate")))>0.02;
   m.Duration=Num(S(video,"duration"));if(m.Duration<=0&&json.ContainsKey("format"))m.Duration=Num(S((Dictionary<string,object>)json["format"],"duration"));
   if(video.ContainsKey("side_data_list"))foreach(Dictionary<string,object> side in (IEnumerable)video["side_data_list"]){double rot=Num(S(side,"rotation"));if(Math.Abs(rot)%180>45&&Math.Abs(rot)%180<135){int w=m.Width;m.Width=m.Height;m.Height=w;break;}}
   if(m.Width<=0||m.Height<=0)throw new InvalidOperationException("视频尺寸无效。");return m;
  }
  public static async Task<string> Frame(Media media,double seconds,CancellationToken token){
   string file=Path.Combine(Paths.Cache,"frame-"+Guid.NewGuid().ToString("N")+".png");CacheStore.Begin(file);
   try { var r=await Runner.Run(Paths.Ffmpeg,new[]{"-hide_banner","-loglevel","error","-nostdin","-ss",F(Math.Max(0,Math.Min(seconds,media.LastPreviewTime))),"-i",media.Path,"-map","0:v:0","-frames:v","1","-vf","scale=w='min(1600,iw)':h='min(1600,ih)':force_original_aspect_ratio=decrease","-update","1",file},token,null,30000);Runner.Ensure(r);if(!File.Exists(file))throw new InvalidOperationException("该时间点没有可预览的画面。");return file; }catch{TryDelete(file);throw;}
  }
  public static bool IsSoft(Media m,Options o){return o.Mode==1||(o.Mode==0&&m.Subtitles);}
  public static bool IsAi(int engine){return engine==1||engine==3||engine==4;}
  public static string ModelName(int engine){return engine==3?"STTN":engine==4?"ProPainter":"LaMa";}
  public static void Validate(Media m,Options o,List<Region> boxes){
   if(IsSoft(m,o)){if(!m.Subtitles)throw new InvalidOperationException("此文件没有内嵌字幕轨。如字幕已经烧入画面，请选择硬字幕修复并框选。");return;}
   if(boxes.Count==0)throw new InvalidOperationException("请先在预览画面中拖动框选字幕区域。");
   foreach(var b in boxes)if(b.W<4||b.H<4||b.X<0||b.Y<0||b.X+b.W>m.Width||b.Y+b.H>m.Height)throw new InvalidOperationException("选区超出视频边界，请重新框选。");
   if(IsAi(o.Engine)){
    if(!File.Exists(Paths.Python))throw new InvalidOperationException("缺少 AI 运行环境 py。");
    string model=o.Engine==1?Paths.Model:Path.Combine(Paths.Assets,"models",o.Engine==3?"sttn":"propainter",o.Engine==3?"sttn.pth":"ProPainter.pth");
    if(!File.Exists(model)||new FileInfo(model).Length<1000000)throw new InvalidOperationException(ModelName(o.Engine)+" 模型尚未安装完整。");
    if(o.KeepDepth&&m.TenBit)throw new InvalidOperationException("AI 模型使用 8bit 图像。保留 10bit 请选择快速修复，或取消保留源位深。");if(m.Hdr)throw new InvalidOperationException("AI 模型暂不支持 HDR。请选择快速修复并保留源位深。");
   }
  }
  static Dictionary<string,bool> encoderCache=new Dictionary<string,bool>();
  public static async Task<bool> CanEncode(string encoder,CancellationToken token,int width=640,int height=360,string pixelFormat="yuv420p"){
   string key=encoder+":"+width+":"+height+":"+pixelFormat;
   lock(encoderCache){if(encoderCache.ContainsKey(key))return encoderCache[key];}
   var r=await Runner.Run(Paths.Ffmpeg,new[]{"-v","error","-f","lavfi","-i","color=s="+width+"x"+height+":r=25,format="+pixelFormat,"-frames:v","1","-c:v",encoder,"-pix_fmt",pixelFormat,"-f","null","-"},token,null,15000);
   bool ok=r.Code==0;lock(encoderCache)encoderCache[key]=ok;return ok;
  }
  static void AddColor(List<string> a,string key,string value){if(!string.IsNullOrEmpty(value)&&value!="unknown"&&value!="reserved"){a.Add(key);a.Add(value);}}
  public static async Task Process(Media m,Options o,List<Region> boxes,string destination,CancellationToken token,Action<double,string> progress,double start=0,double duration=0){
   Validate(m,o,boxes);string dst=Path.GetFullPath(destination);
   if(string.Equals(Path.GetFullPath(m.Path),dst,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("输出路径不能与原视频相同。");
   if(File.Exists(dst))throw new IOException("输出文件已存在，请更换名称，避免覆盖已有视频。");
   string folder=Path.GetDirectoryName(dst);if(!Directory.Exists(folder))throw new DirectoryNotFoundException("输出文件夹不存在。");
   string ext=Path.GetExtension(dst).ToLowerInvariant();if(ext!=".mp4"&&ext!=".mkv"&&ext!=".mov")throw new InvalidOperationException("输出格式请选择 MP4、MKV 或 MOV。");
   string id=Guid.NewGuid().ToString("N"),temp=Path.Combine(folder,"."+Path.GetFileNameWithoutExtension(dst)+".partial-"+id+ext),mask=Path.Combine(Paths.Cache,"mask-"+id+".png"),alpha=Path.Combine(Paths.Cache,"alpha-"+id+".png");
   double total=duration>0?Math.Min(duration,Math.Max(0,m.Duration-start)):m.Duration;
   CacheStore.TrackOutput(temp);CacheStore.Begin(mask);CacheStore.Begin(alpha);
   try{
    string gpuEncoder="";
    if(!IsSoft(m,o)&&o.GpuEncode){bool deep=o.KeepDepth&&m.TenBit;string candidate=deep?"hevc_nvenc":"h264_nvenc";int w=o.Engine==2?m.Width/2*2:m.Width,h=o.Engine==2?boxes.Min(b=>b.Y)/2*2:m.Height;string pix=w%2!=0||h%2!=0?(deep?"yuv444p10le":"yuv444p"):(deep?"yuv420p10le":"yuv420p");if(h>=16&&await CanEncode(candidate,token,w,h,pix))gpuEncoder=candidate;if(progress!=null)progress(0,gpuEncoder.Length>0?"GPU 编码："+gpuEncoder:"GPU 编码不支持当前参数，使用 CPU 编码");}
    if(!IsSoft(m,o)&&IsAi(o.Engine)){
     if(progress!=null)progress(0,"正在加载 AI 模型…");
     string boxesJson=new JavaScriptSerializer().Serialize(boxes.Select(b=>new[]{b.X,b.Y,b.W,b.H}).ToArray());
     var args=new List<string>{o.Engine==1?Paths.Script:Path.Combine(Paths.App,"temporal_inpaint.py"),m.Path,temp,boxesJson,o.Engine==1?Paths.Model:Paths.Assets,m.Width.ToString(),m.Height.ToString(),m.FpsText,Paths.Ffmpeg,Paths.Ffprobe,o.Gpu?"1":"0",F(start),F(duration),o.Crf.ToString(),o.Preset,o.Feather.ToString(),o.Engine==1?"2":"3"};
     if(o.Engine!=1)args.Add(o.Engine==3?"sttn":"propainter");args.Add(gpuEncoder.Length>0?gpuEncoder:"libx264");
     double pct=0;string device="";
     var r=await Runner.Run(Paths.Python,args,token,line=>{if(line.StartsWith("frame=")){double frame=Num(line.Substring(6));pct=total>0?Math.Min(99,frame/m.Fps/total*100):0;if(progress!=null)progress(pct,ModelName(o.Engine)+" 修补中"+device);}else if(line.StartsWith("status=")){string message=line.Substring(7);if(message.Contains("实际"))device=" · "+message;if(progress!=null)progress(pct,message);}});Runner.Ensure(r);
    }else{
     var a=new List<string>{"-hide_banner","-loglevel","error","-nostdin","-n"};if(start>0)a.AddRange(new[]{"-ss",F(start)});a.AddRange(new[]{"-i",m.Path});
     if(IsSoft(m,o)){a.AddRange(new[]{"-map","0:v?","-map","0:a?","-sn","-dn","-c","copy","-map_metadata","0","-map_chapters","0"});if(ext==".mkv")a.AddRange(new[]{"-map","0:t?"});if(duration>0)a.AddRange(new[]{"-t",F(duration)});}
     else{
      string filter;
      if(o.Engine==2){int h=boxes.Min(b=>b.Y)/2*2;if(h<16)throw new InvalidOperationException("裁切后的画面太小，请选择靠近底部的字幕。");filter="crop="+(m.Width/2*2)+":"+h+":0:0";a.AddRange(new[]{"-vf",filter,"-map","0:v:0"});}
      else {
       CreateMasks(m,boxes,o.Feather,mask,alpha);
       string escaped=mask.Replace('\\','/').Replace(":","\\:").Replace("'","'\\''");
       bool ten=o.KeepDepth&&m.TenBit;
       string planar=ten?"yuv420p10le":"yuv420p",gray=ten?"gray10le":"gray",full=ten?"yuv444p10le":"yuv444p";
       if(m.Width%2!=0||m.Height%2!=0)planar=full;
       a.AddRange(new[]{"-loop","1","-framerate",m.FpsText,"-i",alpha,"-filter_complex","[0:v:0]split=3[rawbase][work][clock];[clock][1:v:0]overlay=shortest=1:format=auto[masktimed];[rawbase]format="+planar+"[base];[work]removelogo=filename='"+escaped+"',format="+planar+"[fixed];[masktimed]format="+gray+",mergeplanes=0x000000:format="+full+",format="+planar+"[alpha];[base][fixed][alpha]maskedmerge[outv]","-map","[outv]"});
      }
      a.AddRange(new[]{"-map","0:a?","-map_metadata","0","-map_chapters","0","-sn","-c:a",duration>0?"aac":"copy"});
      bool deep=o.KeepDepth&&m.TenBit;string pix=deep?"yuv420p10le":"yuv420p";
      if(m.Width%2!=0||m.Height%2!=0)pix=deep?"yuv444p10le":"yuv444p";
      if(gpuEncoder.Length>0)a.AddRange(new[]{"-c:v",gpuEncoder,"-pix_fmt",pix,"-cq",o.Crf.ToString(),"-b:v","0","-preset",o.Preset=="slow"?"p6":o.Preset=="medium"?"p5":"p4","-fps_mode","passthrough"});
      else a.AddRange(new[]{"-c:v",deep?"libx265":"libx264","-pix_fmt",pix,"-crf",o.Crf.ToString(),"-preset",o.Preset,"-fps_mode","passthrough"});
      if(deep&&(ext==".mp4"||ext==".mov"))a.AddRange(new[]{"-tag:v","hvc1"});
      AddColor(a,"-colorspace",m.ColorSpace);AddColor(a,"-color_trc",m.ColorTransfer);AddColor(a,"-color_primaries",m.ColorPrimaries);AddColor(a,"-color_range",m.ColorRange);
      if(duration>0)a.AddRange(new[]{"-t",F(duration)});
     }
     if(ext==".mp4"||ext==".mov")a.AddRange(new[]{"-movflags","+faststart"});
     a.AddRange(new[]{"-progress","pipe:1","-nostats",temp});
     var r=await Runner.Run(Paths.Ffmpeg,a,token,line=>{if(line.StartsWith("out_time_us=")){double sec=Num(line.Substring(12))/1000000;if(progress!=null)progress(total>0?Math.Min(99,sec/total*100):0,"正在处理");}});Runner.Ensure(r);
    }
    token.ThrowIfCancellationRequested();var result=await Probe(temp,token);
    if(!File.Exists(temp)||new FileInfo(temp).Length<100||result.Subtitles)throw new InvalidOperationException("输出校验失败，未生成有效的无字幕轨视频。");
    if(!IsSoft(m,o)&&o.Engine!=2&&(result.Width!=m.Width||result.Height!=m.Height))throw new InvalidOperationException("输出尺寸校验失败。");
    if(!IsSoft(m,o)&&o.KeepDepth&&m.TenBit&&!result.TenBit)throw new InvalidOperationException("输出位深校验失败。");
    if(total>1&&result.Duration<total-Math.Max(0.5,2/m.Fps))throw new InvalidOperationException("输出时长不足，未交付不完整文件。");
    token.ThrowIfCancellationRequested();File.Move(temp,dst);if(progress!=null)progress(100,"处理完成");
   } finally{TryDelete(temp);TryDelete(mask);TryDelete(alpha);}
  }
  public static void CreateMasks(Media m,List<Region> boxes,int feather,string maskPath,string alphaPath){
   using(var hard=new Bitmap(m.Width,m.Height,System.Drawing.Imaging.PixelFormat.Format24bppRgb))using(var soft=new Bitmap(m.Width,m.Height,System.Drawing.Imaging.PixelFormat.Format24bppRgb)) {
    using(var g=Graphics.FromImage(hard))using(var gs=Graphics.FromImage(soft)){
     g.Clear(Color.Black);gs.Clear(Color.Black);
     foreach(var b in boxes){var r=new Rectangle(Math.Max(0,b.X-2),Math.Max(0,b.Y-2),0,0);r.Width=Math.Min(m.Width,b.X+b.W+2)-r.X;r.Height=Math.Min(m.Height,b.Y+b.H+2)-r.Y;var outer=r;outer.Inflate(feather,feather);outer.Intersect(new Rectangle(0,0,m.Width,m.Height));g.FillRectangle(Brushes.White,outer);
      for(int i=feather;i>=0;i--){var edge=r;edge.Inflate(i,i);int v=feather==0?255:(int)(255.0*(feather-i+1)/(feather+1));using(var brush=new SolidBrush(Color.FromArgb(v,v,v)))gs.FillRectangle(brush,edge);}
     }
    }hard.Save(maskPath,System.Drawing.Imaging.ImageFormat.Png);soft.Save(alphaPath,System.Drawing.Imaging.ImageFormat.Png);
   }
  }
  public static void TryDelete(string p){CacheStore.DeleteTemporary(p);}
 }
}
