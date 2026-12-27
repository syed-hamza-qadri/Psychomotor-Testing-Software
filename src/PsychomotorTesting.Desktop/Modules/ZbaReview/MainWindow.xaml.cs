using PsychomotorTesting.Desktop.Views.Preview;
using PsychomotorTesting.Desktop.Modules;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
namespace ZbaReview;
public partial class MainWindow : Window
{
    private bool integrated,closingReview,confirming,scoredInstructions;
    private ModuleCheckpoint? checkpoint;
    private bool resumed;
    private int resumedAt;
    internal void BeginIntegrated(bool fullSession,bool console,ModuleCheckpoint? progress=null)
    {
        integrated=true;hardwareCheck.IsChecked=console;checkpoint=progress;
        Loaded+=(_,_)=>{if(checkpoint?.Resume is string saved&&fullSession&&ResumeSetup(saved))return;Start(true,fullSession);};
    }
    private sealed record Saved(int Seed,List<Result> Results);
    private void SaveProgress()
    {
        if(checkpoint is null||practice||!full)return;
        checkpoint.Save(JsonSerializer.Serialize(new Saved(seed,testResults)));
    }
    // Continues the scored trials from the last saved trial. The trial that was running is shown again.
    private bool ResumeSetup(string json)
    {
        hardware=hardwareCheck.IsChecked==true;
        Saved? saved;
        try{saved=JsonSerializer.Deserialize<Saved>(json);}catch(Exception){return false;}
        if(saved is null||saved.Results.Count>=Limits.ScoredTrials)return false;
        List<Trial> check;
        try{check=Plan.Create(saved.Seed,false);}catch(Exception){return false;}
        if(check.Count!=Limits.ScoredTrials)return false;
        for(int i=0;i<saved.Results.Count;i++)if(saved.Results[i].Trial!=check[i].Number)return false;
        if(!hardware)serial.Dispose();
        seed=saved.Seed;full=true;practice=false;scoredInstructions=true;practiceResults.Clear();testResults.Clear();testResults.AddRange(saved.Results);
        practicePlan.Clear();resumed=true;resumedAt=testResults.Count;
        bool second=testResults.Count>=Limits.PhaseTrials;
        ShowInstructions(second?"Part 2: time and position":"Part 1: time only",
            (second?"The next trials ask for both. First press GREEN for the crossing time. Then move the marker with GREEN / RED to the crossing position and confirm with BLACK. No feedback will be displayed."
                :"In these trials only press GREEN when you estimate the dot reaches the second line. No feedback will be displayed.")
            +$" The test continues from trial {testResults.Count+1} of {Limits.ScoredTrials}.",ResumeTrials);
        return true;
    }
    private void ResumeTrials()
    {
        plan=Plan.Create(seed,false);index=testResults.Count;scoredPlan=plan.ToList();
        BuildField();Ready();
    }
    internal ReviewModuleResult CaptureIntegrated()
    {
        var rows=full?testResults:practiceResults;
        bool done=state==Stage.Results&&(full?testResults.Count==Limits.ScoredTrials:practiceResults.Count==6);
        var mdt=Plan.MedianAbsolute(rows.Select(r=>r.TimeErrorS));var mdd=Plan.MedianAbsolute(rows.Select(r=>r.PositionError));
        var summary=Plan.Summarise(rows);
        return ReviewModuleResult.Create("ZBA",done,$"Median time deviation {mdt:0.000} s; median position deviation {mdd:0.0} units",new{
            version="zba-review-v9",resumed,resumedAtTrial=resumed?resumedAt+1:0,seed,practicePlan,scoredPlan,practice=practiceResults,test=testResults,
            metrics=new{medianTimeS=mdt,medianPosition=mdd,summary.TimeValid,summary.DirectionValid,summary.TimeMissing,summary.DirectionMissing,summary.Early,summary.OnTime,summary.Late,summary.MeanSignedTimeErrorS,summary.MedianSignedTimeErrorS,
                timeTrials=Limits.ScoredTrials,directionTrials=Limits.PhaseTrials,timeDeadlineSeconds=Limits.TimeDeadlineSeconds,positionSeconds=Limits.PositionSeconds},completed=done
        });
    }
    private enum Stage { Menu, Instructions, Ready, Visible, Timing, Position, Feedback, Gap, Paused, Results }
    private Stage state=Stage.Menu;
    private static readonly Brush Ink=new SolidColorBrush(Color.FromRgb(25,25,25));
    private static readonly Brush Muted=new SolidColorBrush(Color.FromRgb(95,100,105));
    private static readonly Brush Red=new SolidColorBrush(Color.FromRgb(180,15,13));
    private static readonly Brush ButtonRed=new SolidColorBrush(Color.FromRgb(179,22,45));
    private static readonly Brush Green=new SolidColorBrush(Color.FromRgb(0,142,69));
    private static readonly Brush PageBrush=PreviewUi.Canvas;
    // Menu, instruction, pause and result screens use the light reference design. The trial field stays white.
    private static Border Card(StackPanel inner){var card=NewCard(inner);System.Windows.Documents.TextElement.SetFontFamily(card,PreviewUi.UiFont);return card;}
    private static Border NewCard(StackPanel inner)=>new(){Child=inner,Background=Brushes.White,BorderBrush=PreviewUi.BorderBrush,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(18),Padding=new Thickness(36,30,36,30),Margin=new Thickness(24),
        HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Color.FromRgb(60,20,25),BlurRadius=24,ShadowDepth=5,Direction=270,Opacity=.07}};
    private static readonly Brush Orange=new SolidColorBrush(Color.FromRgb(192,109,21));
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(16)};
    private readonly SerialInput serial=new();
    private readonly HashSet<string> held=new(), moving=new();
    private readonly List<Result> practiceResults=new(), testResults=new();
    private List<Trial> plan=new();
    private List<Trial> scoredPlan=new(),practicePlan=new();
    private Action? instructionNext,pauseResume;
    private bool greenArmed;
    private Trial Current=>plan[index];
    private int index,seed;
    private bool practice,full,hardware;
    private long epoch,phaseStart,lastTick,markerPressTick;
    private double? responseTime,responsePos;
    private int visiblePresses;
    private double pointer;
    private Button? feedbackNext;
    private TextBlock heading=null!, instruction=null!, secondary=null!;
    private Canvas field=null!;
    private ComboBox ports=null!;
    private TextBlock connection=null!;
    private CheckBox hardwareCheck=null!;
    private StackPanel? menuPanel;
    public MainWindow()
    {
        InitializeComponent();
        ModuleFlow.SetConnectionPause(this,()=>{if(IsActiveTrial())Pause("Console connection interrupted. Reconnect to resume.");});
        ModuleFlow.WatchPower(this,reason=>{if(!closingReview&&!confirming&&IsActiveTrial())Pause(reason);});
        PreviewKeyDown+=OnKeyDown; PreviewKeyUp+=OnKeyUp;
        Closing+=(_,_)=>closingReview=true;
        Deactivated+=(_,_)=>{if(closingReview||confirming)return;held.Clear();moving.Clear();if(IsActiveTrial()&&!hardware)Pause("Window lost focus. The interrupted trial will restart.");};
        Closed+=(_,_)=>{timer.Stop();serial.Dispose();};
        timer.Tick+=(_,_)=>Update();timer.Start();ShowMenu();
    }
    private static TextBlock Txt(string s,double size=16,Brush? brush=null,bool bold=false)
        => new(){Text=s,FontSize=size,Foreground=brush??Ink,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap};
    private static Button Btn(string label,Action action,bool primary=false)
    {
        var b=new Button{Content=label,Padding=new Thickness(20,12,20,12),Margin=new Thickness(0,6,0,6),FontSize=15,Cursor=Cursors.Hand,Foreground=primary?Brushes.White:Ink,Background=primary?ButtonRed:Brushes.White,BorderBrush=primary?ButtonRed:PreviewUi.B("#DCCFCD")};
        var template=new ControlTemplate(typeof(Button));
        var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));border.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});border.SetBinding(Border.BorderBrushProperty,new System.Windows.Data.Binding("BorderBrush"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});border.SetValue(Border.BorderThicknessProperty,new Thickness(1));
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetValue(FrameworkElement.MarginProperty,new Thickness(20,12,20,12));presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);border.AppendChild(presenter);template.VisualTree=border;
        var hover=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};hover.Setters.Add(new Setter(UIElement.OpacityProperty,.82));template.Triggers.Add(hover);
        b.Template=template;b.Click+=(_,_)=>action();return b;
    }
    private void Clear(){Root.Children.Clear();Root.RowDefinitions.Clear();}
    private void ShowMenu()
    {
        if(integrated){Close();return;}
        state=Stage.Menu;held.Clear();moving.Clear();serial.Clear();Clear();
        Root.Background=PageBrush;var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        menuPanel=new StackPanel{Width=580};
        scroll.Content=Card(menuPanel);Root.Children.Add(scroll);
        menuPanel.Children.Add(Txt("Time-Movement Anticipation",32,Ink,true));
        menuPanel.Children.Add(Txt("Standalone module review · 48 scored trials in two phases",16,Muted));
        var info=Txt("Follow the green dot. After it disappears, press GREEN when you think it reaches the second red line. Then adjust the orange marker to the estimated crossing position with GREEN / RED. Confirm with the black AudioLow button.",17);info.Margin=new Thickness(0,25,0,14);menuPanel.Children.Add(info);
        menuPanel.Children.Add(Txt("Keyboard: G = green  ·  R = red  ·  Enter = black confirmation",14,Muted));
        menuPanel.Children.Add(Txt("Esc pauses the trial; no scoring feedback is shown in the test.",14,Muted));
        hardwareCheck=new CheckBox{Content="Use physical console",IsChecked=hardware,Margin=new Thickness(0,24,0,8),FontSize=15};menuPanel.Children.Add(hardwareCheck);
        ports=new ComboBox{ItemsSource=SerialInput.Ports(),MinHeight=34};if(ports.Items.Count>0)ports.SelectedIndex=0;menuPanel.Children.Add(ports);
        menuPanel.Children.Add(Btn("Connect selected port",()=>{if(ports.SelectedItem is string p){serial.Connect(p);hardwareCheck.IsChecked=true;}}));
        connection=Txt(serial.Status,13,Muted);menuPanel.Children.Add(connection);
        menuPanel.Children.Add(Btn("Practice only · 2 timing + 4 combined",()=>Start(true,false),true));
        menuPanel.Children.Add(Btn("Full session · practice + 48 trials (24 + 24)",()=>Start(true,true),true));
        menuPanel.Children.Add(Btn("Close review",Close));
    }
    private void Start(bool isPractice,bool fullSession)
    {
        hardware=hardwareCheck.IsChecked==true;
        if(hardware && !integrated && !serial.Fresh){connection.Text="Connect the controller and wait for the input stream first.";if(integrated)Close();return;}
        if(!hardware)serial.Dispose();
        seed=Random.Shared.Next();full=fullSession;practice=isPractice;scoredInstructions=false;practiceResults.Clear();testResults.Clear();
        scoredPlan.Clear();practicePlan.Clear();
        ShowInstructions("Timing estimation","Watch the moving dot. It may travel in a straight line, along a diagonal, or in a repeating wave. After it vanishes, it keeps moving in exactly the same way. Press GREEN when you estimate it reaches the second line. Try two timing examples first.",()=>LoadPlan(isPractice));
    }
    private void LoadPlan(bool isPractice)
    {
        practice=isPractice;plan=Plan.Create(isPractice?seed^1234567:seed,isPractice);index=0;
        if(isPractice)practicePlan=plan.ToList();else scoredPlan=plan.ToList();
        BuildField();Ready();
    }
    private void BuildField()
    {
        Clear();Root.Background=Brushes.White;Root.RowDefinitions.Add(new(){Height=new GridLength(65)});Root.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});Root.RowDefinitions.Add(new(){Height=new GridLength(94)});
        var top=new Border{Background=Brushes.White};
        heading=Txt("",19,Ink,true);heading.HorizontalAlignment=HorizontalAlignment.Center;heading.VerticalAlignment=VerticalAlignment.Center;top.Child=heading;Root.Children.Add(top);
        field=new Canvas{Width=1000,Height=600,Background=Brushes.White,ClipToBounds=true};
        var view=new Viewbox{Stretch=Stretch.Uniform,Child=field,Margin=new Thickness(20,5,20,5)};Grid.SetRow(view,1);Root.Children.Add(view);
        var bottom=new Border{Background=Brushes.White,Padding=new Thickness(30,12,30,12)};
        var panel=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        instruction=Txt("",19,Ink,true);instruction.TextAlignment=TextAlignment.Center;panel.Children.Add(instruction);
        secondary=Txt("",14,Muted);secondary.TextAlignment=TextAlignment.Center;secondary.Margin=new Thickness(0,5,0,0);panel.Children.Add(secondary);bottom.Child=panel;Grid.SetRow(bottom,2);Root.Children.Add(bottom);
        if(integrated&&full&&practice){panel.Margin=new Thickness(0,0,240,0);ModuleFlow.AddSkip(Root,SkipPractice);}
    }
    private void Ready()
    {
        state=Stage.Ready;phaseStart=Stopwatch.GetTimestamp();responseTime=null;responsePos=null;visiblePresses=0;pointer=0;moving.Clear();
        heading.Text=practice?$"Time-Movement Anticipation  ·  Practice {index+1} of {plan.Count}":"Time-Movement Anticipation";
        instruction.Text=practice?"Get ready":"";secondary.Text="";field.Children.Clear();Focus();
    }
    private bool IsActiveTrial()=>state is Stage.Ready or Stage.Visible or Stage.Timing or Stage.Position or Stage.Feedback or Stage.Gap;
    private double Elapsed(long since,long now)=>Stopwatch.GetElapsedTime(since,now).TotalSeconds;
    private void Update()
    {
        if(confirming)return;
        long now=Stopwatch.GetTimestamp();
        if(state==Stage.Menu){if(hardwareCheck?.IsChecked==true)connection.Text=serial.Status+(serial.Fresh?" · input stream ready":" · awaiting input stream");serial.Clear();return;}
        if(hardware&&IsActiveTrial()&&!serial.Fresh){Pause("Console connection interrupted. Reconnect to resume.");return;}
        while(serial.Take(out var e)){if(hardware&&e!=null)Handle(e.Name,e.Down,e.Tick);}
        now=Stopwatch.GetTimestamp();
        double dt=lastTick==0?0:Math.Clamp(Elapsed(lastTick,now),0,.05);lastTick=now;
        if(state==Stage.Ready&&Elapsed(phaseStart,now)>=1.0&&held.Count==0&&(!hardware||serial.Neutral))
        {state=Stage.Visible;epoch=now;instruction.Text=practice?"Follow the green dot":"";secondary.Text="";Draw(0);}
        else if(state==Stage.Visible||state==Stage.Timing)
        {
            double t=Elapsed(epoch,now);
            if(state==Stage.Visible&&t>=Current.HideSeconds){state=Stage.Timing;instruction.Text=practice?"Press GREEN when you estimate the crossing":"";secondary.Text="";}
            Draw(t);
            if(state==Stage.Timing&&t>=Current.HideSeconds+Limits.TimeDeadlineSeconds)FinishTrial(now);
        }
        else if(state==Stage.Position)
        {
            int dir=(moving.Contains("GREEN")?1:0)-(moving.Contains("RED")?1:0);
            if(!Current.Vertical)dir=-dir; // horizontal trajectory: green moves marker up.
            if(dir!=0)pointer=MarkerMotion.Hold(pointer,dir,Current.MarkerLimit,Elapsed(markerPressTick,now),dt);Draw(0);
            if(Elapsed(phaseStart,now)>=Limits.PositionSeconds)FinishTrial(now);
        }
        else if(state==Stage.Gap&&Elapsed(phaseStart,now)>=0.9)
            Advance();
    }
    private void BeginPosition(long now)
    {
        state=Stage.Position;phaseStart=now;pointer=0;moving.Clear();
        instruction.Text=practice?"Move the marker to the estimated crossing position":"";
        secondary.Text=!practice?"":Current.Vertical?"GREEN: right   ·   RED: left   ·   BLACK: confirm":"GREEN: up   ·   RED: down   ·   BLACK: confirm";
        Draw(0);
    }
    private void Handle(string name,bool down,long tick)
    {
        if(!down){held.Remove(name);moving.Remove(name);if(name=="GREEN"&&greenArmed&&state==Stage.Paused){greenArmed=false;pauseResume?.Invoke();}return;}if(!held.Add(name))return;
        if(state==Stage.Instructions&&name=="GREEN"){NextInstruction();return;}
        if(state==Stage.Feedback&&(name=="AUDIOLOW"||name=="GREEN")){Advance();return;}
        if(state==Stage.Paused&&name=="GREEN"){greenArmed=true;return;}
        if(state==Stage.Visible&&name=="GREEN")visiblePresses++;
        if(state==Stage.Timing && name=="GREEN")
        {
            double t=Elapsed(epoch,tick);
            if(t>=Current.HideSeconds && t<=Current.HideSeconds+Limits.TimeDeadlineSeconds){responseTime=t;if(Current.TimingOnly)FinishTrial(Stopwatch.GetTimestamp());else BeginPosition(Stopwatch.GetTimestamp());}
        }
        else if(state==Stage.Position&&tick>=phaseStart)
        {
            if(name=="AUDIOLOW"){responsePos=pointer;FinishTrial(Stopwatch.GetTimestamp());}
            else if(name=="GREEN"||name=="RED")
            {moving.Add(name);markerPressTick=Stopwatch.GetTimestamp();int sign=name=="GREEN"?1:-1;if(!Current.Vertical)sign=-sign;pointer=MarkerMotion.Tap(pointer,sign,Current.MarkerLimit);Draw(0);}
        }
    }
    private void OnKeyDown(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Escape){e.Handled=true;if(!e.IsRepeat){if(integrated)RequestExit();else if(IsActiveTrial())Pause("Test paused. Resume will restart the current trial.");else if(state==Stage.Menu)Close();else ShowMenu();}return;}
        if(e.Key==Key.P&&Keyboard.Modifiers.HasFlag(ModifierKeys.Control)){e.Handled=true;if(IsActiveTrial())Pause("Operator paused the test.");return;}
        if(hardware||state==Stage.Menu||state==Stage.Results)return;
        if(e.Key==Key.Enter&&state==Stage.Paused){e.Handled=true;if(!e.IsRepeat)pauseResume?.Invoke();return;}
        if(state==Stage.Paused)return;
        if(e.Key==Key.Enter&&state==Stage.Instructions){e.Handled=true;if(!e.IsRepeat)NextInstruction();return;}
        string? key=e.Key switch{Key.G=>"GREEN",Key.R=>"RED",Key.Enter=>"AUDIOLOW",_=>null};
        if(key!=null){e.Handled=true;if(!e.IsRepeat)Handle(key,true,Stopwatch.GetTimestamp());}
    }
    private void OnKeyUp(object sender,KeyEventArgs e)
    {
        if(hardware)return;
        string? key=e.Key switch{Key.G=>"GREEN",Key.R=>"RED",Key.Enter=>"AUDIOLOW",_=>null};
        if(key!=null)Handle(key,false,Stopwatch.GetTimestamp());
    }
    private Point PointAt(double along,double across){var p=Current.ScreenAt(along,across);return new(p.X,p.Y);}
    private void Line(Point a,Point b,Brush brush,double thickness=2)
    {
        field.Children.Add(new System.Windows.Shapes.Line{X1=a.X,Y1=a.Y,X2=b.X,Y2=b.Y,Stroke=brush,StrokeThickness=thickness,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});
    }
    private void Dot(Point p,Brush fill,double size)
    {
        var shape=new Ellipse{Width=size,Height=size,Fill=fill};Canvas.SetLeft(shape,p.X-size/2);Canvas.SetTop(shape,p.Y-size/2);field.Children.Add(shape);
    }
    private void Marker(double offset)
    {
        double along=Current.Along(1);Point p=PointAt(along,offset);
        double side=-Current.Direction*25;
        Point q1=PointAt(along+side,offset-9),q2=PointAt(along+side,offset+9);
        field.Children.Add(new Polygon{Points=new PointCollection{p,q1,q2},Fill=Orange});
    }
    private void Draw(double t)
    {
        field.Children.Clear();field.RenderTransform=Transform.Identity;field.ClipToBounds=true;
        if(state==Stage.Visible)
        {
            double f=Math.Clamp(t/Current.CrossingSeconds,0,Current.HideFraction);
            Dot(PointAt(Current.Along(f),Current.Across(f)),Green,14);return;
        }
        Line(PointAt(Current.Along(Current.HideFraction),-Current.LineLimit),PointAt(Current.Along(Current.HideFraction),Current.LineLimit),Red,3);
        Line(PointAt(Current.Along(1),-Current.LineLimit),PointAt(Current.Along(1),Current.LineLimit),Red,3);
        if(state==Stage.Feedback)
        {
            // Show the observed and extrapolated trajectory only during guided practice.
            // Split exactly at the disappearance line and stop exactly
            // at the target crossing; no extra segment after the target.
            const int visibleSamples=120,hiddenSamples=48;
            void DrawSegment(double a,double b,Brush brush)
                =>Line(PointAt(Current.Along(a),Current.Across(a)),PointAt(Current.Along(b),Current.Across(b)),brush,1.5);
            for(int i=1;i<=visibleSamples;i++)
                DrawSegment(Current.HideFraction*(i-1)/visibleSamples,Current.HideFraction*i/visibleSamples,Green);
            for(int i=1;i<=hiddenSamples;i++)
            {
                if(i%3==0&&i!=hiddenSamples)continue;
                double a=Current.HideFraction+(1-Current.HideFraction)*(i-1)/hiddenSamples;
                double b=Current.HideFraction+(1-Current.HideFraction)*i/hiddenSamples;
                DrawSegment(a,b,Muted);
            }
            Dot(PointAt(Current.Along(1),Current.TruePosition),Green,20);
            if(responseTime.HasValue)
            {
                double f=responseTime.Value/Current.CrossingSeconds;
                Point estimated=PointAt(Current.Along(f),Current.Across(f));
                // A late prediction can lie beyond the canvas. Zoom only the
                // feedback view so the orange predicted dot remains visible.
                double scale=Math.Min(1,Math.Min(465/Math.Max(465,Math.Abs(estimated.X-500)),265/Math.Max(265,Math.Abs(estimated.Y-300))));
                if(scale<1){field.ClipToBounds=false;field.RenderTransform=new ScaleTransform(scale,scale,500,300);}
                Dot(estimated,Orange,14);
            }
        }
        if(state==Stage.Position||(state==Stage.Feedback&&!Current.TimingOnly&&responsePos.HasValue))Marker(pointer);
    }
    private void FinishTrial(long now)
    {
        var result=Plan.Score(Current,responseTime,responsePos,visiblePresses);
        (practice?practiceResults:testResults).Add(result);
        if(!practice)SaveProgress();
        phaseStart=now;state=practice?Stage.Feedback:Stage.Gap;
        if(practice)
        {
            instruction.Text="Practice feedback — press BLACK or GREEN to continue";
            secondary.Text=$"Timing: {(result.TimeErrorS is double te?$"{Math.Abs(te):0.00} s {(te<0?"early":te>0?"late":"difference")}":"No response")}";
            if(responseTime.HasValue)secondary.Text+="  ·  Green dot = actual crossing; orange dot = ball at your GREEN press.";
            if(!Current.TimingOnly)secondary.Text+=$"  ·  Position difference: {(result.PositionError is double pe?$"{Math.Abs(pe):0} units":"No response")}";
            Draw(0);
            // Keyboard Enter / black console button or actual on-screen Next.
            var next=Btn("Next",()=>{if(state==Stage.Feedback)Advance();},true);
            next.Width=122;next.HorizontalAlignment=HorizontalAlignment.Right;next.VerticalAlignment=VerticalAlignment.Center;
            next.Margin=new Thickness(0,0,24,0);Grid.SetRow(next,2);Root.Children.Add(next);feedbackNext=next;
        }
        else{field.Children.Clear();instruction.Text="";secondary.Text="";}
    }
    private void Advance()
    {
        if(feedbackNext!=null){Root.Children.Remove(feedbackNext);feedbackNext=null;}
        if(++index<plan.Count)
        {
            if(practice&&index==2)
            {
                ShowInstructions("Movement estimation","Now estimate both the crossing time and the crossing position. After GREEN registers the time, tap GREEN / RED for small adjustments or hold a button for smooth movement along the target line. Press BLACK to confirm the position.",()=>{BuildField();Ready();});return;
            }
            if(!practice&&index==Limits.PhaseTrials)
            {
                ShowInstructions("Part 2: time and position","The next 24 trials ask for both. First press GREEN for the crossing time. Then move the marker with GREEN / RED to the crossing position and confirm with BLACK. No feedback will be displayed.",()=>{BuildField();Ready();});return;
            }
            Ready();return;
        }
        if(practice&&full){ShowPracticeTransition();return;}
        ShowResults();
    }
    private void SkipPractice()
    {
        if(!full||!practice||scoredInstructions)return;
        ModuleFlow.MarkSkip(this);ShowPracticeTransition();
    }
    private void RequestExit()
    {
        if(!integrated){ShowMenu();return;}
        if(IsActiveTrial())Pause("Operator requested a pause.");
        confirming=true;try
        {
            if(state==Stage.Instructions){if(ModuleFlow.ConfirmEnd(this))Close();}
            else if(practice&&!scoredInstructions)
            {
                if(ModuleFlow.ConfirmPracticeExit(this))Start(true,full);
            }
            else if(ModuleFlow.ConfirmEnd(this))ShowResults();
        }finally{confirming=false;}
    }
    private void ShowPracticeTransition()
    {
        scoredInstructions=true;
        ShowInstructions("Part 1: time only","There are 48 scored trials in two parts. In the first 24 trials only press GREEN when you estimate the dot reaches the second line. No feedback will be displayed.",()=>LoadPlan(false));
    }
    private void ShowInstructions(string title,string body,Action next)
    {
        state=Stage.Instructions;instructionNext=next;Clear();var stack=Center();
        stack.Children.Add(Txt("Time-Movement Anticipation",17,Muted,true));
        var h=Txt(title,32,Ink,true);h.Margin=new Thickness(0,16,0,14);stack.Children.Add(h);
        var info=Txt(body,22);info.Margin=new Thickness(0,0,0,22);stack.Children.Add(info);
        stack.Children.Add(Btn("Next",NextInstruction,true));stack.Children.Add(Txt(hardware?"Press the green button to enter.":"Press Enter to continue.",14,Muted));
        if(!integrated)stack.Children.Add(Btn("Back",RequestExit));
        if(integrated)stack.Children.Add(Btn("End session",()=>{if(ModuleFlow.ConfirmEnd(this))Close();}));
        if(integrated&&full&&practice&&!scoredInstructions)stack.Children.Add(ModuleFlow.SkipButton(SkipPractice));
    }
    private void NextInstruction()
    {
        if(state!=Stage.Instructions||instructionNext==null)return;
        if(hardware&&!serial.Fresh)return;
        var next=instructionNext;instructionNext=null;next();
    }
    private StackPanel Center()
    {
        Root.Background=PageBrush;var stack=new StackPanel{Width=800};var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=Card(stack)};Root.Children.Add(scroll);return stack;
    }
    private void Pause(string message)
    {
        bool completed=state is Stage.Feedback or Stage.Gap;
        state=Stage.Paused;held.Clear();moving.Clear();serial.Clear();Clear();var stack=Center();
        stack.Children.Add(Txt("Session paused",30,Ink,true));stack.Children.Add(Txt(message,17,Muted));
        var status=Txt("",14,Red);stack.Children.Add(status);
        void Resume()
        {
            if(state!=Stage.Paused)return;
            if(hardware&&(!serial.Fresh||!serial.Neutral)){status.Text="Reconnect and verify the console, then release all controls.";return;}
            held.Clear();moving.Clear();serial.Clear();BuildField();if(completed)Advance();else Ready();
        }
        pauseResume=Resume;ModuleFlow.SetConnectionResume(this,Resume);stack.Children.Add(Btn("Resume",Resume,true));
        stack.Children.Add(Txt(hardware?"Press the green button to resume.":"Press Enter to resume.",14,Muted));
        stack.Children.Add(Btn("End session",integrated?RequestExit:ShowResults));
        if(integrated&&full&&practice&&!scoredInstructions)stack.Children.Add(ModuleFlow.SkipButton(SkipPractice));
    }
    private void ShowResults()
    {
        state=Stage.Results;if(integrated){Close();return;}Clear();var stack=Center();
        stack.Children.Add(Txt("Session review",30,Ink,true));
        var rows=practice?practiceResults:testResults;
        stack.Children.Add(Txt(!practice?$"Scored trials: {testResults.Count} / {Limits.ScoredTrials}":$"Practice trials: {practiceResults.Count} / 6",17,Muted));
        int complete=rows.Count(r=>r.Status=="Complete");
        stack.Children.Add(Txt($"Complete responses: {complete} of {rows.Count}",18));
        var times=rows.Where(r=>r.TimeErrorS.HasValue).Select(r=>Math.Abs(r.TimeErrorS!.Value)).ToArray();
        var pos=rows.Where(r=>r.PositionError.HasValue).Select(r=>Math.Abs(r.PositionError!.Value)).ToArray();
        stack.Children.Add(Txt("Mean absolute time deviation: "+(times.Length>0?$"{times.Average():0.000} s":"Not available"),18));
        stack.Children.Add(Txt("Mean absolute position deviation: "+(pos.Length>0?$"{pos.Average():0.0} design units":"Not available"),18));
        double? mdt=Plan.MedianAbsolute(rows.Select(r=>r.TimeErrorS)),mdd=Plan.MedianAbsolute(rows.Select(r=>r.PositionError));
        stack.Children.Add(Txt($"Median absolute time deviation: {(mdt.HasValue?$"{mdt.Value:0.000} s":"Not available")}",18));
        stack.Children.Add(Txt($"Median absolute position deviation: {(mdd.HasValue?$"{mdd.Value:0.0} design units":"Not available")}",18));
        stack.Children.Add(Txt("Raw review metrics only; no validated norms or grades.",14,Muted));
        stack.Children.Add(Btn("Export review data (JSON)",Export,true));stack.Children.Add(Btn("Return to setup",ShowMenu));stack.Children.Add(Btn("Close review",Close));
    }
    private void Export()
    {
        var dialog=new SaveFileDialog{FileName="ZBA-review-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"),Filter="JSON data (*.json)|*.json",DefaultExt=".json"};
        if(dialog.ShowDialog()!=true)return;
        try{File.WriteAllText(dialog.FileName,JsonSerializer.Serialize(new{version="zba-review-v8",seed,input=hardware?"Serial host arrival":"Keyboard host clock",positionUnit="1000 x 600 design canvas units",practicePlan,scoredPlan,practice=practiceResults,test=testResults,metrics=new{medianTimeS=Plan.MedianAbsolute(testResults.Select(r=>r.TimeErrorS)),medianPosition=Plan.MedianAbsolute(testResults.Select(r=>r.PositionError))},complete=testResults.Count==48},new JsonSerializerOptions{WriteIndented=true}));}
        catch(Exception ex){ThemedDialog.Info(this,"Export failed","Could not export: "+ex.Message);}
    }
}
