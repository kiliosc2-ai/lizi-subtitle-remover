using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ZimuStudio {
 // Blur pixels on a fixed canvas. Neither layout bounds nor crop coordinates
 // depend on the radius; edges are extended rather than resizing the picture.
 public sealed class WallpaperBitmap {
  readonly byte[] pixels;public readonly int Width,Height;public readonly BitmapSource Original;
  public WallpaperBitmap(BitmapSource source){
   if(Math.Max(source.PixelWidth,source.PixelHeight)>2560){double scale=2560.0/Math.Max(source.PixelWidth,source.PixelHeight);source=new TransformedBitmap(source,new ScaleTransform(scale,scale));source.Freeze();}
   var converted=new FormatConvertedBitmap(source,PixelFormats.Pbgra32,null,0);converted.Freeze();Original=converted;Width=converted.PixelWidth;Height=converted.PixelHeight;pixels=new byte[Width*Height*4];converted.CopyPixels(pixels,Width*4,0);
  }
  public BitmapSource Blur(double radius){
   if(radius<=0)return Original;
   // Three separable box passes approximate a Gaussian, with clamped borders.
   double sigma=radius/2;int lower=(int)Math.Floor(Math.Sqrt(4*sigma*sigma+1));if(lower%2==0)lower--;lower=Math.Max(1,lower);int upper=lower+2;
   int count=(int)Math.Round((12*sigma*sigma-3*lower*lower-12*lower-9)/(-4.0*lower-4));count=Math.Max(0,Math.Min(3,count));
   byte[] from=pixels,a=new byte[pixels.Length],b=new byte[pixels.Length];
   for(int i=0;i<3;i++){int r=((i<count?lower:upper)-1)/2;if(r==0)continue;Box(from,a,Width,Height,r,true);Box(a,b,Width,Height,r,false);from=b;}
   var result=BitmapSource.Create(Width,Height,Original.DpiX,Original.DpiY,PixelFormats.Pbgra32,null,from,Width*4);result.Freeze();return result;
  }
  static void Box(byte[] source,byte[] target,int width,int height,int radius,bool horizontal){
   int lines=horizontal?height:width,length=horizontal?width:height,step=horizontal?4:width*4,diameter=radius*2+1;
   Parallel.For(0,lines,new ParallelOptions{MaxDegreeOfParallelism=4},line=>{
    int origin=horizontal?line*width*4:line*4;
    for(int channel=0;channel<4;channel++){
     int sum=0;for(int i=-radius;i<=radius;i++)sum+=source[origin+Math.Max(0,Math.Min(length-1,i))*step+channel];
     for(int x=0;x<length;x++){target[origin+x*step+channel]=(byte)((sum+diameter/2)/diameter);sum+=source[origin+Math.Min(length-1,x+radius+1)*step+channel]-source[origin+Math.Max(0,x-radius)*step+channel];}
    }
   });
  }
 }
 public partial class Studio {
  WallpaperBitmap wallpaperPixels;double requestedBlur=double.NaN;int blurVersion;bool blurRunning;
  public Task WallpaperRenderTask=Task.FromResult(0);
  void UpdateWallpaperBlur(){
   if(wallpaperPixels==null||requestedBlur==Settings.Blur)return;
   requestedBlur=Settings.Blur;blurVersion++;if(!blurRunning)WallpaperRenderTask=RenderWallpaperBlur();
  }
  async Task RenderWallpaperBlur(){
   blurRunning=true;
   try{while(!Closing&&wallpaperPixels!=null){int version=blurVersion;var pixels=wallpaperPixels;double radius=requestedBlur;
    var bitmap=await Task.Run(()=>pixels.Blur(radius));
    if(Closing)return;if(pixels!=wallpaperPixels)continue;
    C<Image>("Wallpaper").Source=bitmap;if(version==blurVersion)break;
   }}catch(Exception ex){if(!Closing)Log("壁纸模糊未更新："+ex.Message);}finally{blurRunning=false;}
  }
  public async Task SetWallpaper(string path,bool persist){
   int version=++wallVersion;
   try{
    var pixels=await Task.Run(()=>new WallpaperBitmap(LoadBitmap(path,1920)));double radius=Settings.Blur;
    var bitmap=await Task.Run(()=>pixels.Blur(radius));if(Closing||version!=wallVersion)return;
    var image=C<Image>("Wallpaper");var previous=C<Image>("WallpaperPrevious");previous.Source=image.Source;previous.Effect=null;previous.Opacity=image.Opacity;
    wallpaperPixels=pixels;requestedBlur=radius;blurVersion++;image.Effect=null;image.Source=bitmap;
    C<TextBlock>("WallpaperName").Text=System.IO.Path.GetFileName(path);Settings.Wallpaper=path;UpdateAppearance();
    Motion.Fade(image,0,Settings.Opacity/100,320);Motion.Fade(previous,previous.Opacity,0,320);
    if(persist){Save();Log("壁纸已更新："+System.IO.Path.GetFileName(path));}
    await Task.Delay(350);if(!Closing&&version==wallVersion)previous.Source=null;
   }catch(Exception ex){if(version==wallVersion&&!Closing)Log("壁纸加载失败，保留当前背景："+ex.Message);}
  }
  public void ClearWallpaper(){wallVersion++;blurVersion++;wallpaperPixels=null;requestedBlur=double.NaN;C<Image>("Wallpaper").Source=null;C<Image>("WallpaperPrevious").Source=null;Settings.Wallpaper="";C<TextBlock>("WallpaperName").Text="尚未设置壁纸";Save();}
 }
}
