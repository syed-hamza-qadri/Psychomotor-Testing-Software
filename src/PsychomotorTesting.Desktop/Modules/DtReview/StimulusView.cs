using System.Windows;
using System.Windows.Media;
namespace DtReview;

internal sealed class StimulusView:FrameworkElement
{
    private static readonly Brush Off=new SolidColorBrush(Color.FromRgb(10,10,10));
    private static readonly Pen Outline=new(new SolidColorBrush(Color.FromRgb(58,58,58)),1.8);
    private static readonly Brush[] Lights=[Brushes.Red,new SolidColorBrush(Color.FromRgb(0,202,72)),new SolidColorBrush(Color.FromRgb(22,117,255)),new SolidColorBrush(Color.FromRgb(255,229,0)),Brushes.White];
    public Trial? Current{get;set;}
    public bool ShowColours{get;set;}=true;
    public bool ShowPedals{get;set;}=true;
    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Black,null,new Rect(RenderSize));
        double k=Math.Min(RenderSize.Width/960,RenderSize.Height/540);
        if(k<=0)return;
        dc.PushTransform(new TranslateTransform((RenderSize.Width-960*k)/2,(RenderSize.Height-540*k)/2));
        dc.PushTransform(new ScaleTransform(k,k));
        if(ShowColours)
        {
            for(int row=0;row<2;row++)for(int col=0;col<5;col++)
            {
                bool active=Current?.Target==Plan.Colours[col]&&Current.Row==row;
                dc.DrawEllipse(active?Lights[col]:Off,active?null:Outline,new Point(205+col*137,165+row*132),46,46);
            }
        }
        if(ShowPedals)
        {
            for(int i=0;i<2;i++)
            {
                bool active=Current?.Target==Plan.Pedals[i];double x=i==0?215:745;
                dc.DrawRectangle(active?Brushes.White:Off,active?null:Outline,new Rect(x-26,371,52,69));
            }
        }
        dc.Pop();dc.Pop();
    }
}
