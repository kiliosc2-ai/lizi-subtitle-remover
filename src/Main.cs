using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace ZimuStudio {
 public partial class Studio {
  public Window Window; public Config Settings; public Media Media;
  public List<Region> Boxes=new List<Region>();
  public bool Busy,Closing; bool initialized,loading,suppressSeek,drawing; int mediaVersion,wallVersion;
  public CancellationTokenSource JobToken; CancellationTokenSource frameToken,loadToken;
  DispatcherTimer seekTimer,saveTimer,progressTimer;
  Point dragStart; System.Windows.Shapes.Rectangle draft;
  double progressValue; string progressMessage=""; readonly object progressGate=new object(); Stopwatch jobWatch;
  public string LastOutput;
  public T C<T>(string name) where T:FrameworkElement {return (T)Window.FindName(name);}
  public Studio(){
   Paths.Init();Settings=Config.Load();
   using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("MainWindow.xaml"))Window=(Window)XamlReader.Load(stream);
   Window.Title="栗子去字幕 · v"+AppVersion;Window.UseLayoutRounding=true;Window.SnapsToDevicePixels=true;
   using(var avatar=Assembly.GetExecutingAssembly().GetManifestResourceStream("avatar.png")){var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=avatar;image.EndInit();image.Freeze();C<Image>("Avatar").Source=image;}
   using(var icon=Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico")){var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=icon;image.EndInit();image.Freeze();Window.Icon=image;}
   InitializeValues();BuildPalettes();ApplyTheme();Wire();initialized=true;
   Window.Loaded+=async(s,e)=>{Motion.Enabled=Settings.Animation;Motion.Attach(Window);Motion.SmoothScroll(C<ScrollViewer>("ProcessingPanel"));Motion.SmoothScroll(C<ScrollViewer>("AppearancePanel"));Motion.SmoothScroll(C<ScrollViewer>("StoragePanel"));Motion.Reveal(C<Grid>("Root"));if(!string.IsNullOrEmpty(Settings.Wallpaper))await SetWallpaper(Settings.Wallpaper,false);Log("就绪。支持 LaMa / STTN / ProPainter，多选区与无损字幕轨移除。");await DetectGpu();};
   Window.Closing+=OnClosing;Window.Closed+=(s,e)=>{Closing=true;seekTimer.Stop();saveTimer.Stop();progressTimer.Stop();if(frameToken!=null)frameToken.Cancel();if(loadToken!=null)loadToken.Cancel();SystemEvents.UserPreferenceChanged-=SystemPreferenceChanged;};
   SystemEvents.UserPreferenceChanged+=SystemPreferenceChanged;
  }
  void InitializeValues(){
   C<ComboBox>("ModeCombo").SelectedIndex=Settings.Mode;C<ComboBox>("EngineCombo").SelectedIndex=Settings.Engine;C<ComboBox>("QualityCombo").SelectedIndex=Settings.Quality;C<ComboBox>("SpeedCombo").SelectedIndex=Settings.Speed;C<ComboBox>("ThemeCombo").SelectedIndex=Settings.Theme;
   C<CheckBox>("DepthCheck").IsChecked=Settings.KeepDepth;C<CheckBox>("GpuCheck").IsChecked=Settings.Gpu;C<CheckBox>("GpuEncodeCheck").IsChecked=Settings.GpuEncode;C<CheckBox>("AnimationCheck").IsChecked=Settings.Animation;
   C<Slider>("OpacitySlider").Value=Settings.Opacity;C<Slider>("BlurSlider").Value=Settings.Blur;C<Slider>("TintSlider").Value=Settings.Tint;C<Slider>("FeatherSlider").Value=Settings.Feather;
   UpdateEngineHint();UpdateAppearance();
  }
  void Wire(){
   seekTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};seekTimer.Tick+=async(s,e)=>{seekTimer.Stop();await Extract();};
   saveTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(400)};saveTimer.Tick+=(s,e)=>{saveTimer.Stop();Save();};
   progressTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(120)};progressTimer.Tick+=(s,e)=>{if(!Busy)return;double v;string t;lock(progressGate){v=progressValue;t=progressMessage;}C<ProgressBar>("JobProgress").IsIndeterminate=v<=0;C<ProgressBar>("JobProgress").Value=v;C<TextBlock>("StatusText").Text=t+" · "+v.ToString("0")+"% · 已用 "+jobWatch.Elapsed.TotalSeconds.ToString("0")+" 秒";};
   C<Button>("ImportButton").Click+=async(s,e)=>await Browse();
   C<Button>("AuthorButton").Click+=(s,e)=>CreateAuthorWindow().ShowDialog();
   C<Button>("ThemeButton").Click+=(s,e)=>{C<ComboBox>("ThemeCombo").SelectedIndex=IsDark()?1:0;};
   C<Button>("WorkspaceButton").Click+=(s,e)=>ShowAppearance(false);C<Button>("AppearanceButton").Click+=(s,e)=>ShowAppearance(true);C<Button>("LogsButton").Click+=(s,e)=>C<Expander>("LogExpander").IsExpanded=!C<Expander>("LogExpander").IsExpanded;
   foreach(string name in new[]{"ModeCombo","EngineCombo","QualityCombo","SpeedCombo","ThemeCombo"})C<ComboBox>(name).SelectionChanged+=(s,e)=>Changed();
   foreach(string name in new[]{"DepthCheck","GpuCheck","GpuEncodeCheck","AnimationCheck"}){C<CheckBox>(name).Checked+=(s,e)=>Changed();C<CheckBox>(name).Unchecked+=(s,e)=>Changed();}
   C<Button>("DetectGpuButton").Click+=async(s,e)=>await DetectGpu();
   C<Button>("StorageButton").Click+=(s,e)=>ShowStorage();C<Button>("CleanCacheButton").Click+=async(s,e)=>await CleanCache();C<Button>("RefreshCacheButton").Click+=async(s,e)=>await RefreshCacheInfo();
   C<Button>("SwitchBurnButton").Click+=(s,e)=>{C<ComboBox>("ModeCombo").SelectedIndex=2;Status("已切换硬字幕 · 请拖动框选画面中的文字");};
   foreach(string name in new[]{"OpacitySlider","BlurSlider","TintSlider","FeatherSlider"})C<Slider>(name).ValueChanged+=(s,e)=>Changed();
   C<Button>("WallpaperButton").Click+=async(s,e)=>{var dlg=new OpenFileDialog{Title="选择壁纸",Filter="图片|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff"};if(dlg.ShowDialog(Window)==true)await SetWallpaper(dlg.FileName,true);};
   C<Button>("ClearWallpaperButton").Click+=(s,e)=>ClearWallpaper();C<Button>("ResetAppearanceButton").Click+=(s,e)=>{ClearWallpaper();SelectPalette(0);C<Slider>("GradientSlider").Value=32;C<ComboBox>("ThemeCombo").SelectedIndex=0;C<Slider>("OpacitySlider").Value=65;C<Slider>("BlurSlider").Value=14;C<Slider>("TintSlider").Value=30;C<CheckBox>("AnimationCheck").IsChecked=true;};
   C<Button>("UndoButton").Click+=(s,e)=>Undo();C<Button>("ClearButton").Click+=(s,e)=>{if(!Busy&&!cleaningCache){Boxes.Clear();DrawBoxes();}};
   C<Slider>("Timeline").ValueChanged+=(s,e)=>{UpdateTime();if(suppressSeek||Media==null||Busy||cleaningCache)return;CancelFrame();seekTimer.Stop();seekTimer.Start();};
   C<Button>("BackButton").Click+=(s,e)=>C<Slider>("Timeline").Value=Math.Max(0,C<Slider>("Timeline").Value-.5);C<Button>("ForwardButton").Click+=(s,e)=>C<Slider>("Timeline").Value=Math.Min(C<Slider>("Timeline").Maximum,C<Slider>("Timeline").Value+.5);
   C<Button>("RunButton").Click+=async(s,e)=>await Run(0);C<Button>("CompareButton").Click+=async(s,e)=>await Run(1);C<Button>("ClipButton").Click+=async(s,e)=>await Run(2);C<Button>("CancelButton").Click+=(s,e)=>{if(JobToken!=null){JobToken.Cancel();Status("正在取消并回收后台进程…");}};
   C<Button>("CloseCompareButton").Click+=(s,e)=>C<Border>("CompareOverlay").Visibility=Visibility.Collapsed;
   C<Button>("OutputBrowseButton").Click+=(s,e)=>{if(Busy||cleaningCache)return;var dlg=new SaveFileDialog{Filter="MP4 视频|*.mp4|Matroska 视频|*.mkv|MOV 视频|*.mov",FileName=string.IsNullOrEmpty(C<TextBox>("OutputPath").Text)?"video.clean.mp4":Path.GetFileName(C<TextBox>("OutputPath").Text),OverwritePrompt=true};if(dlg.ShowDialog(Window)==true)C<TextBox>("OutputPath").Text=dlg.FileName;};
   C<Button>("OpenOutputButton").Click+=(s,e)=>{try{string p=LastOutput??C<TextBox>("OutputPath").Text;if(File.Exists(p))Process.Start("explorer.exe","/select,"+Runner.Quote(p));else if(!string.IsNullOrEmpty(p)&&Directory.Exists(Path.GetDirectoryName(p)))Process.Start("explorer.exe",Runner.Quote(Path.GetDirectoryName(p)));}catch(Exception ex){Error(ex);}};
   Window.PreviewDragOver+=(s,e)=>{e.Effects=!Busy&&!cleaningCache&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
   Window.PreviewDrop+=async(s,e)=>{e.Handled=true;if(Busy||cleaningCache)return;var files=e.Data.GetData(DataFormats.FileDrop) as string[];if(files!=null&&files.Length>0)await Load(files[0]);};
   Window.PreviewKeyDown+=async(s,e)=>{if(e.Key==Key.O&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;await Browse();}else if(e.Key==Key.Enter&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;await Run(0);}else if(e.Key==Key.Escape){C<Border>("CompareOverlay").Visibility=Visibility.Collapsed;}else if(e.Key==Key.Delete&&!(Keyboard.FocusedElement is TextBox)){Undo();e.Handled=true;}};
   var canvas=C<Canvas>("SelectionCanvas");canvas.MouseLeftButtonDown+=(s,e)=>{if(Media==null||Busy||cleaningCache||C<Image>("PreviewImage").Source==null||Boxes.Count>=16)return;var point=e.GetPosition(canvas);if(!ImageRect().Contains(point))return;drawing=true;dragStart=point;canvas.CaptureMouse();draft=new System.Windows.Shapes.Rectangle{Stroke=(Brush)Window.Resources["Accent"],StrokeThickness=1.5,Fill=new SolidColorBrush(Color.FromArgb(40,163,148,255))};canvas.Children.Add(draft);e.Handled=true;};
   canvas.MouseMove+=(s,e)=>{if(!drawing)return;Point p=ClampPoint(e.GetPosition(canvas));Canvas.SetLeft(draft,Math.Min(p.X,dragStart.X));Canvas.SetTop(draft,Math.Min(p.Y,dragStart.Y));draft.Width=Math.Abs(p.X-dragStart.X);draft.Height=Math.Abs(p.Y-dragStart.Y);};
   canvas.MouseLeftButtonUp+=(s,e)=>{if(!drawing)return;drawing=false;Point p=ToVideo(ClampPoint(e.GetPosition(canvas))),a=ToVideo(dragStart);canvas.ReleaseMouseCapture();var b=new Region((int)Math.Min(a.X,p.X),(int)Math.Min(a.Y,p.Y),(int)Math.Abs(p.X-a.X),(int)Math.Abs(p.Y-a.Y));if(b.W>=4&&b.H>=4)Boxes.Add(b);DrawBoxes();};
   canvas.LostMouseCapture+=(s,e)=>{if(drawing){drawing=false;DrawBoxes();}};C<Grid>("PreviewHost").SizeChanged+=(s,e)=>DrawBoxes();
  }
  public Window CreateAuthorWindow(){
   var dialog=new Window{Title="作者简介 · 栗子去字幕",Width=420,Height=440,ResizeMode=ResizeMode.NoResize,Owner=Window,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,FontFamily=Window.FontFamily,FontSize=13,Background=(Brush)Window.Resources["Card"],Foreground=(Brush)Window.Resources["Text"],Icon=Window.Icon,UseLayoutRounding=true};
   dialog.Resources=Window.Resources;
   var body=new StackPanel{Margin=new Thickness(28)};
   var header=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,20)};
   var avatar=new Image{Source=C<Image>("Avatar").Source,Width=56,Height=56,Stretch=Stretch.UniformToFill,Clip=new RectangleGeometry(new Rect(0,0,56,56),16,16)};
   header.Children.Add(avatar);var title=new StackPanel{Margin=new Thickness(14,2,0,0)};title.Children.Add(new TextBlock{Text="作者简介",FontSize=22,FontWeight=FontWeights.SemiBold});title.Children.Add(new TextBlock{Text="栗子去字幕 · v"+AppVersion,FontSize=12,Foreground=(Brush)Window.Resources["Muted"],Margin=new Thickness(0,6,0,0)});header.Children.Add(title);body.Children.Add(header);
   string[] platforms={"抖音","快手","QQ"},accounts={"YZBI_AMV","YZBI_amv","2104136931"};
   for(int i=0;i<accounts.Length;i++){string account=accounts[i];var row=new Button{Content=platforms[i]+"    "+account+"    ⧉",Margin=new Thickness(0,0,0,10),Height=46,ToolTip="点击复制账号"};row.Click+=(s,e)=>{try{Clipboard.SetText(account);row.ToolTip="已复制";row.Content="已复制  "+account;}catch(Exception ex){Log("复制账号失败："+ex.Message);}};body.Children.Add(row);}
   body.Children.Add(new TextBlock{Text="点击账号即可复制",FontSize=11,Foreground=(Brush)Window.Resources["Muted"],HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,5,0,15)});
   var close=new Button{Content="关闭",IsCancel=true};close.Click+=(s,e)=>dialog.Close();body.Children.Add(close);dialog.Content=body;return dialog;
  }
  void SystemPreferenceChanged(object sender,UserPreferenceChangedEventArgs e){if(Settings.Theme==2&&!Closing)Window.Dispatcher.BeginInvoke(new Action(ApplyTheme));}
  public bool IsDark(){if(Settings.Theme!=2)return Settings.Theme==0;try{using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))return key==null||Convert.ToInt32(key.GetValue("AppsUseLightTheme",0))==0;}catch{return true;}}
  public void ApplyTheme(){bool dark=IsDark();string[] keys={"Bg","Card","Field","Line","Text","Muted","Accent","AccentSoft"};string[] values=dark?new[]{"#101119","#1B1D29","#242736","#343747","#F2F2FA","#9DA2B9","#AA9BFF","#302B4B"}:new[]{"#F1F2F8","#FFFFFF","#F5F5FB","#DCDDE9","#202034","#6D7187","#6752C8","#ECE7FD"};for(int i=0;i<keys.Length;i++){Color target=(Color)ColorConverter.ConvertFromString(values[i]);var old=Window.Resources[keys[i]] as SolidColorBrush;var brush=new SolidColorBrush(target);if(initialized&&Settings.Animation&&old!=null)brush.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(old.Color,target,TimeSpan.FromMilliseconds(280)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});Window.Resources[keys[i]]=brush;}ApplyPalette(true);C<Button>("ThemeButton").Content=dark?"◐  浅色":"◑  深色";}
  void ShowAppearance(bool show){ShowPanel(show?"AppearancePanel":"ProcessingPanel");}
  void ShowPanel(string name){foreach(string panel in new[]{"ProcessingPanel","AppearancePanel","StoragePanel"})C<ScrollViewer>(panel).Visibility=panel==name?Visibility.Visible:Visibility.Collapsed;string[] buttons={"WorkspaceButton","AppearanceButton","StorageButton"},panels={"ProcessingPanel","AppearancePanel","StoragePanel"};for(int i=0;i<buttons.Length;i++)C<Button>(buttons[i]).SetResourceReference(Control.BackgroundProperty,panels[i]==name?"AccentSoft":"Card");Motion.Reveal(C<ScrollViewer>(name));}
  void Changed(){if(!initialized)return;int oldTheme=Settings.Theme;Settings.Theme=C<ComboBox>("ThemeCombo").SelectedIndex;Settings.Mode=C<ComboBox>("ModeCombo").SelectedIndex;Settings.Engine=C<ComboBox>("EngineCombo").SelectedIndex;Settings.Quality=C<ComboBox>("QualityCombo").SelectedIndex;Settings.Speed=C<ComboBox>("SpeedCombo").SelectedIndex;Settings.KeepDepth=C<CheckBox>("DepthCheck").IsChecked==true;Settings.Gpu=C<CheckBox>("GpuCheck").IsChecked==true;Settings.GpuEncode=C<CheckBox>("GpuEncodeCheck").IsChecked==true;Settings.Animation=C<CheckBox>("AnimationCheck").IsChecked==true;Settings.Opacity=C<Slider>("OpacitySlider").Value;Settings.Blur=C<Slider>("BlurSlider").Value;Settings.Tint=C<Slider>("TintSlider").Value;Settings.Feather=(int)C<Slider>("FeatherSlider").Value;Motion.Enabled=Settings.Animation;if(oldTheme!=Settings.Theme)ApplyTheme();UpdateAppearance();UpdateEngineHint();saveTimer.Stop();saveTimer.Start();}
  void UpdateEngineHint(){
   string[] hints={"适合简单背景；支持 GPU 编码，画面修复仍由 CPU 完成。","LaMa 逐帧修补，适合较小区域。AI 输出为 8bit 恒定帧率。","从最上方选区开始裁去底部，会改变视频高度。","STTN 联合邻近帧修复，适合连续字幕区域；8bit 恒定帧率。","ProPainter 使用光流和邻近帧修复，较慢、占用显存较多；非商业模型，8bit 恒定帧率。"};
   C<TextBlock>("EngineHint").Text=hints[Settings.Engine];C<CheckBox>("GpuCheck").IsEnabled=true;C<Slider>("FeatherSlider").IsEnabled=Settings.Engine!=2;C<TextBlock>("FeatherText").Text=Settings.Feather+" px";UpdateSubtitleHint();
  }
  void UpdateSubtitleHint(){
   bool soft=Media!=null&&VideoEngine.IsSoft(Media,GetOptions());
   C<TextBlock>("SubtitleHint").Text=Media==null?"导入后自动检测字幕轨":Media.Subtitles?"检测到 "+Media.SubtitleCount+" 条字幕轨 · 可无损移除":"检测到 0 条字幕轨。画面中的文字需要硬字幕修复；软字幕模式不会擦除画面。";
   C<Button>("SwitchBurnButton").Visibility=Media!=null&&!Media.Subtitles&&Settings.Mode!=2?Visibility.Visible:Visibility.Collapsed;
   C<ComboBox>("EngineCombo").IsEnabled=!soft;C<ComboBox>("QualityCombo").IsEnabled=!soft;C<ComboBox>("SpeedCombo").IsEnabled=!soft;
   C<Button>("RunButton").Content=soft?"无损移除字幕轨 →":"开始去字幕  →";
  }
  public async Task DetectGpu(){
   var button=C<Button>("DetectGpuButton");if(!button.IsEnabled)return;button.IsEnabled=false;C<TextBlock>("GpuStatus").Text="正在检测 GPU 推理与编码…";
   try{var r=await Runner.Run(Paths.Python,new[]{Path.Combine(Paths.App,"gpu_runtime.py")},CancellationToken.None,null,60000);Runner.Ensure(r);var info=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,object>>(r.Output);bool cuda=Convert.ToBoolean(info["cuda"]);bool nvenc=await VideoEngine.CanEncode("h264_nvenc",CancellationToken.None);if(Closing)return;C<TextBlock>("GpuStatus").Text=(cuda?Convert.ToString(info["name"])+" · "+(Convert.ToDouble(info["memory_mb"])/1024).ToString("0.0")+" GB":"AI 推理：CPU，CUDA 未就绪")+"\n"+(nvenc?"NVENC 硬件编码可用":"硬件编码不可用，将使用 CPU");if(!cuda&&!string.IsNullOrWhiteSpace(Convert.ToString(info["error"])))Log("GPU 检测："+Convert.ToString(info["error"]));}
   catch(Exception ex){if(!Closing){C<TextBlock>("GpuStatus").Text="GPU 检测失败 · 可继续使用 CPU";Log("GPU 检测失败："+ex.Message);}}finally{if(!Closing)button.IsEnabled=true;}
  }
  void UpdateAppearance(){C<Image>("Wallpaper").Opacity=Settings.Opacity/100;C<Border>("WallpaperTint").Opacity=Settings.Tint/100;C<TextBlock>("BlurValue").Text=Settings.Blur.ToString("0.0");UpdateWallpaperBlur();}
  public static BitmapSource LoadBitmap(string path,int maxWidth){using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)){var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelWidth=maxWidth;image.StreamSource=stream;image.EndInit();image.Freeze();return image;}}
  public void Save(){try{Settings.Save();}catch(Exception ex){Log("设置保存失败："+ex.Message);}}
  async Task Browse(){if(Busy||cleaningCache)return;var dlg=new OpenFileDialog{Filter="视频文件|*.mp4;*.mkv;*.mov;*.avi;*.webm;*.m4v;*.ts;*.wmv|所有文件|*.*"};if(dlg.ShowDialog(Window)==true)await Load(dlg.FileName);}
  public async Task Load(string path){if(Busy||cleaningCache)return;int version=++mediaVersion;if(loadToken!=null)loadToken.Cancel();loadToken=new CancellationTokenSource();var token=loadToken.Token;CancelFrame();loading=true;UpdateButtons();Status("正在读取视频…");try{var next=await VideoEngine.Probe(path,token);if(Closing||version!=mediaVersion)return;Media=next;UpdateSubtitleHint();Boxes.Clear();C<Image>("PreviewImage").Source=null;C<TextBlock>("MediaTitle").Text=Path.GetFileName(path);C<TextBlock>("MediaTitle").ToolTip=path;C<TextBlock>("MediaDetails").Text=string.Format("{0} × {1}  ·  {2:0.##} fps  ·  {3}  ·  {4}  ·  {5}",Media.Width,Media.Height,Media.Fps,Media.PixelFormat,Media.Codec,Media.Subtitles?"含字幕轨":"无字幕轨");C<TextBox>("OutputPath").Text=DefaultOutput(path);suppressSeek=true;C<Slider>("Timeline").Maximum=Media.LastPreviewTime;C<Slider>("Timeline").Value=0;suppressSeek=false;DrawBoxes();UpdateTime();await Extract();Status("视频已就绪 · "+(Media.Subtitles?"自动模式将无损移除字幕轨":"请框选画面字幕"));Log("已导入："+path+" · 时长 "+FormatTime(Media.Duration)+" · "+Media.Fps.ToString("0.###")+" fps");if(Media.Hdr)Log("检测到 HDR：建议选择快速修复并保留源位深。");}catch(OperationCanceledException){}catch(Exception ex){if(version==mediaVersion)Error(ex);}finally{if(version==mediaVersion){loading=false;UpdateButtons();}}}
  public static string DefaultOutput(string src){string dir=Path.GetDirectoryName(src),stem=Path.GetFileNameWithoutExtension(src)+".clean",ext=Path.GetExtension(src).ToLowerInvariant()==".mkv"?".mkv":".mp4";string p=Path.Combine(dir,stem+ext);int n=2;while(File.Exists(p))p=Path.Combine(dir,stem+" ("+(n++)+")"+ext);return p;}
  void CancelFrame(){if(frameToken!=null){frameToken.Cancel();frameToken=null;}}
  public async Task Extract(){if(Media==null||Busy||cleaningCache||Closing)return;CancelFrame();var owner=new CancellationTokenSource();frameToken=owner;var token=owner.Token;int version=mediaVersion;string file=null;try{file=await VideoEngine.Frame(Media,C<Slider>("Timeline").Value,token);var bitmap=await Task.Run(()=>LoadBitmap(file,1600));if(Closing||token.IsCancellationRequested||version!=mediaVersion)return;C<Image>("PreviewImage").Source=bitmap;C<StackPanel>("EmptyHint").Visibility=Visibility.Collapsed;DrawBoxes();}catch(OperationCanceledException){}catch(Exception ex){if(!token.IsCancellationRequested)Log("抽帧失败："+ex.Message);}finally{if(file!=null)VideoEngine.TryDelete(file);if(frameToken==owner)frameToken=null;owner.Dispose();if(!Closing)UpdateButtons();}}

  Rect ImageRect(){if(Media==null)return Rect.Empty;var host=C<Grid>("PreviewHost");double scale=Math.Min(host.ActualWidth/Media.Width,host.ActualHeight/Media.Height);return new Rect((host.ActualWidth-Media.Width*scale)/2,(host.ActualHeight-Media.Height*scale)/2,Media.Width*scale,Media.Height*scale);}
  Point ClampPoint(Point p){Rect r=ImageRect();return new Point(Math.Max(r.Left,Math.Min(r.Right,p.X)),Math.Max(r.Top,Math.Min(r.Bottom,p.Y)));}
  Point ToVideo(Point p){Rect r=ImageRect();return new Point(Math.Round((p.X-r.X)/r.Width*Media.Width),Math.Round((p.Y-r.Y)/r.Height*Media.Height));}
  public void DrawBoxes(){if(drawing)return;var canvas=C<Canvas>("SelectionCanvas");canvas.Children.Clear();if(Media==null)return;Rect r=ImageRect();if(r.IsEmpty||r.Width<=0)return;for(int i=0;i<Boxes.Count;i++){var b=Boxes[i];double scale=r.Width/Media.Width;var rect=new System.Windows.Shapes.Rectangle{Width=b.W*scale,Height=b.H*scale,Stroke=(Brush)Window.Resources["Accent"],StrokeThickness=1.5,Fill=new SolidColorBrush(((SolidColorBrush)Window.Resources["Accent"]).Color){Opacity=.12},IsHitTestVisible=false};Canvas.SetLeft(rect,r.X+b.X*scale);Canvas.SetTop(rect,r.Y+b.Y*scale);canvas.Children.Add(rect);var label=new Border{Background=(Brush)Window.Resources["PrimaryGradient"],CornerRadius=new CornerRadius(3),Padding=new Thickness(5,1,5,1),Child=new TextBlock{Text=(i+1).ToString(),FontSize=10,Foreground=Brushes.Black},IsHitTestVisible=false};Canvas.SetLeft(label,r.X+b.X*scale);Canvas.SetTop(label,Math.Max(0,r.Y+b.Y*scale-20));canvas.Children.Add(label);}C<TextBlock>("SelectionText").Text=Boxes.Count==0?"拖动框选字幕 · 可连续添加多个区域":"已选 "+Boxes.Count+" 个区域 · "+string.Join("  /  ",Boxes.Select(b=>b.W+"×"+b.H));}
  void Undo(){if(!Busy&&Boxes.Count>0){Boxes.RemoveAt(Boxes.Count-1);DrawBoxes();}}
  public Options GetOptions(){return new Options{Mode=Settings.Mode,Engine=Settings.Engine,Crf=new[]{16,20,24}[Settings.Quality],Preset=new[]{"veryfast","medium","slow"}[Settings.Speed],Feather=Settings.Feather,KeepDepth=Settings.KeepDepth,Gpu=Settings.Gpu,GpuEncode=Settings.GpuEncode};}
  void Report(double value,string text){lock(progressGate){progressValue=value;progressMessage=text;}}
  public async Task Run(int kind){if(Busy||loading||cleaningCache||Media==null)return;Options options=GetOptions();var boxes=Boxes.Select(b=>new Region(b.X,b.Y,b.W,b.H)).ToList();string result=null,original=null,processed=null;bool temporary=kind!=0;
   try{
    if(options.Mode==1&&!Media.Subtitles){C<Button>("SwitchBurnButton").Visibility=Visibility.Visible;C<ScrollViewer>("ProcessingPanel").ScrollToTop();Status("此视频没有字幕轨 · 点击右侧切换硬字幕，再框选文字");return;}VideoEngine.Validate(Media,options,boxes);if(kind==1&&VideoEngine.IsSoft(Media,options)){C<Image>("BeforeImage").Source=C<Image>("PreviewImage").Source;C<Image>("AfterImage").Source=C<Image>("PreviewImage").Source;C<Border>("CompareOverlay").Visibility=Visibility.Visible;Motion.Reveal(C<Border>("CompareOverlay"));Log("软字幕对比：音视频画面保持原样，仅移除 "+Media.SubtitleCount+" 条可开关的字幕轨。");Status("软字幕无损处理 · 画面本身保持不变");return;}
    result=kind==0?C<TextBox>("OutputPath").Text:Path.Combine(Paths.Cache,(kind==1?"compare-":"clip-")+Guid.NewGuid().ToString("N")+".mkv");if(string.IsNullOrWhiteSpace(result))throw new InvalidOperationException("请先设置输出文件路径。");
    if(temporary)CacheStore.Begin(result);Busy=true;CancelFrame();seekTimer.Stop();JobToken=new CancellationTokenSource();var token=JobToken.Token;jobWatch=Stopwatch.StartNew();Report(0,"正在准备");UpdateButtons();C<ProgressBar>("JobProgress").Value=0;progressTimer.Start();Log(kind==0?"开始处理："+result:kind==1?"正在生成当前画面的效果对比…":"正在生成当前位置起 5 秒的预览片段…");
    if(!VideoEngine.IsSoft(Media,options)&&VideoEngine.IsAi(options.Engine)&&Media.VariableFps)Log("AI 模式会按平均帧率输出恒定帧率视频，可能改变可变帧率素材的时间节奏。");
    double start=kind==0?0:C<Slider>("Timeline").Value,duration=kind==1?Math.Max(.15,1/Media.Fps):kind==2?5:0;
    await VideoEngine.Process(Media,options,boxes,result,token,Report,start,duration);
    if(kind==1){original=await VideoEngine.Frame(Media,start,token);var info=await VideoEngine.Probe(result,token);processed=await VideoEngine.Frame(info,0,token);var before=await Task.Run(()=>LoadBitmap(original,1600));var after=await Task.Run(()=>LoadBitmap(processed,1600));if(!Closing){C<Image>("BeforeImage").Source=before;C<Image>("AfterImage").Source=after;C<Border>("CompareOverlay").Visibility=Visibility.Visible;Motion.Reveal(C<Border>("CompareOverlay"));}}
    else if(kind==2){PlayPreview(result);temporary=false;}
    else{LastOutput=result;Log("输出校验通过："+result);}
    C<ProgressBar>("JobProgress").Value=100;Status((kind==0?"处理完成":kind==1?"对比已生成":"预览片段已生成")+" · 用时 "+jobWatch.Elapsed.TotalSeconds.ToString("0.0")+" 秒");
   }catch(OperationCanceledException){Status("已取消 · 原视频保持完整");Log("已取消任务，后台处理进程已回收。");}catch(Exception ex){Error(ex);}finally{progressTimer.Stop();C<ProgressBar>("JobProgress").IsIndeterminate=false;Busy=false;if(JobToken!=null){JobToken.Dispose();JobToken=null;}UpdateButtons();if(temporary&&result!=null)VideoEngine.TryDelete(result);if(original!=null)VideoEngine.TryDelete(original);if(processed!=null)VideoEngine.TryDelete(processed);}
  }
  void UpdateButtons(){bool idle=!Busy&&!loading&&!cleaningCache;foreach(string n in new[]{"ImportButton","OutputBrowseButton","UndoButton","ClearButton","BackButton","ForwardButton"})C<Button>(n).IsEnabled=idle;foreach(string n in new[]{"RunButton","CompareButton","ClipButton"})C<Button>(n).IsEnabled=idle&&Media!=null;C<Button>("CancelButton").IsEnabled=Busy;C<Slider>("Timeline").IsEnabled=idle;C<ScrollViewer>("ProcessingPanel").IsEnabled=!Busy&&!cleaningCache;C<TextBox>("OutputPath").IsReadOnly=Busy||cleaningCache;C<Button>("CleanCacheButton").IsEnabled=idle&&frameToken==null;C<Button>("RefreshCacheButton").IsEnabled=!cleaningCache;}
  public void Status(string text){if(!Closing)C<TextBlock>("StatusText").Text=text;}
  public void Log(string text){if(Closing)return;var box=C<TextBox>("LogBox");if(box.Text.Length>60000)box.Text=box.Text.Substring(30000);box.AppendText(DateTime.Now.ToString("HH:mm:ss")+"  "+text+Environment.NewLine);box.ScrollToEnd();CacheStore.AppendLog("studio.log",DateTime.Now.ToString("s")+" "+text+Environment.NewLine);}
  public void Error(Exception ex){Status("未完成 · "+ex.Message.Split('\n')[0]);Log(ex.Message);C<Expander>("LogExpander").IsExpanded=true;}
  async void OnClosing(object sender,CancelEventArgs e){if(cleaningCache){e.Cancel=true;while(cleaningCache)await Task.Delay(80);Window.Close();return;}if(Busy){e.Cancel=true;var answer=MessageBox.Show(Window,"正在处理视频。取消任务并退出？","栗子去字幕",MessageBoxButton.YesNo,MessageBoxImage.Question);if(answer!=MessageBoxResult.Yes)return;JobToken.Cancel();while(Busy)await Task.Delay(80);Window.Close();return;}Save();}
  public void Snapshot(string file){Window.UpdateLayout();var root=C<Grid>("Root");var bmp=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);bmp.Render(root);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var fs=File.Create(file))enc.Save(fs);}
 }
 static class Program {
  [STAThread] static void Main(string[] args){
   try{
    for(int i=0;i<args.Length-1;i++){if(args[i]=="--assets")Paths.Assets=Path.GetFullPath(args[++i]);else if(args[i]=="--data")Paths.Data=Path.GetFullPath(args[++i]);}
    Paths.Init();
    if(args.Contains("--upgrade-test")){UpgradeTests.Run().GetAwaiter().GetResult();return;}
    if(args.Contains("--self-test")){Tests.Run().GetAwaiter().GetResult();return;}
    using(var instance=new SingleInstance(Paths.Data)){if(!instance.IsPrimary){instance.ActivateExisting();return;}
    var app=new Application();app.DispatcherUnhandledException+=(s,e)=>{CacheStore.AppendLog("crash.log",e.Exception+Environment.NewLine);MessageBox.Show(e.Exception.Message,"栗子去字幕");e.Handled=true;};
    var studio=new Studio();app.MainWindow=studio.Window;
    if(args.Contains("--duration-test"))studio.Window.Loaded+=async(s,e)=>await DurationTests.Run(studio);
    else if(args.Contains("--cache-test"))studio.Window.Loaded+=async(s,e)=>await CacheTests.Run(studio);
    else if(args.Contains("--fix-test"))studio.Window.Loaded+=async(s,e)=>await FixTests.Run(studio);
    else if(args.Contains("--ui-test"))studio.Window.Loaded+=async(s,e)=>await Tests.Ui(studio);
    else if(args.Length>0&&!args[0].StartsWith("--"))studio.Window.Loaded+=async(s,e)=>await studio.Load(args[0]);
    instance.Bind(studio.Window);app.Run(studio.Window);
    }
   }catch(Exception ex){CacheStore.AppendLog("crash.log",ex.ToString()+Environment.NewLine);if(args.Contains("--duration-test")||args.Contains("--cache-test")||args.Contains("--self-test")||args.Contains("--ui-test")||args.Contains("--fix-test")||args.Contains("--upgrade-test")){Environment.ExitCode=1;return;}MessageBox.Show(ex.Message,"栗子去字幕 · 启动失败");}
  }
 }
}
