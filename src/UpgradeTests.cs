using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ZimuStudio {
 public static class UpgradeTests {
  public static async Task Run(){
   string dir=Path.Combine(Paths.Data,"upgrade");Directory.CreateDirectory(dir);var log=new List<string>();int failures=0;
   string source=Path.Combine(Paths.Data,"tests","sample source 中文.mp4");var media=await VideoEngine.Probe(source,CancellationToken.None);
   var boxes=new List<Region>{new Region(64,134,196,32)};
   Func<string,Func<Task>,Task> check=async(name,fn)=>{try{await fn();log.Add("PASS "+name);}catch(Exception ex){failures++;log.Add("FAIL "+name+"\n"+ex);}File.WriteAllLines(Path.Combine(dir,"upgrade-results.txt"),log);};
   await check("CUDA runtime real tensor test and device identity",async()=>{var r=await Runner.Run(Paths.Python,new[]{Path.Combine(Paths.App,"gpu_runtime.py")},CancellationToken.None,null,90000);Runner.Ensure(r);if(!r.Output.Contains("\"cuda\": true"))throw new Exception(r.Output);log.Add(r.Output.Trim());});
   await check("NVENC actual H264 encode",async()=>{if(!await VideoEngine.CanEncode("h264_nvenc",CancellationToken.None))throw new Exception("NVENC unavailable");string p=Path.Combine(dir,"nvenc.mp4");VideoEngine.TryDelete(p);await VideoEngine.Process(media,new Options{Mode=2,GpuEncode=true},boxes,p,CancellationToken.None,null);});
   await check("MP4 mov_text subtitles: remove tracks without selection",async()=>{string sub=Path.Combine(Paths.Data,"tests","sub.srt"),input=Path.Combine(dir,"soft-mp4.mp4"),output=Path.Combine(dir,"soft-clean.mp4");var r=await Runner.Run(Paths.Ffmpeg,new[]{"-y","-v","error","-i",source,"-i",sub,"-map","0","-map","1","-c:v","copy","-c:a","copy","-c:s","mov_text",input},CancellationToken.None);Runner.Ensure(r);var m=await VideoEngine.Probe(input,CancellationToken.None);if(m.SubtitleCount!=1)throw new Exception("wrong track count");VideoEngine.TryDelete(output);await VideoEngine.Process(m,new Options{Mode=1},new List<Region>(),output,CancellationToken.None,null);if((await VideoEngine.Probe(output,CancellationToken.None)).Subtitles)throw new Exception("subtitle remained");});
   await check("MKV font attachment to MP4 no longer fails",async()=>{string input=Path.Combine(dir,"attached.mkv"),output=Path.Combine(dir,"attached-clean.mp4"),original=Path.Combine(Paths.Data,"tests","soft.mkv");var r=await Runner.Run(Paths.Ffmpeg,new[]{"-y","-v","error","-i",original,"-map","0","-c","copy","-attach",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Fonts","arial.ttf"),"-metadata:s:t","mimetype=application/x-truetype-font",input},CancellationToken.None);Runner.Ensure(r);var m=await VideoEngine.Probe(input,CancellationToken.None);VideoEngine.TryDelete(output);await VideoEngine.Process(m,new Options{Mode=1},new List<Region>(),output,CancellationToken.None,null);});
   foreach(int engine in new[]{1,3,4}){int selected=engine;await check(VideoEngine.ModelName(engine)+" GPU inference + NVENC + audio/video verification",async()=>{string output=Path.Combine(dir,"model-"+selected+".mkv");VideoEngine.TryDelete(output);var statuses=new List<string>();await VideoEngine.Process(media,new Options{Mode=2,Engine=selected,Gpu=true,GpuEncode=true},boxes,output,CancellationToken.None,(p,s)=>{if(statuses.Count==0||statuses.Last()!=s)statuses.Add(s);},0,.5);var result=await VideoEngine.Probe(output,CancellationToken.None);if(result.Width!=media.Width||result.Height!=media.Height||result.Duration<.45)throw new Exception("invalid output");if(!statuses.Any(s=>s.Contains("CUDAExecutionProvider")||s.Contains("NVIDIA")))throw new Exception("GPU inference not confirmed: "+string.Join(" | ",statuses));if(!statuses.Any(s=>s.Contains("GPU 编码：h264_nvenc")))throw new Exception("NVENC not used");log.Add(string.Join(" | ",statuses.Distinct()));});}
   await check("temporal processing across chunk boundaries: exact frame count",async()=>{string output=Path.Combine(dir,"sttn-full.mkv");VideoEngine.TryDelete(output);await VideoEngine.Process(media,new Options{Mode=2,Engine=3,Gpu=true,GpuEncode=true},boxes,output,CancellationToken.None,null);var r=await Runner.Run(Paths.Ffprobe,new[]{"-v","error","-count_frames","-select_streams","v:0","-show_entries","stream=nb_read_frames","-of","csv=p=0",output},CancellationToken.None);Runner.Ensure(r);if(r.Output.Trim()!="24")throw new Exception("frame loss: "+r.Output);});
   log.Add("TOTAL "+failures+" failures");File.WriteAllLines(Path.Combine(dir,"upgrade-results.txt"),log);Environment.ExitCode=failures==0?0:1;
  }
 }
}
