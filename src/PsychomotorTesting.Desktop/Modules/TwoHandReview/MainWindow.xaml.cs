using PsychomotorTesting.Desktop.Views.Preview;
using PsychomotorTesting.Desktop.Modules;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using Path=System.IO.Path;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using TwoHandReview.Core;

namespace TwoHandReview;

public partial class MainWindow : Window
{
    private bool integrated,integratedFinished,confirming;
    private int practiceRuns=1;
    private ModuleCheckpoint? checkpoint;
    private bool resumed;
    private int resumedAt;
    internal void BeginIntegrated(bool fullSession,int requestedPracticeRuns,bool console,ModuleCheckpoint? progress=null)
    {integrated=true;hardware=console;assessment=fullSession;practiceRuns=Math.Clamp(requestedPracticeRuns,1,10);checkpoint=progress;}
    private sealed record Saved(List<RunResult> Runs);
    private void SaveProgress()
    {
        if(checkpoint is null||!assessment||practice)return;
        checkpoint.Save(JsonSerializer.Serialize(new Saved(FinalRuns())));
    }
    // Continues from the last recorded run. The run that was in progress is repeated and is not recorded.
    private bool ResumeSetup(string json)
    {
        List<RunResult> saved;
        try{saved=JsonSerializer.Deserialize<Saved>(json)?.Runs??[];}catch(Exception){return false;}
        if(saved.Count is <1 or >=10)return false;
        for(int i=0;i<saved.Count;i++)if(saved[i].Run!=i+1||saved[i].Practice||saved[i].Status is not ("Completed" or "TimedOut"))return false;
        sessionId="Integrated";sessionStart=DateTimeOffset.Now;records.Clear();records.AddRange(saved);
        practice=false;run=saved.Count+1;attempt=1;resumed=true;resumedAt=saved.Count;Ready();
        return true;
    }
    private void StartIntegrated()
    {
        if(assessment&&checkpoint?.Resume is string saved&&ResumeSetup(saved))return;
        sessionId="Integrated";sessionStart=DateTimeOffset.Now;records.Clear();practice=true;run=1;attempt=1;Ready();
    }
    internal ReviewModuleResult CaptureIntegrated()
    {
        var final=FinalRuns();
        var first=final.FirstOrDefault(x=>x.Run==1);
        var last=final.FirstOrDefault(x=>x.Run==10);
        var improvement=last is null?new Improvement(null,null,null):ProgressMath.Compare(first,last);
        bool done=integratedFinished&&(assessment?final.Count==10:records.Count(x=>x.Practice&&(x.Status is "Completed" or "TimedOut"))>=practiceRuns);
        var comparisons=final.Select((r,i)=>new {r.Run,VsRun1=ProgressMath.Compare(first,r),VsPrevious=ProgressMath.Compare(i>0?final[i-1]:null,r)}).ToArray();
        return ReviewModuleResult.Create("2HAND",done,assessment?$"{final.Count}/10 runs; time improvement {Format(improvement.TimeImprovementPct,"%")}":$"Practice attempts recorded: {records.Count}",new{
            version="twohand-review-v3",resumed,resumedAfterRun=resumed?resumedAt:0,assessment,completed=done,capSeconds=Track.Limit,Runs=records,Comparisons=comparisons,Improvement=improvement,AllTenRunsComparable=assessment&&final.Count==10&&final.All(r=>r.Comparable)
        });
    }
    private static Brush B(string hex)=>(Brush)new BrushConverter().ConvertFromString(hex)!;
    private static readonly Brush White=B("#F5F2F1"),Ink=B("#1F1416"),Muted=B("#6F5F62"),Blue=B("#9CC8EB"),Red=B("#DC2626"),Green=B("#249F57");
    private Action? greenAction;
    private enum Phase { Setup, Ready, Calibrating, Running, Between, Paused, Finished }
    private Phase phase=Phase.Setup;
    private readonly SerialInput serial=new();
    private readonly HashSet<Key> held=[];
    private readonly List<RunResult> records=[];
    private string sessionId="";
    private DateTimeOffset sessionStart;
    private bool hardware,assessment,practice=true,closing;
    private int run=1,attempt=1,adcX=2048,adcY=2048;
    private double centerX=2048,centerY=2048;
    private long mark,calibrationStart;
    private double sumX,sumY;
    private int calibrationCount, minX,maxX,minY,maxY;
    private TrackingRun? tracker;
    private Ellipse? dot;
    private TextBlock? footer;
    private string saveError="";
    private string reportFolder="";
    public MainWindow()
    {
        InitializeComponent();
        ModuleFlow.SetConnectionPause(this,()=>{if(phase is Phase.Running or Phase.Calibrating)Pause("Console connection interrupted. Reconnect to resume.");});
        ModuleFlow.WatchPower(this,reason=>{if(!closing&&!confirming&&(phase is Phase.Running or Phase.Calibrating))Pause(reason);});
        Loaded+=(_,_)=>{if(integrated)StartIntegrated();else Setup();CompositionTarget.Rendering+=Render;Keyboard.Focus(this);};
        PreviewKeyDown+=KeyPressed;PreviewKeyUp+=(_,e)=>{held.Remove(e.Key);};
        Deactivated+=(_,_)=>{if(closing||confirming)return;held.Clear();if((phase is Phase.Running or Phase.Calibrating)&&!hardware)Pause("Window lost focus.");};
        Closing+=(_,_)=>{
            closing=true;
            if((phase==Phase.Running||phase==Phase.Calibrating) && tracker!=null && phase==Phase.Running)
                Record("Aborted","Application closed.");
            if(sessionId.Length>0 && phase!=Phase.Finished)Save("Aborted");
            CompositionTarget.Rendering-=Render;serial.Dispose();
        };
    }
    private void Clear()
    {
        Surface.Children.Clear();greenAction=null;Surface.Background=White;dot=null;
        Rect(0,0,960,60,B("#3A0C15"));
        TextAt(480,30,960,"TWO-HAND COORDINATION",18,White,true);
        Rect(0,586,960,34,B("#F0E8E6"));
        footer=TextAt(480,603,930,"",11,Muted);
        UpdateFooter();
    }
    private void Rect(double x,double y,double w,double h,Brush fill)
    {
        var r=new Rectangle{Width=w,Height=h,Fill=fill};Place(r,x,y);
    }
    private void Place(FrameworkElement e,double x,double y){Canvas.SetLeft(e,x);Canvas.SetTop(e,y);Surface.Children.Add(e);}
    private TextBlock TextAt(double x,double y,double w,string text,double size,Brush color,bool bold=false)
    {
        var t=new TextBlock{Text=text,Width=w,FontSize=size,Foreground=color,TextAlignment=TextAlignment.Center,
           TextWrapping=TextWrapping.Wrap,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal};
        t.Measure(new Size(w,double.PositiveInfinity));Place(t,x-w/2,y-t.DesiredSize.Height/2);return t;
    }
    private Button Btn(double x,double y,double w,string label,Action action,bool primary=false)
    {
        var b=new Button{Width=w,Height=44,Content=label,FontSize=15,FontWeight=FontWeights.SemiBold,
            Background=primary?B("#B3162D"):B("#E8DCDA"),Foreground=primary?White:Ink,
            BorderThickness=new Thickness(0),Cursor=Cursors.Hand};
        var factory=new FrameworkElementFactory(typeof(Border));factory.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));
        factory.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        var content=new FrameworkElementFactory(typeof(ContentPresenter));content.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);content.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);factory.AppendChild(content);
        b.Template=new ControlTemplate(typeof(Button)){VisualTree=factory};
        b.Click+=(_,_)=>action();Place(b,x,y);return b;
    }
    private string ModeLine()=>practice?(assessment?"Practice before assessment":"Practice only"):$"Run {run} of 10";
    private void UpdateFooter()
    {
        if(footer==null)return;
        footer.Text=(hardware?(serial.Fresh?"Console input active":serial.Status):"Keyboard review")+"  ·  Development review — not validated scoring";
    }
    private void Setup()
    {
        phase=Phase.Setup;Clear();
        TextAt(480,120,850,"Session setup",27,Ink,true);
        TextAt(480,167,850,"Choose an input source and a session mode.",16,Muted);
        var source=new ComboBox{Width=300,Height=36,FontSize=15,ItemsSource=new[]{"Keyboard (A / D and ↑ / ↓)","USB console"},SelectedIndex=0};
        Place(source,155,225);
        var ports=new ComboBox{Width=200,Height=36,FontSize=15,ItemsSource=SerialInput.Ports(),IsEnabled=false};Place(ports,500,225);
        if(ports.Items.Count>0)ports.SelectedIndex=0;
        var refresh=Btn(710,221,110,"Refresh",()=>{ports.ItemsSource=SerialInput.Ports();if(ports.Items.Count>0)ports.SelectedIndex=0;});
        refresh.IsEnabled=false;
        source.SelectionChanged+=(_,_)=>{ports.IsEnabled=refresh.IsEnabled=source.SelectedIndex==1;};
        TextAt(305,207,300,"Input source",14,Muted,true);TextAt(600,207,200,"COM port",14,Muted,true);
        var mode=new ComboBox{Width=410,Height=40,FontSize=15,ItemsSource=new[]{"Practice only — one run","Assessment — practice then 10 runs"},SelectedIndex=1};
        Place(mode,275,330);TextAt(480,309,410,"Session mode",14,Muted,true);
        var msg=TextAt(480,401,820,"",14,Red);
        Btn(345,450,270,"Continue",()=>{
            if(source.SelectedIndex==1 && ports.SelectedItem is not string){msg.Text="Select the console COM port.";return;}
            hardware=source.SelectedIndex==1;assessment=mode.SelectedIndex==1;
            if(hardware)serial.Connect((string)ports.SelectedItem);
            sessionId="2HAND-"+Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();sessionStart=DateTimeOffset.Now;
            reportFolder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ARSL-TwoHand-Review","reports",sessionId);
            records.Clear();practice=true;run=1;attempt=1;Save("In progress");Ready();
        },true);
        Btn(425,515,110,"Exit",Close);
    }
    private void Ready()
    {
        phase=Phase.Ready;Clear();held.Clear();
        TextAt(480,150,850,"Two-Hand Coordination",26,Ink,true);
        TextAt(480,278,830,"Move the dot from A to B, staying inside the blue track.\nUse both hands together: one control moves horizontally, the other vertically.\n\n"+(hardware?"Release the joysticks before starting.":"Keyboard: A / D for horizontal, ↑ / ↓ for vertical.")+"\n"+(int)Track.Limit+"-second time limit per run.",17,Ink);
        TextAt(480,420,800,ModeLine(),16,Muted,true);
        if(hardware)TextAt(480,448,600,"Press the green button to enter.",14,Muted);
        greenAction=BeginCalibration;
        Btn(320,466,320,"Start  (Space / Green)",BeginCalibration,true);
        Btn(400,525,160,"End session",()=>{if(!integrated||ModuleFlow.ConfirmEnd(this))Finish("Aborted");});
        if(integrated&&assessment&&practice)ModuleFlow.AddSkip(Surface,SkipPractice);
    }
    private void BeginCalibration()
    {
        if(phase is not (Phase.Ready or Phase.Between or Phase.Paused))return;
        if(hardware&&!serial.Fresh){if(footer!=null)footer.Text="Waiting for fresh joystick data. Check cable and selected COM port.";return;}
        held.Clear();tracker=null;
        if(hardware)while(serial.Samples.TryDequeue(out _)){}
        sumX=sumY=0;calibrationCount=0;minX=minY=4096;maxX=maxY=-1;
        calibrationStart=Stopwatch.GetTimestamp();phase=Phase.Calibrating;
        Clear();TextAt(480,270,850,hardware?"Release the joysticks to centre":"Get ready",25,Ink,true);
        TextAt(480,315,850,hardware?"Calibrating for 1.5 seconds...":"Keep movement keys released",16,Muted);
        TextAt(480,385,850,ModeLine(),15,Muted);
        if(integrated&&assessment&&practice)ModuleFlow.AddSkip(Surface,SkipPractice);
    }
    // Display projection only: the engine continues to use original logical coordinates.
    private const double TestScale=1.25;
    private const double CursorDiameter=Track.Width*0.76*TestScale;
    private static Point TestPoint(Coord p)=>new(480+(p.X-467.5)*TestScale,303+(p.Y-297)*TestScale);
    private void DrawCursor(Coord p)
    {
        var view=TestPoint(p);
        Canvas.SetLeft(dot!,view.X-CursorDiameter/2);Canvas.SetTop(dot!,view.Y-CursorDiameter/2);
    }
    private void BeginRun()
    {
        tracker=new();phase=Phase.Running;held.Clear();
        Surface.Children.Clear();Surface.Background=Brushes.White;dot=null;footer=null;
        // Distraction-free test scene: no black banner, serial status, time, error or ADC feedback.
        Rect(24,12,912,36,B("#F0F3F4"));
        TextAt(480,30,880,practice?$"Two-Hand Coordination  ·  Practice {attempt}":$"Two-Hand Coordination  ·  Run {run} of 10",16,Ink,true);
        var line=new Polyline{Points=new PointCollection(Track.Points.Select(TestPoint)),
            Stroke=B("#9CC8EB"),StrokeThickness=Track.Width*TestScale,StrokeLineJoin=PenLineJoin.Miter,
            StrokeStartLineCap=PenLineCap.Square,StrokeEndLineCap=PenLineCap.Square};
        Surface.Children.Add(line);
        var a=TestPoint(Track.Points[0]);var b=TestPoint(Track.Points[^1]);
        TextAt(a.X+36,a.Y+20,42,"A",18,Ink,true);TextAt(b.X+34,b.Y+19,42,"B",18,Ink,true);
        dot=new Ellipse{Width=CursorDiameter,Height=CursorDiameter,Fill=Red};Place(dot,0,0);DrawCursor(Track.Points[0]);
        Rect(24,564,912,42,B("#F0F3F4"));
        TextAt(480,585,880,"Move the red dot to B while staying on the blue path.",17,Ink,true);
        if(integrated&&assessment&&practice)ModuleFlow.AddSkip(Surface,SkipPractice);
        mark=Stopwatch.GetTimestamp();Keyboard.Focus(this);
    }
    private void Render(object? sender,EventArgs e)
    {
        if(closing||confirming)return;
        UpdateFooter();
        if(hardware)
        {
            while(serial.Samples.TryDequeue(out var joy))
            {
                adcX=joy.X;adcY=joy.Y;
                if(phase==Phase.Calibrating && joy.Tick>=calibrationStart)
                {sumX+=joy.X;sumY+=joy.Y;calibrationCount++;minX=Math.Min(minX,joy.X);maxX=Math.Max(maxX,joy.X);minY=Math.Min(minY,joy.Y);maxY=Math.Max(maxY,joy.Y);}
            }
            if(serial.TakeGreen() && phase is Phase.Ready or Phase.Between or Phase.Paused)greenAction?.Invoke();
        }
        if((phase is Phase.Calibrating or Phase.Running) && hardware&&!serial.Fresh){Pause("Joystick stream interrupted. Reconnect to resume.");return;}
        if(phase==Phase.Calibrating)
        {
            if(Stopwatch.GetElapsedTime(calibrationStart).TotalSeconds<1.5)return;
            if(hardware)
            {
                if(calibrationCount<30 || maxX-minX>150 || maxY-minY>150){Pause("Centre sample unstable or insufficient. Release joysticks and retry.");return;}
                centerX=sumX/calibrationCount;centerY=sumY/calibrationCount;
            }
            else {centerX=centerY=2048;if(held.Count>0){Pause("Release movement keys before starting.");return;}}
            BeginRun();return;
        }
        if(phase!=Phase.Running || tracker is null)return;
        long now=Stopwatch.GetTimestamp();double dt=Stopwatch.GetElapsedTime(mark,now).TotalSeconds;mark=now;
        double x=hardware?Track.Axis(adcX,centerX):(held.Contains(Key.A)?-1:held.Contains(Key.D)?1:0);
        double y=hardware?Track.Axis(adcY,centerY):(held.Contains(Key.Up)?-1:held.Contains(Key.Down)?1:0);
        var status=tracker.Advance(dt,x,y,adcX,adcY);
        DrawCursor(tracker.Cursor);
        if(status!=null)
        {
            Record(status,"");tracker=null;SaveProgress();
            if(!practice&&run==10)Finish("Finished");else Between();
        }
    }
    private void Record(string status,string reason)
    {
        if(tracker==null)return;
        records.Add(tracker.Result(practice?0:run,attempt,practice,status,centerX,centerY,reason));Save("In progress");
    }
    private void Between()
    {
        phase=Phase.Between;Clear();held.Clear();
        var last=records[^1];
        TextAt(480,155,880,practice?"Practice finished":$"Run {run} of 10 recorded",25,Ink,true);
        TextAt(480,230,860,last.Status=="Completed"?"End point reached.":"Time limit reached.",17,Muted);
        if(practice)
        {
            TextAt(480,305,850,"Operator: confirm the candidate understands the task or repeat the practice.",16,Ink);
            Btn(210,390,250,"Repeat practice",()=>{attempt++;BeginCalibration();});
            Action go=()=>{
                if(assessment){if(hardware&&!serial.Fresh){UpdateFooter();return;}practice=false;run=1;attempt=1;Ready();}else if(integrated&&records.Count(r=>r.Practice&&(r.Status is "Completed" or "TimedOut"))<practiceRuns){attempt++;BeginCalibration();}else Finish("Finished");
            };
            greenAction=go;
            Btn(500,390,250,assessment?"Start assessment":integrated&&records.Count(r=>r.Practice&&(r.Status is "Completed" or "TimedOut"))<practiceRuns?"Next practice run":"View practice result",go,true);
        }
        else
        {
            TextAt(480,315,850,"Release both controls and prepare for the next run.",16,Ink);
            Action go=()=>{if(hardware&&!serial.Fresh){UpdateFooter();return;}run++;attempt=1;BeginCalibration();};
            greenAction=go;
            Btn(330,390,300,$"Start run {run+1}",go,true);
        }
        if(saveError.Length>0)TextAt(480,455,900,saveError,13,Red);
        Btn(415,485,130,"End session",integrated?RequestExit:()=>Finish("Aborted"));
        if(integrated&&assessment&&practice)ModuleFlow.AddSkip(Surface,SkipPractice);
    }
    private void Pause(string reason)
    {
        if(phase!=Phase.Running&&phase!=Phase.Calibrating)return;
        if(phase==Phase.Running){Record("Interrupted",reason);attempt++;}
        tracker=null;phase=Phase.Paused;held.Clear();Clear();
        TextAt(480,170,850,"Run interrupted",26,Ink,true);
        TextAt(480,275,825,reason+"\nThe interrupted run is excluded from improvement calculations.",17,Ink);
        TextAt(480,350,850,"Restart from A when you are ready.",15,Muted);
        void Resume(){if(phase==Phase.Paused)BeginCalibration();}
        greenAction=Resume;
        ModuleFlow.SetConnectionResume(this,Resume);
        Btn(190,420,280,"Resume — restart run",Resume,true);
        Btn(490,420,280,"End session",integrated?RequestExit:()=>Finish("Aborted"));
        if(integrated&&assessment&&practice)ModuleFlow.AddSkip(Surface,SkipPractice);
    }
    private void KeyPressed(object sender,KeyEventArgs e)
    {
        if(e.IsRepeat)return;
        if(e.Key==Key.Escape)
        {e.Handled=true;if(integrated)RequestExit();else if(phase is Phase.Running or Phase.Calibrating)Pause("Operator paused the run.");else if(phase==Phase.Finished||phase==Phase.Setup)Close();else Finish("Aborted");return;}
        if(e.Key==Key.P && (Keyboard.Modifiers&ModifierKeys.Control)!=0){e.Handled=true;Pause("Operator paused the run.");return;}
        if(e.Key is Key.Space or Key.Enter && phase is Phase.Ready or Phase.Between or Phase.Paused){e.Handled=true;greenAction?.Invoke();return;}
        if((e.Key is Key.A or Key.D or Key.Up or Key.Down) && (phase is Phase.Running or Phase.Calibrating))
        {held.Add(e.Key);e.Handled=true;}
    }
    private void SkipPractice()
    {
        if(!assessment||!practice)return;
        if(phase==Phase.Running&&tracker!=null)Record("Interrupted","Operator skipped remaining practice.");
        tracker=null;ModuleFlow.MarkSkip(this);practice=false;run=1;attempt=1;Ready();
    }
    private void RequestExit()
    {
        if(phase is Phase.Running or Phase.Calibrating)Pause("Operator requested a pause.");
        confirming=true;try
        {
            if(phase==Phase.Ready){if(ModuleFlow.ConfirmEnd(this))Finish("Aborted");}
            else if(practice){if(ModuleFlow.ConfirmPracticeExit(this)){tracker=null;Ready();}}
            else if(ModuleFlow.ConfirmEnd(this))Finish("Aborted");
        }finally{confirming=false;}
    }
    private List<RunResult> FinalRuns()=>records.Where(r=>!r.Practice && (r.Status is "Completed" or "TimedOut")).OrderBy(r=>r.Run).ToList();
    private void Finish(string state)
    {
        if(phase==Phase.Running&&tracker!=null){Record("Aborted","Operator ended session.");tracker=null;}
        phase=Phase.Finished;held.Clear();if(integrated){integratedFinished=state=="Finished";Close();return;}Save(state);Clear();
        TextAt(480,105,930,assessment?"Assessment review results":"Practice review results",24,Ink,true);
        var all=assessment?FinalRuns():records.Where(r=>r.Practice&&(r.Status is "Completed" or "TimedOut")).ToList();
        var baseline=all.FirstOrDefault(x=>x.Run==1);
        var rows=all.Select((r,i)=>new {
            Run=r.Practice?$"Practice {r.Attempt}":r.Run.ToString(),r.Status,Time=r.TotalSeconds.ToString("F2"),
            Outside=r.OutsideSeconds.ToString("F2"),Errors=r.Excursions,ErrorPct=r.ErrorDurationPct.ToString("F2"),
            Coverage=r.CoveragePct.ToString("F0"),
            Change=Format(ProgressMath.Compare(baseline,r).TimeImprovementPct,"%"),
            ErrorChange=Format(ProgressMath.Compare(baseline,r).ErrorImprovementPoints," pp"),
            Previous=Format(ProgressMath.Compare(i>0?all[i-1]:null,r).TimeImprovementPct,"%")
        }).ToList();
        var table=new DataGrid{Width=900,Height=300,ItemsSource=rows,IsReadOnly=true,AutoGenerateColumns=false,CanUserAddRows=false,
            HeadersVisibility=DataGridHeadersVisibility.Column,FontSize=12,RowHeight=25,Background=Brushes.White};
        foreach(var c in new[]{("Run","Run",62),("Status","Status",87),("Time (s)","Time",75),("Outside (s)","Outside",82),("Errors","Errors",60),("Error %","ErrorPct",72),("Route %","Coverage",70),("vs R1 time","Change",85),("vs R1 error","ErrorChange",86),("vs prior time","Previous",85)})
            table.Columns.Add(new DataGridTextColumn{Header=c.Item1,Binding=new System.Windows.Data.Binding(c.Item2),Width=new DataGridLength(c.Item3)});
        Place(table,30,138);
        var end=all.FirstOrDefault(x=>x.Run==10);var result=end is null?new Improvement(null,null,null):ProgressMath.Compare(baseline,end);
        TextAt(480,468,930,assessment?$"Run 1 → Run 10: time {Format(result.TimeImprovementPct,"%")}  ·  error duration {Format(result.ErrorImprovementPoints," pp")}  ·  excursions {Format(result.ExcursionReduction,"")}":"Practice metrics are kept separate from assessment runs.",15,Ink,true);
        TextAt(480,505,900,saveError.Length==0?"Raw results saved in local review reports. No norms, grades or pass/fail assigned.":saveError,13,saveError.Length==0?Muted:Red);
        Btn(205,533,240,"Open reports folder",()=>{try{Directory.CreateDirectory(reportFolder);Process.Start(new ProcessStartInfo(reportFolder){UseShellExecute=true});}catch{ThemedDialog.Info(this,"Psychomotor Testing","Report folder unavailable.");}});
        Btn(455,533,145,"Save again",()=>{Save(state);if(saveError.Length==0)NoticeSaved();else ThemedDialog.Info(this,"Psychomotor Testing",saveError);});
        Btn(610,533,145,"Exit",Close,true);
    }
    private void NoticeSaved()=>ThemedDialog.Info(this,"Two-Hand Coordination","Review results saved.");
    private static string Format(double? value,string suffix)=>value.HasValue?value.Value.ToString("+0.00;-0.00;0.00",CultureInfo.InvariantCulture)+suffix:"—";
    private void Save(string sessionState)
    {
        if(integrated||string.IsNullOrEmpty(reportFolder))return;
        try
        {
            Directory.CreateDirectory(reportFolder);
            var final=FinalRuns();var first=final.FirstOrDefault(r=>r.Run==1);
            var comparisons=final.Select((r,i)=>new {r.Run,VsRun1=ProgressMath.Compare(first,r),VsPrevious=ProgressMath.Compare(i>0?final[i-1]:null,r)}).ToList();
            var payload=new {sessionId,sessionStart,Updated=DateTimeOffset.Now,Status=sessionState,Input=hardware?"Physical console":"Keyboard simulation",
                Mode=assessment?"10-run assessment review":"Practice",Prototype=true,Settings=new {Track.Width,Track.Speed,Track.Limit,Track.Deadzone,Track.EndRadius},
                AssessmentRunsRecorded=final.Count,AllTenRunsComparable=assessment&&final.Count==10&&final.All(r=>r.Comparable),Runs=records,Comparisons=comparisons};
            AtomicWrite(Path.Combine(reportFolder,"session.json"),JsonSerializer.Serialize(payload,new JsonSerializerOptions{WriteIndented=true}));
            var sb=new StringBuilder("run,attempt,practice,status,total_seconds,outside_seconds,excursions,error_duration_pct,route_coverage_pct,time_improvement_vs_run1_pct,error_improvement_vs_run1_pp,time_improvement_vs_previous_pct\n");
            string N(double? d)=>d.HasValue?d.Value.ToString("F4",CultureInfo.InvariantCulture):"";
            foreach(var r in records)
            {
                int i=final.IndexOf(r);var r1=i>=0?ProgressMath.Compare(first,r):new Improvement(null,null,null);var prev=i>0?ProgressMath.Compare(final[i-1],r):new Improvement(null,null,null);
                sb.AppendLine(string.Join(",",r.Run.ToString(),r.Attempt.ToString(),r.Practice.ToString(),r.Status,N(r.TotalSeconds),N(r.OutsideSeconds),r.Excursions.ToString(),N(r.ErrorDurationPct),N(r.CoveragePct),N(r1.TimeImprovementPct),N(r1.ErrorImprovementPoints),N(prev.TimeImprovementPct)));
            }
            AtomicWrite(Path.Combine(reportFolder,"runs.csv"),sb.ToString());
            saveError="";
        }
        catch(Exception ex){saveError="Could not save local report: "+ex.GetType().Name+". Use Save again.";}
    }
    private static void AtomicWrite(string path,string text){var temp=path+".tmp";File.WriteAllText(temp,text,Encoding.UTF8);File.Move(temp,path,true);}
}
