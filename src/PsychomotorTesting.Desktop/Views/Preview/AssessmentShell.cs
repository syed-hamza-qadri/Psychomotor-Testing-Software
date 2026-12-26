using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static PsychomotorTesting.Desktop.Views.Preview.PreviewUi;
namespace PsychomotorTesting.Desktop.Views.Preview;

// One full screen window that stays open from the first module to the last, so the workspace and
// pop ups are never seen between modules. The module windows open on top of it and close back to it.
internal sealed class AssessmentShell:Window
{
    private readonly Grid _root=new();
    private bool _allowClose;
    internal string Reason{get;private set;}="Operator closed the session prompt.";
    internal AssessmentShell(Window owner)
    {
        Owner=owner;Title="Assessment";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;WindowState=WindowState.Maximized;
        ShowInTaskbar=false;Background=PreviewUi.Canvas;FontFamily=UiFont;
        Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("pack://application:,,,/Resources/WorkspaceTheme.xaml",UriKind.Absolute)});
        Content=_root;
        Closing+=(_,e)=>{if(!_allowClose)e.Cancel=true;};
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
    internal Task<bool> AskAsync(string title,string message,string primary)
    {
        var done=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var body=Stack(Text(title,22,true),Gap(8),Note(message),Gap(18),Row(Button("End session",()=>{
            var confirmation=new AssessmentReviewDialog(this,"End assessment?","Completed results will be retained. This assessment will be marked incomplete.",reasonRequired:true);
            if(confirmation.ShowDialog()==true){Reason=confirmation.Reason;done.TrySetResult(false);}
        }),Button(primary,()=>done.TrySetResult(true),true)));
        Place(body);Activate();
        return done.Task;
    }
    internal void Finish(){_allowClose=true;Close();}
}
