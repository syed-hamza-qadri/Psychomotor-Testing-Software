using PsychomotorTesting.Desktop.Views.Preview;
using PsychomotorTesting.Desktop.Modules;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
namespace SignalReview;
public partial class MainWindow : Window
{
    private bool integrated,integratedFull,closingReview;
    private int practiceSeed,practiceLateFrames;
    private readonly List<Result> integratedPractice=[];
    private ModuleCheckpoint? checkpoint;
    private bool resumed;
    private int resumedAt;
    internal void BeginIntegrated(bool fullSession,bool console,ModuleCheckpoint? progress=null)
    {
        integrated=true;hw.IsChecked=console;integratedFull=fullSession;checkpoint=progress;
        Loaded+=(_,_)=>{if(checkpoint?.Resume is string saved&&fullSession&&ResumeSetup(saved))return;Setup(true);};
    }
    private sealed record Saved(int Seed,int Index,int LateFrames,List<Result> Results);
    private void SaveProgress()
    {
        if(checkpoint is null||practice||plan.Length==0)return;
        checkpoint.Save(JsonSerializer.Serialize(new Saved(seed,index,lateFrames,results)));
    }
    // Continues the scored test from the last saved interval. The interval that was running is shown again and flagged.
    private bool ResumeSetup(string json)
    {
        hardware=hw.IsChecked==true;
        try
        {
            var saved=JsonSerializer.Deserialize<Saved>(json);
            if(saved is null||saved.Index<0||saved.Index>=Plan.Intervals||saved.Results.Count!=saved.Index)return false;
            seed=saved.Seed;plan=Plan.Create(seed,false);
            if(plan.Length!=Plan.Intervals)return false;
            practice=false;results.Clear();results.AddRange(saved.Results);index=saved.Index;lateFrames=saved.LateFrames;
        }
        catch(Exception){return false;}
        if(!hardware)serial.Dispose();
        resumed=true;resumedAt=index;frame=0;restarts=1;presses.Clear();held.Clear();serial.Clear();
        stage=Stage.Instructions;instructionsAt=Stopwatch.GetTimestamp();var p=Center();
        p.Children.Add(Text("Signal Detection",35,Ink,true));p.Children.Add(Text("Test instructions",25,Ink,true));
        p.Children.Add(Text("Watch the continuously changing white dots. Whenever four dots form a square, press the green button as quickly as possible. Do not press for any other pattern.",22));
        p.Children.Add(Text($"The test continues from interval {index+1} of {plan.Length}.",16,Muted));
        p.Children.Add(Button("Continue test",Start,true));p.Children.Add(Text(hardware?"Press the green button to continue.":"Press G or Enter to continue.",14,Muted));
        p.Children.Add(Button("End session",()=>{if(ModuleFlow.ConfirmEnd(this))Close();}));
        return true;
    }
    internal ReviewModuleResult CaptureIntegrated()
    {
        var m=Scoring.Calculate(results);
        bool done=stage==Stage.Results&&plan.Length>0&&results.Count==plan.Length&&(!integratedFull||!practice);
        return ReviewModuleResult.Create("SIGNAL",done,$"Hits {m.Hits}/{m.Targets}; false alarm intervals {m.FalseAlarmTrials}",new{
            version="signal-hardware-v10",resumed,resumedAtInterval=resumed?resumedAt+1:0,seed,practiceSeed,practiceLateFrames,practice=practice?results:integratedPractice,
            scored=practice?null:results,metrics=m,completed=done,lateFrames,stepSeconds=Plan.Step,responseWindowSeconds=Plan.Cycle
        });
    }
    private bool resumeArmed;
    private Action? resumeAction;
    private enum Stage { Menu, Instructions, Running, Paused, Results }
    private Stage stage=Stage.Menu;
    private readonly SerialInput serial=new();
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(12)};
    private readonly List<Result> results=new();private readonly List<double> presses=new();
    private readonly HashSet<string> held=new();
    private Trial[] plan=Array.Empty<Trial>();
    private int seed,index,frame,restarts,lateFrames;
    private bool practice,hardware;
    private long onset,frameStart,instructionsAt;
    private bool confirming;
    private DotView dots=null!;private TextBlock footer=null!,status=null!;
    private ComboBox ports=null!;private CheckBox hw=null!;
    // Menu, instruction, pause and result screens use the light reference design. The scored stimulus screen stays black.
    private bool lightUi;
    private static readonly Brush LightInk=PreviewUi.Ink,LightMuted=PreviewUi.Muted,DarkInk=Brushes.White,DarkMuted=new SolidColorBrush(Color.FromRgb(158,169,183)),
        PageBrush=PreviewUi.Canvas,LineBrush=PreviewUi.B("#DCCFCD"),LightWarn=PreviewUi.B("#7A4E00");
    private Brush Ink=>lightUi?LightInk:DarkInk;
    private Brush Muted=>lightUi?LightMuted:DarkMuted;
    private Brush Warn=>lightUi?LightWarn:Brushes.Orange;
    private readonly Brush Red=new SolidColorBrush(Color.FromRgb(179,22,45));
    public MainWindow()
    {
        InitializeComponent();
        ModuleFlow.SetConnectionPause(this,()=>{if(stage==Stage.Running)Pause("Console connection interrupted. Reconnect to resume.");});
        ModuleFlow.WatchPower(this,reason=>{if(!closingReview&&!confirming&&stage==Stage.Running)Pause(reason);});
        PreviewKeyDown+=Keys;PreviewKeyUp+=Release;
        Closing+=(_,_)=>closingReview=true;
        Deactivated+=(_,_)=>{if(closingReview||confirming)return;held.Clear();if(stage==Stage.Running&&!hardware)Pause("Window lost focus.");};
        Closed+=(_,_)=>{timer.Stop();CompositionTarget.Rendering-=Render;serial.Dispose();};
        timer.Tick+=(_,_)=>Tick();timer.Start();CompositionTarget.Rendering+=Render;Menu();
    }
    private TextBlock Text(string value,double size=16,Brush? brush=null,bool bold=false)=>new(){Text=value,FontSize=size,Foreground=brush??Ink,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,5)};
    private Button Button(string label,Action action,bool primary=false)
    {
        var b=new Button{Content=label,FontSize=15,FontWeight=FontWeights.SemiBold,Foreground=primary?Brushes.White:Ink,Background=primary?Red:lightUi?Brushes.White:new SolidColorBrush(Color.FromRgb(32,35,40)),BorderBrush=lightUi?LineBrush:new SolidColorBrush(Color.FromRgb(69,73,78)),Margin=new Thickness(0,5,0,5),Cursor=Cursors.Hand};
        var tpl=new ControlTemplate(typeof(Button));var border=new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));border.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        border.SetBinding(Border.BorderBrushProperty,new System.Windows.Data.Binding("BorderBrush"){RelativeSource=new(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        border.SetValue(Border.BorderThicknessProperty,new Thickness(1));var content=new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(FrameworkElement.MarginProperty,new Thickness(18,12,18,12));content.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);border.AppendChild(content);tpl.VisualTree=border;
        var hover=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};hover.Setters.Add(new Setter(UIElement.OpacityProperty,.82));tpl.Triggers.Add(hover);b.Template=tpl;b.Click+=(_,_)=>action();return b;
    }
    private StackPanel Center(double width=800)
    {
        lightUi=true;Root.Background=PageBrush;Root.Children.Clear();Root.RowDefinitions.Clear();var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var p=new StackPanel{Width=width};
        var card=new Border{Child=p,Background=Brushes.White,BorderBrush=PreviewUi.BorderBrush,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(18),Padding=new Thickness(36,30,36,30),Margin=new Thickness(24),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Color.FromRgb(60,20,25),BlurRadius=24,ShadowDepth=5,Direction=270,Opacity=.07}};
        scroll.Content=card;Root.Children.Add(scroll);return p;
    }
    private void Menu()
    {
        if(integrated){Close();return;}
        stage=Stage.Menu;held.Clear();serial.Clear();var p=Center();
        p.Children.Add(Text("Signal Detection",34,Ink,true));p.Children.Add(Text("Standalone module review",16,Muted));
        p.Children.Add(Text("Press GREEN only when four dots form a square. Ignore all other dots. The dot field will change continuously.",18));
        p.Children.Add(Text("Keyboard: G = green. Esc = pause.",14,Muted));
        hw=new CheckBox{Content="Use physical console",IsChecked=hardware,Foreground=Ink,Margin=new Thickness(0,18,0,8),FontSize=15};p.Children.Add(hw);
        ports=new ComboBox{ItemsSource=SerialInput.Ports(),MinHeight=34};if(ports.Items.Count>0)ports.SelectedIndex=0;p.Children.Add(ports);
        p.Children.Add(Button("Connect selected port",()=>{if(ports.SelectedItem is string port){serial.Connect(port);hw.IsChecked=true;}}));status=Text("",14,Muted);p.Children.Add(status);
        p.Children.Add(Button("Practice only • 15 intervals",()=>Setup(true),true));p.Children.Add(Button("Full test • 240 intervals",()=>Setup(false),true));p.Children.Add(Button("Close review",Close));
    }
    private void Setup(bool isPractice)
    {
        hardware=hw.IsChecked==true;
        if(hardware&&!integrated&&(!serial.Fresh||!serial.Neutral)){ThemedDialog.Info(this,"Psychomotor Testing","Connect the console, wait for its input stream, and release the buttons.");if(integrated)Close();return;}
        if(!hardware)serial.Dispose();practice=isPractice;stage=Stage.Instructions;results.Clear();plan=[];
        // Retry a bounded count if a randomly generated continuous layout has no legal swap.
        try
        {
            for(int attempt=0;;attempt++){seed=Random.Shared.Next();try{plan=Plan.Create(seed,practice);break;}catch(InvalidOperationException)when(attempt<4){}}
        }
        catch(Exception){ThemedDialog.Info(this,"Signal Detection","Could not prepare the session.");if(integrated)Close();return;}
        results.Clear();presses.Clear();index=0;frame=0;restarts=0;lateFrames=0;held.Clear();serial.Clear();
        stage=Stage.Instructions;instructionsAt=Stopwatch.GetTimestamp();var p=Center();
        p.Children.Add(Text("Signal Detection",35,Ink,true));p.Children.Add(Text(practice?"Practice instructions":"Test instructions",25,Ink,true));
        p.Children.Add(Text("Watch the continuously changing white dots. Whenever four dots form a square, press the green button as quickly as possible. Do not press for any other pattern.",22));
        p.Children.Add(Text(practice?"Squares will be outlined during practice.":"Squares are not highlighted during the test. The test has 40 target intervals among 240 intervals, about 10 minutes.",16,Muted));
        p.Children.Add(Button(practice?"Start practice":"Start test",Start,true));p.Children.Add(Text(hardware?"Press the green button to enter.":"Press G or Enter to begin.",14,Muted));if(!integrated)p.Children.Add(Button("Back",RequestExit));
        if(integrated)p.Children.Add(Button("End session",()=>{if(ModuleFlow.ConfirmEnd(this))Close();}));
        if(integratedFull&&practice)p.Children.Add(ModuleFlow.SkipButton(SkipPractice));
    }
    private void SkipPractice(){if(!practice||!integratedFull)return;ModuleFlow.MarkSkip(this);integratedPractice.AddRange(results);practiceSeed=seed;practiceLateFrames=lateFrames;Setup(false);}
    private void RequestExit()
    {
        if(!integrated){Menu();return;}
        if(stage==Stage.Running)Pause("Operator requested a pause.");
        confirming=true;try{if(stage==Stage.Instructions){if(ModuleFlow.ConfirmEnd(this))Close();}else if(practice){if(ModuleFlow.ConfirmPracticeExit(this))Setup(true);}else if(ModuleFlow.ConfirmEnd(this))ResultsPage();}finally{confirming=false;}
    }
    private void Start()
    {
        if(stage!=Stage.Instructions)return;
        if(hardware&&!serial.Fresh){ThemedDialog.Info(this,"Psychomotor Testing","Console not connected.");return;}
        BuildField();stage=Stage.Running;frame=0;onset=0;frameStart=0;presses.Clear();Focus();
    }
    private void BuildField()
    {
        lightUi=false;Root.Background=Brushes.Black;Root.Children.Clear();Root.RowDefinitions.Clear();
        Root.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});
        if(practice)Root.RowDefinitions.Add(new(){Height=new GridLength(64)});
        dots=new DotView{Practice=practice};Root.Children.Add(dots);
        footer=Text("",16,Muted);footer.HorizontalAlignment=HorizontalAlignment.Center;footer.VerticalAlignment=VerticalAlignment.Center;
        if(practice){Grid.SetRow(footer,1);Root.Children.Add(footer);}
        dots.Frame=plan[index].Frames[0];dots.InvalidateVisual();
        if(practice){footer.Text="Watch for the highlighted square. Press GREEN when it appears.";if(integratedFull)footer.Margin=new Thickness(0,0,270,0);}
        if(practice&&integratedFull)ModuleFlow.AddSkip(Root,SkipPractice);
    }
    private double Elapsed(long start,long now)=>Stopwatch.GetElapsedTime(start,now).TotalSeconds;
    private void Render(object? sender,EventArgs args)
    {
        if(stage==Stage.Paused&&hardware&&!confirming)
        {
            while(serial.Take(out var pe))if(pe!=null&&pe.Name=="GREEN"){if(pe.Down)resumeArmed=true;else if(resumeArmed){resumeArmed=false;resumeAction?.Invoke();break;}}
            return;
        }
        if(stage!=Stage.Running||confirming)return;
        if(hardware&&!serial.Fresh){Pause("Console connection interrupted. Reconnect to resume.");return;}
        Drain();
        long now=Stopwatch.GetTimestamp();
        if(onset==0){onset=frameStart=now;ShowFrame();return;}
        double elapsed=Elapsed(frameStart,now);
        if(elapsed<Plan.Step)return;
        if(elapsed>Plan.Step+.075)lateFrames++;
        long due=frameStart+(long)Math.Round(Plan.Step*Stopwatch.Frequency);
        // Advance each frame once; do not skip stimuli on a slow rendering frame.
        if(++frame==5)
        {
            results.Add(new(index+1,plan[index].Target,presses.ToArray(),restarts));
            if(++index==plan.Length){ResultsPage();return;}
            SaveProgress();
            frame=0;presses.Clear();restarts=0;onset=due;
            if(practice)footer.Text="Watch for the highlighted square. Press GREEN when it appears.";
        }
        frameStart=due;ShowFrame();
    }
    private void ShowFrame(){dots.Frame=plan[index].Frames[frame];dots.InvalidateVisual();}
    private void Tick()
    {
        if(confirming)return;
        if(stage==Stage.Menu){status.Text=serial.Status+(serial.Fresh?" • stream ready":"");serial.Clear();return;}
        if(hardware&&stage==Stage.Running&&!serial.Fresh){Pause("Console connection interrupted. Reconnect to resume.");return;}
        Drain();
    }
    private void Drain()
    {
        while(serial.Take(out var e))if(hardware&&e!=null)Input(e.Name,e.Down,e.Tick);
    }
    private void Input(string name,bool down,long tick)
    {
        if(name!="GREEN")return;if(!down){held.Remove(name);return;}if(!held.Add(name))return;
        if(stage==Stage.Instructions&&tick>=instructionsAt){Start();return;}
        if(stage!=Stage.Running||onset==0||tick<onset)return;
        double rt=Elapsed(onset,tick);if(rt>=Plan.Cycle)return;presses.Add(rt);
        if(practice)footer.Text=plan[index].Target?"Target response recorded":"No target — wait for the square";
    }
    private void Keys(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Escape){e.Handled=true;if(!e.IsRepeat){if(integrated)RequestExit();else if(stage==Stage.Running)Pause("Session paused.");else if(stage==Stage.Menu)Close();}return;}
        if(e.Key==Key.P&&Keyboard.Modifiers.HasFlag(ModifierKeys.Control)){e.Handled=true;if(stage==Stage.Running)Pause("Operator paused the test.");return;}
        if(hardware)return;
        if(e.Key==Key.Enter&&stage==Stage.Instructions){e.Handled=true;if(!e.IsRepeat)Start();return;}
        if(e.Key==Key.Enter&&stage==Stage.Paused&&!hardware){e.Handled=true;if(!e.IsRepeat)resumeAction?.Invoke();return;}
        if(e.Key==Key.G&&(stage is Stage.Instructions or Stage.Running)){e.Handled=true;if(!e.IsRepeat)Input("GREEN",true,Stopwatch.GetTimestamp());}
    }
    private void Release(object sender,KeyEventArgs e){if(!hardware&&e.Key==Key.G)Input("GREEN",false,Stopwatch.GetTimestamp());}
    private void Pause(string reason)
    {
        stage=Stage.Paused;onset=0;held.Clear();serial.Clear();var p=Center();
        p.Children.Add(Text("Session paused",32,Ink,true));p.Children.Add(Text(reason+" Completed intervals are preserved.",18));
        p.Children.Add(Text("Resume restarts the interrupted interval. This exposure is flagged in the export.",15,Muted));
        var notice=Text("",15,Warn);p.Children.Add(notice);
        void Resume()
        {
            if(stage!=Stage.Paused)return;
            if(hardware&&(!serial.Fresh||!serial.Neutral)){notice.Text="Reconnect and verify the console, then release all controls.";return;}
            held.Clear();serial.Clear();restarts++;frame=0;presses.Clear();onset=frameStart=0;BuildField();stage=Stage.Running;
        }
        resumeArmed=false;resumeAction=Resume;ModuleFlow.SetConnectionResume(this,Resume);p.Children.Add(Button("Resume",Resume,true));
        p.Children.Add(Text(hardware?"Press the green button to resume.":"Press Enter to resume.",14,Muted));
        p.Children.Add(Button("End review",integrated?RequestExit:ResultsPage));
        if(practice&&integratedFull)p.Children.Add(ModuleFlow.SkipButton(SkipPractice));
    }
    private string F(double? n,string suffix="")=>n.HasValue?$"{n.Value:0.00}{suffix}":"—";
    private void ResultsPage()
    {
        stage=Stage.Results;
        if(integrated)
        {
            if(practice&&integratedFull&&results.Count==plan.Length)
            {integratedPractice.AddRange(results);practiceSeed=seed;practiceLateFrames=lateFrames;Setup(false);return;}
            Close();return;
        }
        var m=Scoring.Calculate(results);var p=Center(700);
        p.Children.Add(Text(practice?"Practice results":"Signal Detection — review results",30,Ink,true));
        p.Children.Add(Text($"{m.Completed} / {plan.Length} intervals completed",17,Muted));
        p.Children.Add(Text($"Hits: {m.Hits}   •   Misses: {m.Misses}",26,Ink,true));
        p.Children.Add(Text($"False alarm intervals: {m.FalseAlarmTrials}   •   Correct inaction: {m.CorrectInactions}\nFalse alarm presses: {m.FalseAlarmPresses}   •   Extra target presses: {m.ExtraTargetPresses}\nHit rate: {F(m.HitRate,"%")}   •   False alarm rate: {F(m.FalseAlarmRate,"%")}\nMean hit response: {F(m.MeanHitSeconds," s")}   •   Median: {F(m.MedianHitSeconds," s")}",17));
        if(lateFrames>0||results.Any(x=>x.Restarts>0))p.Children.Add(Text($"Review timing flags: {lateFrames} delayed render steps; restarted exposures: {results.Sum(x=>x.Restarts)}.",14,Warn));
        if(m.Completed==Plan.Intervals&&PsychomotorTesting.Core.Scoring.SignalScoring.Score(m.Hits,m.FalseAlarmTrials) is double signalScore)
            p.Children.Add(Text($"Score: {PsychomotorTesting.Core.Scoring.Grades.Round2(signalScore):0.00} %  |  Grade {PsychomotorTesting.Core.Scoring.Grades.Lookup(signalScore).Grade}",19,Muted));
        p.Children.Add(Button("Export review data (JSON)",Export,true));p.Children.Add(Button("Return to setup",Menu));p.Children.Add(Button("Close review",Close));
    }
    private void Export()
    {
        var dialog=new SaveFileDialog{FileName="SIGNAL-review-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"),Filter="JSON (*.json)|*.json",DefaultExt=".json"};
        if(dialog.ShowDialog()!=true)return;
        try{File.WriteAllText(dialog.FileName,JsonSerializer.Serialize(new{version="review-v1",practice,seed,input=hardware?"Serial host receipt":"Keyboard host clock",onset="WPF render estimate",stepSeconds=Plan.Step,responseWindowSeconds=Plan.Cycle,completed=results.Count==plan.Length,lateFrames,metrics=Scoring.Calculate(results),results},new JsonSerializerOptions{WriteIndented=true}));}
        catch(Exception ex){ThemedDialog.Info(this,"Export failed",ex.Message);}
    }
}
