using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using PsychomotorTesting.Desktop.Views.Preview;
namespace PsychomotorTesting.Desktop.Modules;

// Operator controls exist only in practice, never on scored stimulus screens.
internal static class ModuleFlow
{
    private sealed class State { public bool Skipped; public string? Reason; public Action? PauseConnection,ResumeConnection; }
    private static readonly ConditionalWeakTable<Window,State> States=new();
    internal static bool Skipped(Window w)=>States.GetValue(w,_=>new State()).Skipped;
    internal static string? Reason(Window w)=>States.GetValue(w,_=>new State()).Reason;
    internal static void MarkSkip(Window w)=>States.GetValue(w,_=>new State()).Skipped=true;
    internal static void MarkEnd(Window w,string reason)=>States.GetValue(w,_=>new State()).Reason=reason;
    internal static void SetConnectionPause(Window w,Action action)=>States.GetValue(w,_=>new State()).PauseConnection=action;
    internal static void PauseForConnection(Window w)=>States.GetValue(w,_=>new State()).PauseConnection?.Invoke();
    internal static void SetConnectionResume(Window w,Action action)=>States.GetValue(w,_=>new State()).ResumeConnection=action;
    internal static void ResumeAfterConnection(Window w)
    {
        var state=States.GetValue(w,_=>new State());var resume=state.ResumeConnection;state.ResumeConnection=null;resume?.Invoke();
    }
    internal static bool ConfirmPracticeExit(Window w)=>ThemedDialog.Confirm(w,"Return to instructions?",
        "This practice attempt will stop. You can start practice again.","Return to instructions");
    internal static bool ConfirmEnd(Window w)
    {
        var d=new AssessmentReviewDialog(w,"End assessment?","Completed results are retained. A full assessment ended for a break, illness or technical issue can be resumed within 24 hours. Any other reason marks it incomplete.",reasonRequired:true);
        if(d.ShowDialog()!=true)return false;
        States.GetValue(w,_=>new State()).Reason=d.Reason;return true;
    }
    // A forced suspend is not blocked by a keep-awake request. Pause on native
    // suspend/resume messages even if the window has not lost keyboard focus.
    internal static void WatchPower(Window window,Action<string> pause)
    {
        HwndSource? source=null;
        IntPtr Hook(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam,ref bool handled)
        {
            const int PowerBroadcast=0x0218;
            if(message==PowerBroadcast&&(wParam.ToInt64() is 4 or 7 or 18))
                pause("Windows sleep or wake interrupted the test.");
            return IntPtr.Zero;
        }
        window.SourceInitialized+=(_,_)=>{
            source=HwndSource.FromHwnd(new WindowInteropHelper(window).Handle);
            source?.AddHook(Hook);
        };
        window.Closed+=(_,_)=>{if(source is not null&&!source.IsDisposed)source.RemoveHook(Hook);source=null;};
    }
    internal static Button SkipButton(Action skip)
    {
        // Secondary (outline) button, same look as the other buttons on the page, so it does not compete with the main action.
        var b=new Button{Content="Skip practice — Start assessment",FontFamily=PreviewUi.UiFont,FontSize=15,
            FontWeight=FontWeights.SemiBold,Foreground=PreviewUi.Ink,Background=Brushes.White,BorderBrush=PreviewUi.B("#DCCFCD"),BorderThickness=new Thickness(1),
            Padding=new Thickness(18,10,18,10),HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Top,
            Margin=new Thickness(0,6,0,6),Focusable=false,Cursor=System.Windows.Input.Cursors.Hand};
        var template=new ControlTemplate(typeof(Button));var border=new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));
        border.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        border.SetBinding(Border.BorderBrushProperty,new System.Windows.Data.Binding("BorderBrush"){RelativeSource=new(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        border.SetBinding(Border.BorderThicknessProperty,new System.Windows.Data.Binding("BorderThickness"){RelativeSource=new(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        var cp=new FrameworkElementFactory(typeof(ContentPresenter));cp.SetBinding(ContentPresenter.MarginProperty,new System.Windows.Data.Binding("Padding"){RelativeSource=new(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        cp.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);cp.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        border.AppendChild(cp);template.VisualTree=border;
        var hover=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};hover.Setters.Add(new Setter(UIElement.OpacityProperty,.8));template.Triggers.Add(hover);
        b.Template=template;b.Click+=(_,_)=>skip();return b;
    }
    internal static void AddSkip(Grid root,Action skip)
    {
        var button=SkipButton(skip);button.Margin=new Thickness(5);button.VerticalAlignment=VerticalAlignment.Center;button.HorizontalAlignment=HorizontalAlignment.Right;button.Width=250;button.FontSize=13;button.Padding=new Thickness(10,7,10,7);Panel.SetZIndex(button,100);Grid.SetRow(button,Math.Max(0,root.RowDefinitions.Count-1));root.Children.Add(button);
    }
    internal static void AddSkip(Canvas root,Action skip)
    {
        var button=SkipButton(skip);button.Margin=new Thickness(0);button.Width=250;button.FontSize=13;button.Padding=new Thickness(10,7,10,7);Canvas.SetLeft(button,680);Canvas.SetTop(button,63);Panel.SetZIndex(button,100);root.Children.Add(button);
    }
}
