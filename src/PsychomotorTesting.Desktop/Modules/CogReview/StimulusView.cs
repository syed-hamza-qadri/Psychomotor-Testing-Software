using System.Windows;
using System.Windows.Media;
namespace CogReview;
public sealed class StimulusView : FrameworkElement
{
    private static readonly Brush BorderInk=new SolidColorBrush(Color.FromRgb(145,177,190));
    private static readonly Brush HighlightFill=new SolidColorBrush(Color.FromRgb(26,53,84));
    private static readonly Brush HighlightBorder=new SolidColorBrush(Color.FromRgb(112,193,231));
    public Trial? Item {get;set;}
    public int Highlight {get;set;}=-1;
    public void Refresh()=>InvalidateVisual();
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        dc.DrawRectangle(Brushes.Black,null,new Rect(RenderSize));
        if(Item is not Trial item)return;
        double size=Math.Min(ActualWidth*.67/4,ActualHeight*.62/2);
        if(size<=0)return;
        double x=(ActualWidth-4*size)/2,y=(ActualHeight-2*size)/2;
        var outline=new Pen(BorderInk,Math.Max(1,size*.009));
        var white=new Pen(Brushes.White,Math.Max(1.3,size*.012)){StartLineCap=PenLineCap.Flat,EndLineCap=PenLineCap.Flat,LineJoin=PenLineJoin.Miter};
        Rect upper(int i)=>new(x+i*size,y,size,size);
        Rect bottom=new(x+1.5*size,y+size,size,size);
        if(Highlight>=0&&Highlight<4)
        {
            dc.DrawRectangle(HighlightFill,null,upper(Highlight));dc.DrawRectangle(HighlightFill,null,bottom);
        }
        // Shared adjoining borders; lower box joins precisely at the top row.
        dc.DrawRectangle(null,outline,new Rect(x,y,4*size,size));
        for(int i=1;i<4;i++)dc.DrawLine(outline,new(x+i*size,y),new(x+i*size,y+size));
        dc.DrawLine(outline,new(bottom.Left,bottom.Top),new(bottom.Left,bottom.Bottom));
        dc.DrawLine(outline,new(bottom.Left,bottom.Bottom),new(bottom.Right,bottom.Bottom));
        dc.DrawLine(outline,new(bottom.Right,bottom.Bottom),new(bottom.Right,bottom.Top));
        if(Highlight>=0&&Highlight<4)
        {
            var active=new Pen(HighlightBorder,Math.Max(2,size*.017));
            dc.DrawRectangle(null,active,upper(Highlight));dc.DrawRectangle(null,active,bottom);
        }
        void FigureAt(Figure fig,Rect cell)
        {
            double margin=size*.24,step=(size-2*margin)/2;
            for(int i=1;i<fig.Nodes.Length;i++)
            {
                int a=fig.Nodes[i-1],b=fig.Nodes[i];
                dc.DrawLine(white,new(cell.X+margin+(a%3)*step,cell.Y+margin+(a/3)*step),new(cell.X+margin+(b%3)*step,cell.Y+margin+(b/3)*step));
            }
        }
        for(int i=0;i<4;i++)FigureAt(item.Upper[i],upper(i));
        FigureAt(item.Lower,bottom);
    }
}
