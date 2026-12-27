using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using PsychomotorTesting.Desktop.Hardware;
using static PsychomotorTesting.Desktop.Views.Preview.PreviewUi;
namespace PsychomotorTesting.Desktop.Views.Preview;

// The candidate cannot score responses while this operator-only modal is open.
internal sealed class ConsoleRecoveryDialog : Window
{
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(80)};
    private readonly Dictionary<string,TextBlock> checks=new();
    private readonly TextBlock connection,axes,notice;
    private readonly Button resume;
    private long generation=-1;
    private bool switching;
    private readonly TextBlock portMessage;
    private int minX=4095,maxX,minY=4095,maxY;
    internal long VerifiedGeneration{get;private set;}=-1;
    internal string Reason{get;private set;}="Operator closed the console recovery prompt.";
    internal ConsoleRecoveryDialog(Window owner)
    {
        Owner=owner;Title="Console recovery";WindowStartupLocation=WindowStartupLocation.CenterOwner;
        WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowInTaskbar=false;
        AllowsTransparency=true;Background=Brushes.Transparent;Width=580;SizeToContent=SizeToContent.Height;
        MaxHeight=Math.Max(350,SystemParameters.WorkArea.Height-30);
        ApplyTheme(this);
        connection=Text("Waiting for console...",15,true);
        axes=Note("Waiting for joystick data.");notice=Note("");
        var list=new Grid();list.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});list.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        string[] names=["Red","Green","Blue","Yellow","White","Low tone","High tone","Left pedal","Right pedal"];
        for(int i=0;i<names.Length;i++)
        {
            if(i%2==0)list.RowDefinitions.Add(new(){Height=GridLength.Auto});
            var check=Text("Not checked",13);checks[ConsoleLink.Controls[i]]=check;
            var item=Stack(Text(names[i],14,true),check,Gap(7));
            Grid.SetRow(item,i/2);Grid.SetColumn(item,i%2);list.Children.Add(item);
        }
        resume=Button("Resume from where you left off",Resume,true);resume.IsEnabled=false;
        portMessage=Note("");
        var end=Button("End session",()=>{
            var confirm=new AssessmentReviewDialog(this,"End assessment?","Completed results are retained. A full assessment ended for a break, illness or technical issue can be resumed within 24 hours. Any other reason marks it incomplete.",reasonRequired:true);
            if(confirm.ShowDialog()==true){Reason=confirm.Reason;DialogResult=false;}
        });
        var ports=Select(Array.Empty<string>(),-1,120);
        void RefreshPorts()
        {
            try
            {
                var available=ConsoleLink.Ports();var current=ConsoleLink.GetRecovery().Port;
                ports.ItemsSource=available;int i=Array.FindIndex(available,p=>string.Equals(p,current,StringComparison.OrdinalIgnoreCase));
                ports.SelectedIndex=i>=0?i:available.Length>0?0:-1;portMessage.Text="";
            }
            catch{portMessage.Text="Ports could not be listed. Retry Refresh.";}
        }
        Button? change=null;
        var refresh=Button("Refresh ports",RefreshPorts);
        change=Button("Connect",async ()=>{
            if(switching||ports.SelectedItem is not string port)return;
            switching=true;resume.IsEnabled=end.IsEnabled=refresh.IsEnabled=ports.IsEnabled=change!.IsEnabled=false;
            generation=-1;minX=minY=4095;maxX=maxY=0;
            try{await Task.Run(()=>ConsoleLink.SwitchRecoveryPort(port));portMessage.Text="Waiting for the selected port.";}
            catch{portMessage.Text="Unable to change ports. Check the cable and retry.";}
            finally{switching=false;end.IsEnabled=refresh.IsEnabled=ports.IsEnabled=change!.IsEnabled=true;Refresh();}
        });
        RefreshPorts();
        Closing+=(_,e)=>{if(switching)e.Cancel=true;};
        var body=Stack(Text("Assessment paused",22,true),Gap(8),Text("Console connection interrupted",18,true),
            Note("Reconnect the console. Completed responses are retained. The operator must verify the controls before continuing."),
            Gap(10),connection,Gap(8),Note("If Windows assigns a different port, refresh and select it below."),
            Row(ports,refresh,change!),portMessage,Gap(12),Note("Press and release each control, move both joysticks through their range, then release everything."),Gap(8),
            list,axes,Gap(8),notice,Gap(12),Row(end,resume));
        Content=new Border{Background=Brushes.White,BorderBrush=B("#EBE3E1"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(18),Padding=new Thickness(24),Margin=new Thickness(10),
            Child=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=body}};
        timer.Tick+=(_,_)=>Refresh();Loaded+=(_,_)=>{Refresh();timer.Start();};Closed+=(_,_)=>timer.Stop();
    }
    private bool Ready(ConsoleLink.Snapshot c)=>RecoveryCheckPolicy.Ready(c.Fresh,c.Generation,generation,c.Invalid,c.Neutral,c.Seen.Length,ConsoleLink.Controls.Length,c.X,c.Y,minX,maxX,minY,maxY);
    private void Refresh()
    {
        if(switching){resume.IsEnabled=false;return;}
        var c=ConsoleLink.GetRecovery();
        connection.Text=(c.Fresh?"Console reconnected":"Waiting for reconnection")+(c.Port.Length>0?" · "+c.Port:"");
        connection.Foreground=c.Fresh?B("#14633F"):Red;
        if(!c.Fresh||c.Invalid!=0)
        {
            generation=-1;minX=minY=4095;maxX=maxY=0;
        }
        else if(c.Generation!=generation)
        {
            minX=minY=4095;maxX=maxY=0;
            if(ConsoleLink.BeginRecoveryCheck(c.Generation)){generation=c.Generation;c=ConsoleLink.GetRecovery();}
        }
        if(c.Fresh&&c.Generation==generation)
        {
            minX=Math.Min(minX,c.X);maxX=Math.Max(maxX,c.X);minY=Math.Min(minY,c.Y);maxY=Math.Max(maxY,c.Y);
        }
        bool active=c.Fresh&&c.Generation==generation;
        foreach(var pair in checks)
        {
            bool held=active&&c.Held.Contains(pair.Key),verified=active&&c.Seen.Contains(pair.Key);
            pair.Value.Text=held?"Pressed":verified?"Checked":"Not checked";
            pair.Value.Foreground=held?Red:verified?B("#14633F"):Muted;
        }
        bool travel=minX<1600&&maxX>2500&&minY<1600&&maxY>2500;
        axes.Text=active?$"Joystick travel: {(travel?"checked":"move both through their range")} · {(c.X is >1600 and <2500&&c.Y is >1600 and <2500?"centred":"release both joysticks")}":"Waiting for joystick data";
        resume.IsEnabled=Ready(c);
        notice.Text=c.Invalid!=0?"Invalid console messages. Unplug and reconnect the console.":resume.IsEnabled?"Console verified. Select Resume to continue.":"";
    }
    private void Resume()
    {
        if(switching)return;
        if(!ConsoleLink.TryCompleteRecovery(generation,minX,maxX,minY,maxY)){Refresh();notice.Text="The console verification changed. Check the controls and try again.";return;}
        VerifiedGeneration=generation;DialogResult=true;
    }
}
