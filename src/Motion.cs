using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Input;

namespace ZimuStudio {
 public static class Motion {
  public static bool Enabled=true;
  static readonly DependencyProperty ScrollOffsetProperty=DependencyProperty.RegisterAttached("ScrollOffset",typeof(double),typeof(Motion),new PropertyMetadata(0.0,(d,e)=>((ScrollViewer)d).ScrollToVerticalOffset((double)e.NewValue)));
  public static void SmoothScroll(ScrollViewer viewer){
   double target=0;bool moving=false;
   Action stop=()=>{double current=viewer.VerticalOffset;viewer.BeginAnimation(ScrollOffsetProperty,null);viewer.SetValue(ScrollOffsetProperty,current);target=current;moving=false;};
   viewer.PreviewMouseDown+=(s,e)=>stop();
   viewer.PreviewMouseWheel+=(s,e)=>{
    if(!Enabled||viewer.ScrollableHeight<=0)return;
    var source=e.OriginalSource as DependencyObject;
    while(source!=null&&source!=viewer){if(source is ComboBox)return;source=source is Visual?VisualTreeHelper.GetParent(source):null;}
    double current=viewer.VerticalOffset;
    target=Math.Max(0,Math.Min(viewer.ScrollableHeight,(moving?target:current)-e.Delta*.7));
    viewer.BeginAnimation(ScrollOffsetProperty,null);viewer.SetValue(ScrollOffsetProperty,current);moving=true;
    var animation=new DoubleAnimation(current,target,TimeSpan.FromMilliseconds(220)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
    animation.Completed+=(a,b)=>{moving=false;};viewer.BeginAnimation(ScrollOffsetProperty,animation,HandoffBehavior.SnapshotAndReplace);e.Handled=true;
   };
  }
  public static void Number(Animatable target,DependencyProperty property,double value,int ms){
   if(!Enabled){target.BeginAnimation(property,null);target.SetValue(property,value);return;}
   var animation=new DoubleAnimation(value,TimeSpan.FromMilliseconds(ms)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
   target.BeginAnimation(property,animation,HandoffBehavior.SnapshotAndReplace);
  }
  public static void Fade(UIElement element,double from,double to,int ms){
   element.BeginAnimation(UIElement.OpacityProperty,null);element.Opacity=to;
   if(!Enabled)return;
   element.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(ms)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
  }
  public static void Reveal(FrameworkElement element){
   var translate=new TranslateTransform();element.RenderTransform=translate;
   if(!Enabled){element.Opacity=1;return;}
   Fade(element,.35,1,230);translate.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(9,0,TimeSpan.FromMilliseconds(260)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
  }
  public static void Attach(DependencyObject parent){
   for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
    var child=VisualTreeHelper.GetChild(parent,i);var button=child as Button;
    if(button!=null&&button.Tag as string!="motion"){
     button.Tag="motion";button.RenderTransformOrigin=new Point(.5,.5);var scale=new ScaleTransform(1,1);button.RenderTransform=scale;
     button.MouseEnter+=(s,e)=>{Number(scale,ScaleTransform.ScaleXProperty,1.025,170);Number(scale,ScaleTransform.ScaleYProperty,1.025,170);};
     button.MouseLeave+=(s,e)=>{Number(scale,ScaleTransform.ScaleXProperty,1,220);Number(scale,ScaleTransform.ScaleYProperty,1,220);};
     button.PreviewMouseLeftButtonDown+=(s,e)=>{Number(scale,ScaleTransform.ScaleXProperty,.97,90);Number(scale,ScaleTransform.ScaleYProperty,.97,90);};
     button.PreviewMouseLeftButtonUp+=(s,e)=>{Number(scale,ScaleTransform.ScaleXProperty,button.IsMouseOver?1.025:1,180);Number(scale,ScaleTransform.ScaleYProperty,button.IsMouseOver?1.025:1,180);};
    }
    Attach(child);
   }
  }
 }
}
