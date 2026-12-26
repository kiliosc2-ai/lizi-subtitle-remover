using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ZimuStudio {
 public partial class Studio {
  static readonly string[][] Palettes={
   new[]{"星河紫蓝","#B6A1FF","#82C4FF"},new[]{"薄荷青柠","#75E3BF","#D2EE92"},
   new[]{"落日橙粉","#FFBE83","#F3A0C2"},new[]{"玫瑰流光","#F3A2C9","#D0ABF9"},
   new[]{"冰川蓝","#82C4FF","#9CE9E2"},new[]{"极光","#B6B0FF","#77E5CE"},
   new[]{"蜜桃奶油","#FFC0AD","#FFE39D"},new[]{"海盐蓝莓","#A1D9FF","#C5ADFF"},
   new[]{"森林晨光","#92D5AF","#E0DD96"},new[]{"樱花晴空","#F8B5D1","#A7D7FF"},
   new[]{"琥珀金","#EFC58E","#F2A398"},new[]{"银雾","#C0CBE1","#DDE5F1"}
  };
  readonly List<Button> paletteButtons=new List<Button>();
  static Color ParseColor(string hex){return (Color)ColorConverter.ConvertFromString(hex);}
  static Color Mix(Color a,Color b,double amount){return Color.FromRgb((byte)(a.R+(b.R-a.R)*amount),(byte)(a.G+(b.G-a.G)*amount),(byte)(a.B+(b.B-a.B)*amount));}
  public void BuildPalettes(){
   var panel=C<System.Windows.Controls.Primitives.UniformGrid>("PaletteGrid");
   for(int i=0;i<Palettes.Length;i++){
    int choice=i;var colors=Palettes[i];var gradient=new LinearGradientBrush(ParseColor(colors[1]),ParseColor(colors[2]),30);
    var button=new Button{Content=colors[0],Background=gradient,Foreground=new SolidColorBrush(ParseColor("#182337")),FontSize=10,Padding=new Thickness(2),Height=43,Margin=new Thickness(2),ToolTip=colors[0]+" · 点击切换渐变配色"};
    button.Click+=(s,e)=>SelectPalette(choice);paletteButtons.Add(button);panel.Children.Add(button);
   }
   C<Slider>("GradientSlider").Value=Settings.GradientStrength;
   C<Slider>("GradientSlider").ValueChanged+=(s,e)=>{Settings.GradientStrength=C<Slider>("GradientSlider").Value;ApplyPalette(false);if(initialized){saveTimer.Stop();saveTimer.Start();}};
  }
  public void SelectPalette(int choice){Settings.ColorTheme=Math.Max(0,Math.Min(Palettes.Length-1,choice));ApplyPalette(true);DrawBoxes();Save();}
  void SetPaletteBrush(string key,Color color,bool animate){
   var previous=Window.Resources[key] as SolidColorBrush;var brush=new SolidColorBrush(color);
   if(animate&&initialized&&Settings.Animation&&previous!=null)brush.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(previous.Color,color,TimeSpan.FromMilliseconds(300)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
   Window.Resources[key]=brush;
  }
  void SetGradient(string key,Color first,Color second,bool animate){
   var previous=Window.Resources[key] as LinearGradientBrush;var brush=new LinearGradientBrush(first,second,35);
   if(animate&&initialized&&Settings.Animation&&previous!=null&&previous.GradientStops.Count==2)for(int i=0;i<2;i++)brush.GradientStops[i].BeginAnimation(GradientStop.ColorProperty,new ColorAnimation(previous.GradientStops[i].Color,brush.GradientStops[i].Color,TimeSpan.FromMilliseconds(350)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
   Window.Resources[key]=brush;
  }
  public void ApplyPalette(bool animate){
   bool dark=IsDark();var colors=Palettes[Settings.ColorTheme];Color first=ParseColor(colors[1]),second=ParseColor(colors[2]),background=ParseColor(dark?"#101119":"#F1F2F8");
   Color accent=dark?first:Mix(ParseColor("#101827"),first,.52);
   SetPaletteBrush("Accent",accent,animate);SetPaletteBrush("AccentSoft",Mix(ParseColor(dark?"#1B1D29":"#FFFFFF"),first,dark?.18:.22),animate);
   SetGradient("PrimaryGradient",first,second,animate);
   double strength=Settings.GradientStrength/100*(dark?.55:.70);
   SetGradient("ThemeGradient",Mix(background,first,strength),Mix(background,second,strength),animate);
   C<TextBlock>("PaletteName").Text=colors[0]+" · "+(dark?"深色":"浅色");
   for(int i=0;i<paletteButtons.Count;i++){paletteButtons[i].BorderBrush=i==Settings.ColorTheme?new SolidColorBrush(ParseColor(dark?"#FFFFFF":"#303345")):Brushes.Transparent;paletteButtons[i].BorderThickness=new Thickness(i==Settings.ColorTheme?2:0);}
  }
 }
}
