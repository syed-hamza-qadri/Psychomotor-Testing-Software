using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace PsychomotorTesting.Desktop.Views.Preview;

internal static class WorkspaceScrolling
{
    internal static void Attach(ScrollViewer page)
    {
        page.AddHandler(UIElement.PreviewMouseWheelEvent,new MouseWheelEventHandler((_,e)=>
        {
            // Let a genuinely scrollable nested grid/text area consume the wheel
            // only while it has room in that direction. Otherwise move the page.
            if(e.Delta==0)return;
            ScrollViewer? inner=null;
            for(var node=e.OriginalSource as DependencyObject;node!=null&&node!=page;node=Parent(node))
            {
                if(node is ComboBox combo&&combo.IsDropDownOpen)return;
                if(node is ScrollViewer sv&&CanMove(sv,e.Delta)&&inner==null)inner=sv;
            }
            if(inner!=null)
            {
                if(inner.CanContentScroll)
                {
                    for(int i=0;i<Math.Max(1,Math.Abs(e.Delta)/120)*3;i++)
                        if(e.Delta>0)inner.LineUp();else inner.LineDown();
                }
                else inner.ScrollToVerticalOffset(inner.VerticalOffset-e.Delta/120d*96);
            }
            else page.ScrollToVerticalOffset(page.VerticalOffset-e.Delta/120d*96);
            e.Handled=true;
        }),true);
    }
    private static bool CanMove(ScrollViewer s,int delta)=>s.ScrollableHeight>0.01&&
        (delta>0?s.VerticalOffset>0.01:s.VerticalOffset<s.ScrollableHeight-0.01);
    private static DependencyObject? Parent(DependencyObject d)=>d is Visual or Visual3D?
        VisualTreeHelper.GetParent(d):d is FrameworkContentElement f?f.Parent:null;
}
