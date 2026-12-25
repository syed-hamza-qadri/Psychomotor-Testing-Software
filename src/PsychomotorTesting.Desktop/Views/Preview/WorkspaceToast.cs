using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using static PsychomotorTesting.Desktop.Views.Preview.PreviewUi;
namespace PsychomotorTesting.Desktop.Views.Preview;
internal enum ToastKind { Info, Success, Error }
public partial class WorkspaceWindow
{
    private const int MaxToasts=4;
    private sealed class ToastHandle
    {
        private readonly Action _close;
        internal ToastHandle(Action close){_close=close;}
        internal void Close()=>_close();
    }
    private static readonly ToastHandle NoToast=new(()=>{});
    protected override void OnInitialized(EventArgs e)
    {
        base.OnInitialized(e);
        if(Content is UIElement hidden)Motion.HideUntilLoaded(hidden);
        Loaded+=(_,_)=>{if(Content is UIElement root)Motion.FadeIn(root,240);};
    }
    private void Toast(string message,ToastKind kind=ToastKind.Info)=>ShowToast(message,kind,false);
    private ToastHandle BusyToast(string message)=>ShowToast(message,ToastKind.Info,true);
    private static ToastKind KindOf(string message)
    {
        var m=message.ToLowerInvariant();
        if(m.Contains("fail")||m.Contains("could not")||m.Contains("unavailable")||m.Contains("error")||m.Contains("not ready"))return ToastKind.Error;
        if(m.Contains("saved")||m.Contains("created")||m.Contains("completed")||m.Contains("removed"))return ToastKind.Success;
        return ToastKind.Info;
    }
    private ToastHandle ShowToast(string message,ToastKind kind,bool busy)
    {
        if(_ending||ToastHost is null)return NoToast;
        foreach(var old in ToastHost.Children.OfType<Border>().Where(b=>(b.Tag as string)==message).ToArray())ToastHost.Children.Remove(old);
        while(ToastHost.Children.Count>=MaxToasts)ToastHost.Children.RemoveAt(0);
        var tone=kind switch{ToastKind.Success=>B("#14633F"),ToastKind.Error=>B("#9B1226"),_=>B("#5A2A35")};
        var tint=kind switch{ToastKind.Success=>B("#E1F3EA"),ToastKind.Error=>B("#FCEDED"),_=>B("#F3E9EC")};
        FrameworkElement glyph;
        if(busy)glyph=Motion.Spinner(18,tone);
        else
        {
            var path=kind switch{ToastKind.Success=>"M5,12.5 L10,17 L19,7.5",ToastKind.Error=>"M7,7 L17,17 M17,7 L7,17",_=>"M12,7.2 L12,7.3 M12,11 L12,17"};
            glyph=new System.Windows.Shapes.Path{Data=Geometry.Parse(path),Stroke=tone,StrokeThickness=2.2,Width=16,Height=16,Stretch=Stretch.Uniform,
                StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round};
        }
        var badge=new Border{Width=30,Height=30,CornerRadius=new CornerRadius(15),Background=tint,Child=glyph,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,0,12,0)};
        glyph.HorizontalAlignment=HorizontalAlignment.Center;glyph.VerticalAlignment=VerticalAlignment.Center;
        var text=Text(message,13,false,Ink);text.TextWrapping=TextWrapping.Wrap;text.MaxWidth=320;text.VerticalAlignment=VerticalAlignment.Center;
        var row=new StackPanel{Orientation=Orientation.Horizontal};row.Children.Add(badge);row.Children.Add(text);
        var move=new TranslateTransform();
        var card=new Border{Tag=message,Child=row,Background=White,BorderBrush=PreviewUi.BorderBrush,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(14),
            Padding=new Thickness(12,10,18,10),Margin=new Thickness(0,8,0,0),MinWidth=250,HorizontalAlignment=HorizontalAlignment.Right,
            RenderTransform=move,Cursor=busy?System.Windows.Input.Cursors.Arrow:System.Windows.Input.Cursors.Hand,
            Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Color.FromRgb(60,20,25),BlurRadius=20,ShadowDepth=4,Direction=270,Opacity=.16}};
        System.Windows.Automation.AutomationProperties.SetLiveSetting(card,System.Windows.Automation.AutomationLiveSetting.Polite);
        System.Windows.Automation.AutomationProperties.SetName(card,message);
        ToastHost.Children.Add(card);
        Motion.SlideIn(card,move,34);
        var closed=false;DispatcherTimer? timer=null;
        void Close()
        {
            if(closed)return;closed=true;timer?.Stop();
            Motion.SlideOut(card,move,34,()=>ToastHost.Children.Remove(card));
        }
        if(!busy)
        {
            timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(kind==ToastKind.Error?7:4)};
            timer.Tick+=(_,_)=>Close();timer.Start();
            card.MouseLeftButtonUp+=(_,_)=>Close();
        }
        return new ToastHandle(Close);
    }
}
