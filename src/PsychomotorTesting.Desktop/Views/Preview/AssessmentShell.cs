using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using PsychomotorTesting.Desktop.Hardware;
using static PsychomotorTesting.Desktop.Views.Preview.PreviewUi;
namespace PsychomotorTesting.Desktop.Views.Preview;

// One full screen window that stays open from the first module to the last, so the workspace and
// pop ups are never seen between modules. The module windows open on top of it and close back to it.
internal sealed class AssessmentShell:Window
{
    private readonly Grid _root=new();
    private bool _allowClose;
    private TaskCompletionSource<bool>? _pending;
    internal string Reason{get;private set;}="Operator closed the session prompt.";
    internal AssessmentShell(Window owner)
    {
        Owner=owner;Title="Assessment";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;WindowState=WindowState.Maximized;
        ShowInTaskbar=false;Background=PreviewUi.Canvas;FontFamily=UiFont;
        Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("pack://application:,,,/Resources/WorkspaceTheme.xaml",UriKind.Absolute)});
        Content=_root;
        Closing+=(_,e)=>{if(!_allowClose)e.Cancel=true;};
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Enter&&!e.IsRepeat&&_pending is { } p){e.Handled=true;p.TrySetResult(true);}};
    }
    private void Place(UIElement body)
    {
        _root.Children.Clear();
        _root.Children.Add(new Border{Background=Brushes.White,BorderBrush=B("#EBE3E1"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(18),
            Padding=new Thickness(28),MaxWidth=560,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Child=body,
            Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Color.FromRgb(30,25,22),BlurRadius=18,ShadowDepth=3,Opacity=.23}});
    }
    internal void ShowStatus(string text)
    {
        var row=new StackPanel{Orientation=Orientation.Horizontal};
        var spinner=Motion.Spinner(22,Red);spinner.Margin=new Thickness(0,0,14,0);spinner.VerticalAlignment=VerticalAlignment.Center;
        var label=Text(text,16,true);label.VerticalAlignment=VerticalAlignment.Center;
        row.Children.Add(spinner);row.Children.Add(label);
        Place(row);
    }
    internal Task<bool> AskAsync(string title,string message,string primary,bool console=false)
    {
        var done=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending=done;
        var body=Stack(Text(title,22,true),Gap(8),Note(message),Gap(8),Note(console?"Press the green button to continue.":"Press Enter to continue."),Gap(18),Row(Button("End session",()=>{
            var confirmation=new AssessmentReviewDialog(this,"End assessment?","Completed results are retained. A full assessment ended for a break, illness or technical issue can be resumed within 24 hours. Any other reason marks it incomplete.",reasonRequired:true);
            if(confirmation.ShowDialog()==true){Reason=confirmation.Reason;done.TrySetResult(false);}
        }),Button(primary,()=>done.TrySetResult(true),true)));
        Place(body);Activate();
        if(console)
        {
            // The green button counts as a press only after it has been released once on this screen and pressed again,
            // and the press is accepted when it is released.
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(30)};
            bool released=false,pressed=false;
            timer.Tick+=(_,_)=>
            {
                bool green;
                try{green=ConsoleLink.Get().Held.Contains("GREEN");}catch(InvalidOperationException){return;}
                if(!green){released=true;if(pressed){timer.Stop();done.TrySetResult(true);}}
                else if(released)pressed=true;
            };
            timer.Start();
            done.Task.ContinueWith(_=>timer.Stop(),TaskScheduler.FromCurrentSynchronizationContext());
        }
        return done.Task;
    }
    internal void Finish(){_allowClose=true;Close();}
}
