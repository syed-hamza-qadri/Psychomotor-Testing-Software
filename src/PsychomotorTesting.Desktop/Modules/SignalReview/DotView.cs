using System.Windows;
using System.Windows.Media;
namespace SignalReview;
public sealed class DotView : FrameworkElement
{
    public Frame? Frame {get;set;}
    public bool Practice {get;set;}
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);dc.DrawRectangle(Brushes.Black,null,new Rect(RenderSize));
        if(Frame is not { } f)return;
        double step=Math.Min(ActualWidth*.86/(Plan.Cols-1),ActualHeight*.85/(Plan.Rows-1));
        if(step<=0)return;
        double x=(ActualWidth-step*(Plan.Cols-1))/2,y=(ActualHeight-step*(Plan.Rows-1))/2;
        Point At(Cell c)=>new(x+c.X*step,y+c.Y*step);
        if(Practice&&f.Target is Square s)
        {
            var a=At(s.A);var d=At(s.D);
            var rect=new Rect(a,d);rect.Inflate(step*.16,step*.16);
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(19,38,65)),new Pen(new SolidColorBrush(Color.FromRgb(94,157,227)),1.7),rect,2,2);
        }
        // All signals use the same small diameter. No extra cue in scored mode.
        double radius=Math.Clamp(step*.052,2.3,3.2);
        foreach(var v in f.Dots)dc.DrawEllipse(Brushes.White,null,At(v),radius,radius);
    }
}
