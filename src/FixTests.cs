using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ZimuStudio {
 public static class FixTests {
  static void Assert(bool ok,string message){if(!ok)throw new Exception(message);}
  static double[] Marker(Image image){
   image.UpdateLayout();int w=(int)image.ActualWidth,h=(int)image.ActualHeight;var shot=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);shot.Render(image);
   byte[] bytes=new byte[w*h*4];shot.CopyPixels(bytes,w*4,0);double sum=0,xsum=0,ysum=0;
   for(int y=0;y<h;y++)for(int x=0;x<w;x++){int i=(y*w+x)*4;double weight=Math.Max(0,bytes[i+2]-Math.Max(bytes[i],bytes[i+1]));sum+=weight;xsum+=x*weight;ysum+=y*weight;}
   Assert(sum>10000,"test marker missing");return new[]{xsum/sum,ysum/sum};
  }
  public static async Task Run(Studio studio){
   var results=new List<string>();string folder=Path.Combine(Paths.Data,"fixes");Directory.CreateDirectory(folder);
   try{
    string wallpaper=Path.Combine(folder,"fixed-marker.png");using(var bmp=new System.Drawing.Bitmap(1920,1080))using(var g=System.Drawing.Graphics.FromImage(bmp)){g.Clear(System.Drawing.Color.FromArgb(45,45,45));g.FillEllipse(System.Drawing.Brushes.Red,740,350,160,160);g.DrawRectangle(System.Drawing.Pens.Cyan,350,200,1100,600);bmp.Save(wallpaper,System.Drawing.Imaging.ImageFormat.Png);}
    studio.C<Slider>("OpacitySlider").Value=100;studio.C<Slider>("BlurSlider").Value=0;await studio.SetWallpaper(wallpaper,false);await Task.Delay(100);
    var image=studio.C<Image>("Wallpaper");double[] origin=Marker(image);var size=new Size(image.ActualWidth,image.ActualHeight);studio.Snapshot(Path.Combine(folder,"blur-0.png"));
    foreach(double blur in new[]{.5,4,10,24,40,0}){
     studio.C<Slider>("BlurSlider").Value=blur;await studio.WallpaperRenderTask;await Task.Delay(40);double[] current=Marker(image);
     double drift=Math.Sqrt(Math.Pow(current[0]-origin[0],2)+Math.Pow(current[1]-origin[1],2));Assert(drift<.5,"Wallpaper shifted by "+drift+" pixels at blur "+blur);
     Assert(image.ActualWidth==size.Width&&image.ActualHeight==size.Height,"wallpaper layout changed");results.Add("PASS blur="+blur+", marker drift="+drift.ToString("0.000")+" pixels");
     if(blur==40)studio.Snapshot(Path.Combine(folder,"blur-40.png"));
    }
    for(int n=0;n<30;n++)studio.C<Slider>("BlurSlider").Value=n;studio.C<Slider>("BlurSlider").Value=7;await studio.WallpaperRenderTask;
    Assert(studio.C<TextBlock>("BlurValue").Text=="7.0","latest blur value lost");Assert(Math.Abs(Marker(image)[0]-origin[0])<.5,"rapid dragging moved wallpaper");results.Add("PASS rapid dragging settles on latest value without position drift");
    studio.C<Slider>("BlurSlider").Value=40;studio.ClearWallpaper();await studio.WallpaperRenderTask;Assert(image.Source==null,"stale blur result restored removed wallpaper");results.Add("PASS removing wallpaper discards pending blur result");
    results.Add("TOTAL 0 failures");
   }catch(Exception ex){results.Add("FAIL "+ex);Environment.ExitCode=1;}
   finally{File.WriteAllLines(Path.Combine(folder,"fix-results.txt"),results);studio.Window.Close();}
  }
 }
}
