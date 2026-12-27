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
namespace CogReview;
public partial class MainWindow : Window
{
    private bool integrated,closingReview,confirming,initialInstructions;
    private ModuleCheckpoint? checkpoint;
    private bool resumed;
    private int resumedAt;
    internal void BeginIntegrated(bool fullSession,bool console,ModuleCheckpoint? progress=null)
    {
        integrated=true;useHardware.IsChecked=console;checkpoint=progress;
        Loaded+=(_,_)=>{if(checkpoint?.Resume is string saved&&fullSession&&ResumeSetup(saved))return;Start(!fullSession);};
    }
    private sealed record Saved(int Seed,List<Response> Results);
    private void SaveProgress()
    {
        if(checkpoint is null||mode!=Mode.Scored)return;
        checkpoint.Save(JsonSerializer.Serialize(new Saved(seed,scored)));
    }
    // Continues the scored test from the last saved item. The item that was running is shown again and flagged.
    private bool ResumeSetup(string json)
    {
        hardware=useHardware.IsChecked==true;
        try
        {
            var saved=JsonSerializer.Deserialize<Saved>(json);
            string path=Path.Combine(AppContext.BaseDirectory,"review-rules.json");
            rules=JsonSerializer.Deserialize<Rules>(File.ReadAllText(path))??throw new InvalidDataException("Missing rules.");rules.Validate();
            if(saved is null)return false;
            seed=saved.Seed;plan=Generator.Create(seed);
            if(saved.Results.Count>=plan.Scored.Length)return false;
            for(int i=0;i<saved.Results.Count;i++)if(saved.Results[i].Number!=plan.Scored[i].Number)return false;
            scored.Clear();scored.AddRange(saved.Results);
        }
        catch(Exception){return false;}
        if(!hardware)serial.Dispose();
        practiceOnly=false;practice.Clear();held.Clear();serial.Clear();
        resumed=true;resumedAt=scored.Count;mode=Mode.Scored;
        Instructions();
        return true;
    }
    internal ReviewModuleResult CaptureIntegrated()
    {
        bool done=stage==Stage.Results&&(practiceOnly?practice.Count==10:scored.Count==200);
        var m=Scoring.Calculate(scored,rules);
        return ReviewModuleResult.Create("COG",done,practiceOnly?$"Practice correct {practice.Count(x=>x.Correct)}/{practice.Count}":$"Correct {m.Correct}/200; accuracy {m.Accuracy:0.0}%",new{
            version="cog-review-v2",resumed,resumedAtItem=resumed?resumedAt+1:0,seed,practice,scored,metrics=practiceOnly?null:m,rules,completed=done
        });
    }
    private bool resumeArmed;
    private Action? resumeAction;
    private enum Stage { Menu, GuideScan, GuideAnswer, GuideFeedback, Practice, PracticeFeedback, Instructions, AwaitFrame, Scored, Paused, Results }
    private enum Mode { Guided, Practice, Scored }
    private Stage stage=Stage.Menu;
    private Mode mode;
    private Plan plan=null!;
    private Rules rules=new();
    private readonly SerialInput serial=new();
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(15)};
    private readonly HashSet<string> held=new();
    private readonly List<Response> practice=new(),scored=new();
    private bool hardware,practiceOnly;
    private int index,seed,restarts,guideHighlight;
    private long onset,phaseStart;
    // Menu, instruction, pause and result screens use the light reference design. Item screens (stimulus) stay black.
    private bool lightUi;
    private static readonly Brush LightInk=PreviewUi.Ink,LightMuted=PreviewUi.Muted,DarkInk=Brushes.White,DarkMuted=new SolidColorBrush(Color.FromRgb(159,170,183)),
        PageBrush=PreviewUi.Canvas,LineBrush=PreviewUi.B("#DCCFCD"),LightGood=PreviewUi.B("#14633F"),DarkGood=new SolidColorBrush(Color.FromRgb(78,203,133)),LightWarn=PreviewUi.B("#7A4E00");
    private Brush Ink=>lightUi?LightInk:DarkInk;
    private Brush Muted=>lightUi?LightMuted:DarkMuted;
    private Brush Good=>lightUi?LightGood:DarkGood;
    private Brush Warn=>lightUi?LightWarn:Brushes.Orange;
    private readonly Brush Red=new SolidColorBrush(Color.FromRgb(179,22,45));
    private StimulusView view=null!;
    private TextBlock header=null!,footer=null!,status=null!;
    private ComboBox ports=null!;
    private CheckBox useHardware=null!;
    private Trial Current=>mode==Mode.Guided?plan.Guided[index]:mode==Mode.Practice?plan.Practice[index]:plan.Scored[index];
    public MainWindow()
    {
        InitializeComponent();
        ModuleFlow.SetConnectionPause(this,()=>{if(IsTrial())Pause("Console connection interrupted. Reconnect to resume.");});
        ModuleFlow.WatchPower(this,reason=>{if(!closingReview&&!confirming&&IsTrial())Pause(reason);});
        PreviewKeyDown+=KeyDownHandler;PreviewKeyUp+=KeyUpHandler;
        Closing+=(_,_)=>closingReview=true;
        Deactivated+=(_,_)=>{if(closingReview||confirming)return;held.Clear();if(IsTrial()&&!hardware)Pause("Window lost focus.");};
        Closed+=(_,_)=>{timer.Stop();CompositionTarget.Rendering-=OnFrame;serial.Dispose();};
        CompositionTarget.Rendering+=OnFrame;timer.Tick+=(_,_)=>Tick();timer.Start();Menu();
    }
    private TextBlock Text(string value,double size=16,Brush? color=null,bool bold=false)=>new(){Text=value,FontSize=size,Foreground=color??Ink,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,5)};
    private Button Button(string label,Action action,bool primary=false)
    {
        var b=new Button{Content=label,FontSize=15,FontWeight=FontWeights.SemiBold,Foreground=primary?Brushes.White:Ink,Background=primary?Red:lightUi?Brushes.White:new SolidColorBrush(Color.FromRgb(32,35,40)),BorderBrush=lightUi?LineBrush:new SolidColorBrush(Color.FromRgb(69,73,78)),Margin=new Thickness(0,5,0,5),Cursor=Cursors.Hand};
        var tpl=new ControlTemplate(typeof(Button));var border=new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));
        border.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        border.SetBinding(Border.BorderBrushProperty,new System.Windows.Data.Binding("BorderBrush"){RelativeSource=new(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        border.SetValue(Border.BorderThicknessProperty,new Thickness(1));
        var content=new FrameworkElementFactory(typeof(ContentPresenter));content.SetValue(FrameworkElement.MarginProperty,new Thickness(18,12,18,12));content.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);border.AppendChild(content);tpl.VisualTree=border;
        var hover=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};hover.Setters.Add(new Setter(UIElement.OpacityProperty,.8));tpl.Triggers.Add(hover);b.Template=tpl;
        b.Click+=(_,_)=>action();return b;
    }
    private void ResetRoot(){Root.Children.Clear();Root.RowDefinitions.Clear();}
    private StackPanel Center(double width=800)
    {
        ResetRoot();lightUi=true;Root.Background=PageBrush;var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        var panel=new StackPanel{Width=width};
        var card=new Border{Child=panel,Background=Brushes.White,BorderBrush=PreviewUi.BorderBrush,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(18),Padding=new Thickness(36,30,36,30),Margin=new Thickness(24),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Color.FromRgb(60,20,25),BlurRadius=24,ShadowDepth=5,Direction=270,Opacity=.07}};
        scroll.Content=card;Root.Children.Add(scroll);return panel;
    }
    private void Menu()
    {
        if(integrated){Close();return;}
        stage=Stage.Menu;held.Clear();serial.Clear();
        var p=Center();p.Children.Add(Text("Cognitrone",34,Ink,true));
        p.Children.Add(Text("Visual comparison • standalone review",16,Muted));
        p.Children.Add(Text("Compare the lower figure with the four upper figures. GREEN means a match; RED means no match. Work as quickly and accurately as possible.",18));
        p.Children.Add(Text("Keyboard: G = match, R = no match. Esc pauses.",14,Muted));
        p.Children.Add(Text("Practice: 2 guided examples + 10 items  |  Full test: 2 guided examples + 200 scored items",15,Muted));
        useHardware=new CheckBox{Content="Use physical console",Foreground=Ink,IsChecked=hardware,FontSize=15,Margin=new Thickness(0,16,0,6)};p.Children.Add(useHardware);
        ports=new ComboBox{ItemsSource=SerialInput.Ports(),MinHeight=34};if(ports.Items.Count>0)ports.SelectedIndex=0;p.Children.Add(ports);
        p.Children.Add(Button("Connect selected port",()=>{if(ports.SelectedItem is string port){serial.Connect(port);useHardware.IsChecked=true;}}));
        status=Text("",14,Muted);p.Children.Add(status);
        p.Children.Add(Button("Practice only",()=>Start(true)));
        p.Children.Add(Button("Start full test session",()=>Start(false),true));
        p.Children.Add(Button("Close",Close));
    }
    private void Start(bool only)
    {
        hardware=useHardware.IsChecked==true;
        if(hardware&&!integrated&&(!serial.Fresh||!serial.Neutral)){ThemedDialog.Info(this,"Psychomotor Testing","Connect the console, release all controls and wait for its input stream.");if(integrated)Close();return;}
        if(!hardware)serial.Dispose();
        try
        {
            string path=Path.Combine(AppContext.BaseDirectory,"review-rules.json");
            rules=JsonSerializer.Deserialize<Rules>(File.ReadAllText(path))??throw new InvalidDataException("Missing rules.");rules.Validate();
            seed=Random.Shared.Next();plan=Generator.Create(seed);
        }
        catch(Exception){ThemedDialog.Info(this,"Cognitrone","Could not load the test rules.");if(integrated)Close();return;}
        practiceOnly=only;practice.Clear();scored.Clear();held.Clear();serial.Clear();
        mode=Mode.Guided;index=0;GuideInstructions();
    }
    private void GuideInstructions()
    {
        initialInstructions=true;stage=Stage.Instructions;phaseStart=Stopwatch.GetTimestamp();held.Clear();serial.Clear();
        var p=Center(800);p.Children.Add(Text("Cognitrone",34,Ink,true));
        p.Children.Add(Text("Compare the lower figure with the four upper figures.",23));
        p.Children.Add(Text("GREEN — at least one matches.   RED — none matches.",20,Muted));
        p.Children.Add(Button("Start guided examples",()=>{initialInstructions=false;mode=Mode.Guided;index=0;BuildTrialScreen();StartGuide();},true));
        if(integrated&&!practiceOnly)p.Children.Add(ModuleFlow.SkipButton(SkipPractice));
        p.Children.Add(Button("End session",()=>{if(ModuleFlow.ConfirmEnd(this))Results();}));
    }
    private void SkipPractice()
    {
        if(practiceOnly||mode==Mode.Scored)return;
        ModuleFlow.MarkSkip(this);initialInstructions=false;Instructions();
    }
    private void RequestExit()
    {
        if(!integrated){Menu();return;}
        if(IsTrial())Pause("Operator requested a pause.");
        confirming=true;try
        {
            if(stage==Stage.Instructions){if(ModuleFlow.ConfirmEnd(this))Close();}
            else if(mode!=Mode.Scored)
            {
                if(ModuleFlow.ConfirmPracticeExit(this)){practice.Clear();index=0;mode=Mode.Guided;GuideInstructions();}
            }
            else if(ModuleFlow.ConfirmEnd(this))Results();
        }finally{confirming=false;}
    }
    private void BuildTrialScreen()
    {
        ResetRoot();lightUi=false;Root.Background=Brushes.Black;Root.RowDefinitions.Add(new(){Height=new GridLength(85)});Root.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});Root.RowDefinitions.Add(new(){Height=new GridLength(85)});
        header=Text("",20,Ink,true);header.HorizontalAlignment=HorizontalAlignment.Center;header.VerticalAlignment=VerticalAlignment.Center;header.TextAlignment=TextAlignment.Center;Root.Children.Add(header);
        view=new StimulusView();Grid.SetRow(view,1);Root.Children.Add(view);
        footer=Text("",19,Muted);footer.HorizontalAlignment=HorizontalAlignment.Center;footer.VerticalAlignment=VerticalAlignment.Center;footer.TextAlignment=TextAlignment.Center;Grid.SetRow(footer,2);Root.Children.Add(footer);
        if(integrated&&!practiceOnly&&mode!=Mode.Scored){footer.Margin=new Thickness(0,0,270,0);ModuleFlow.AddSkip(Root,SkipPractice);}
        Focus();
    }
    private void Display(int highlight=-1){view.Item=Current;view.Highlight=highlight;view.Refresh();}
    private void StartGuide()
    {
        stage=Stage.GuideScan;onset=0;guideHighlight=0;phaseStart=Stopwatch.GetTimestamp();
        header.Text=$"Guided example {index+1} of 2";footer.Foreground=Muted;
        GuideHighlightText();Display(0);
    }
    private void GuideHighlightText()
    {
        footer.Text=$"Compare figure {guideHighlight+1}: {(Current.MatchIndex==guideHighlight?"same shape":"different shape")}.";
    }
    private void AfterGuided()
    {
        if(practiceOnly){mode=Mode.Practice;index=0;restarts=0;Prepare();}
        else Instructions();
    }
    private void Prepare()
    {
        stage=Stage.AwaitFrame;onset=0;phaseStart=Stopwatch.GetTimestamp();
        if(mode==Mode.Scored){header.Text="";footer.Text="";}
        else{header.Text=$"Practice {index+1} of 10";footer.Foreground=Muted;footer.Text="GREEN — match     •     RED — no match";}
        Display();
    }
    private void OnFrame(object? sender,EventArgs args)
    {
        if(stage!=Stage.AwaitFrame || (hardware&&!serial.Fresh))return;
        onset=Stopwatch.GetTimestamp();stage=mode==Mode.Practice?Stage.Practice:Stage.Scored;
    }
    private double Seconds(long start,long end)=>Stopwatch.GetElapsedTime(start,end).TotalSeconds;
    private bool IsTrial()=>stage is Stage.GuideScan or Stage.GuideAnswer or Stage.GuideFeedback or Stage.Practice or Stage.PracticeFeedback or Stage.AwaitFrame or Stage.Scored;
    private void Tick()
    {
        if(confirming)return;
        long now=Stopwatch.GetTimestamp();
        if(stage==Stage.Menu){status.Text=serial.Status+(serial.Fresh?" • stream ready":"");serial.Clear();return;}
        if(hardware&&IsTrial()&&!serial.Fresh){Pause("Console connection interrupted. Reconnect to resume.");return;}
        while(serial.Take(out var e))
            if(hardware&&e!=null)Input(e.Name,e.Down,e.Tick);
        if(stage==Stage.GuideScan&&Seconds(phaseStart,now)>=1.05)
        {
            if(++guideHighlight<4){phaseStart=now;GuideHighlightText();Display(guideHighlight);}
            else
            {
                stage=Stage.GuideAnswer;phaseStart=now;
                Display(Current.Match?Current.MatchIndex:-1);
                footer.Text=Current.Match?"A figure matches. Press GREEN.":"None of the figures matches. Press RED.";
            }
        }
        else if(stage==Stage.GuideFeedback&&Seconds(phaseStart,now)>=.25&&Neutral())
        {
            if(index==0){index=1;StartGuide();}
            else AfterGuided();
        }
        else if((stage==Stage.Practice||stage==Stage.Scored)&&onset>0&&Seconds(onset,now)>=rules.TimeoutSeconds)Complete(null,null);
        else if(stage==Stage.PracticeFeedback&&Seconds(phaseStart,now)>=1.0&&Neutral())Next();
    }
    private bool Neutral()=>held.Count==0&&(!hardware||serial.Neutral);
    private void Input(string name,bool down,long tick)
    {
        if(name is not ("GREEN" or "RED"))return;
        if(!down){held.Remove(name);if(name=="GREEN"&&stage==Stage.Paused&&resumeArmed){resumeArmed=false;resumeAction?.Invoke();}return;}
        if(!held.Add(name))return;
        if(stage==Stage.Paused){if(name=="GREEN")resumeArmed=true;return;}
        bool answer=name=="GREEN";
        if(stage==Stage.GuideAnswer&&tick>=phaseStart)
        {
            if(answer!=Current.Match){footer.Foreground=Brushes.Orange;footer.Text=Current.Match?"Try again — the figures match. Press GREEN.":"Try again — no figure matches. Press RED.";return;}
            stage=Stage.GuideFeedback;phaseStart=Stopwatch.GetTimestamp();footer.Foreground=Muted;footer.Text="";
            return;
        }
        if(stage==Stage.Instructions&&answer&&tick>=phaseStart&&initialInstructions){initialInstructions=false;mode=Mode.Guided;index=0;BuildTrialScreen();StartGuide();return;}
        if(stage==Stage.Instructions&&answer&&tick>=phaseStart&&!practiceOnly)
        {
            BeginScored();return;
        }
        if(stage is not (Stage.Practice or Stage.Scored)||onset==0||tick<onset)return;
        double rt=Seconds(onset,tick);
        if(rt>=rules.TimeoutSeconds)Complete(null,null);else Complete(answer,rt);
    }
    private void KeyDownHandler(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Escape)
        {
            e.Handled=true;
            if(integrated){if(!e.IsRepeat)RequestExit();return;}
            if(IsTrial())Pause("Session paused.");
            else if(stage==Stage.Menu)Close();
            return;
        }
        if(e.Key==Key.P&&Keyboard.Modifiers.HasFlag(ModifierKeys.Control)){e.Handled=true;if(IsTrial())Pause("Operator paused the test.");return;}
        if(e.Key==Key.Enter&&initialInstructions&&stage==Stage.Instructions){e.Handled=true;if(!e.IsRepeat){initialInstructions=false;mode=Mode.Guided;index=0;BuildTrialScreen();StartGuide();}return;}
        if(e.Key==Key.Enter&&stage==Stage.Instructions&&!practiceOnly){e.Handled=true;if(!e.IsRepeat)BeginScored();return;}
        if(e.Key==Key.Enter&&stage==Stage.Paused&&!hardware){e.Handled=true;if(!e.IsRepeat)resumeAction?.Invoke();return;}
        string? name=e.Key switch{Key.G=>"GREEN",Key.R=>"RED",_=>null};
        if(name==null||hardware||stage==Stage.Menu||stage==Stage.Results||stage==Stage.Paused)return;
        e.Handled=true;if(!e.IsRepeat)Input(name,true,Stopwatch.GetTimestamp());
    }
    private void KeyUpHandler(object sender,KeyEventArgs e)
    {
        if(hardware)return;
        if(e.Key==Key.G)Input("GREEN",false,Stopwatch.GetTimestamp());
        if(e.Key==Key.R)Input("RED",false,Stopwatch.GetTimestamp());
    }
    private void Complete(bool? answer,double? rt)
    {
        var row=Response.Create(Current,answer,rt,restarts);onset=0;
        if(mode==Mode.Practice)
        {
            practice.Add(row);stage=Stage.PracticeFeedback;phaseStart=Stopwatch.GetTimestamp();
            footer.Foreground=row.Correct?Good:Brushes.Orange;
            footer.Text=row.Correct?"Correct":$"{(answer.HasValue?"Incorrect":"Time expired")} — {(Current.Match?"GREEN (match)":"RED (no match)")}";
            Display(Current.MatchIndex);
        }
        else
        {
            scored.Add(row);if(index+1==plan.Scored.Length){Results();return;}
            index++;restarts=0;SaveProgress();Prepare();
        }
    }
    private void Next()
    {
        if(++index<plan.Practice.Length){restarts=0;Prepare();return;}
        Instructions();
    }
    private void Instructions()
    {
        initialInstructions=false;stage=Stage.Instructions;phaseStart=Stopwatch.GetTimestamp();held.Clear();serial.Clear();
        var p=Center(800);
        if(practiceOnly)
        {
            int correct=practice.Count(x=>x.Correct);
            p.Children.Add(Text("Practice complete",32,Ink,true));
            p.Children.Add(Text($"{correct} / 10 correct",21,correct==10?Good:Muted,true));
            p.Children.Add(Text("Practice results do not count towards the scored session.",16,Muted));
            p.Children.Add(Button("Repeat practice",()=>{practice.Clear();seed=Random.Shared.Next();plan=Generator.Create(seed);mode=Mode.Guided;index=0;restarts=0;BuildTrialScreen();StartGuide();}));
            p.Children.Add(Button("View practice results",Results,true));
        }
        else
        {
            p.Children.Add(Text("Cognitrone",35,Ink,true));p.Children.Add(Text("Test instructions",25,Ink,true));
            p.Children.Add(Text("Compare the lower figure with the four upper figures. Press GREEN if it matches any of them; press RED if it matches none.",22));
            p.Children.Add(Text("Work quickly and accurately. The test contains 200 items. No answers, highlighting or score will be displayed during the test.",17,Muted));
            if(resumed)p.Children.Add(Text($"The test continues from item {scored.Count+1} of {plan.Scored.Length}.",16,Muted));
            p.Children.Add(Button("Start test",BeginScored,true));
            p.Children.Add(Text(hardware?"Press the green button to enter.":"Press G or Enter to begin.",14,Muted));
        }
        if(!integrated)p.Children.Add(Button("Back",RequestExit));
        if(integrated)p.Children.Add(Button("End session",()=>{if(ModuleFlow.ConfirmEnd(this))Close();}));
    }
    private void BeginScored()
    {
        if(practiceOnly||stage!=Stage.Instructions)return;
        if(hardware&&!serial.Fresh){ThemedDialog.Info(this,"Psychomotor Testing","Console connection is not ready.");return;}
        mode=Mode.Scored;index=scored.Count;restarts=resumed?1:0;BuildTrialScreen();Prepare();
    }
    private void Pause(string reason)
    {
        bool committed=stage is Stage.PracticeFeedback or Stage.GuideFeedback;
        stage=Stage.Paused;onset=0;held.Clear();serial.Clear();
        var p=Center();p.Children.Add(Text("Session paused",32,Ink,true));p.Children.Add(Text(reason+" Completed responses are preserved.",18));
        p.Children.Add(Text(committed?"Resume will continue to the next item.":"Resume will restart the interrupted item; its previous exposure will be flagged.",15,Muted));
        var notice=Text("",15,Warn);p.Children.Add(notice);
        void Resume()
        {
            if(stage!=Stage.Paused)return;
            if(hardware&&(!serial.Fresh||!serial.Neutral)){notice.Text="Reconnect and verify the console, then release all controls.";return;}
            held.Clear();serial.Clear();
            if(mode==Mode.Guided)
            {
                if(committed&&index==1){BuildTrialScreen();AfterGuided();}
                else{if(committed)index++;BuildTrialScreen();StartGuide();}
            }
            else if(mode==Mode.Practice&&committed){BuildTrialScreen();Next();}
            else{restarts++;BuildTrialScreen();Prepare();}
        }
        resumeArmed=false;resumeAction=Resume;ModuleFlow.SetConnectionResume(this,Resume);p.Children.Add(Button("Resume",Resume,true));
        p.Children.Add(Text(hardware?"Press the green button to resume.":"Press Enter to resume.",14,Muted));
        p.Children.Add(Button("End review",integrated?RequestExit:Results));
        if(integrated&&!practiceOnly&&mode!=Mode.Scored)p.Children.Add(ModuleFlow.SkipButton(SkipPractice));
    }
    private string F(double? n,string suffix="")=>n.HasValue?$"{n.Value:0.00}{suffix}":"—";
    private void Results()
    {
        stage=Stage.Results;if(integrated){Close();return;}var p=Center(760);p.Children.Add(Text("Cognitrone — review results",30,Ink,true));
        if(mode!=Mode.Scored)
        {
            p.Children.Add(Text($"Practice: {practice.Count(x=>x.Correct)} correct / {practice.Count} completed",20));
            p.Children.Add(Text("Guide and practice do not contribute to the scored result.",15,Muted));
        }
        else
        {
            var m=Scoring.Calculate(scored,rules);
            p.Children.Add(Text($"{m.Correct} / 200   •   {m.Accuracy:0.0}% accuracy",28,Ink,true));
            var cogScore=m.Completed==200?PsychomotorTesting.Core.Scoring.CogScoring.Score(m.Hits,m.CorrectRejections):null;
            p.Children.Add(Text(cogScore is double cogValue?$"Score: {PsychomotorTesting.Core.Scoring.Grades.Round2(cogValue):0.00} %  |  Grade {PsychomotorTesting.Core.Scoring.Grades.Lookup(cogValue).Grade}  |  {m.Completed}/200 items completed":$"{m.Completed}/200 items completed",19,Muted));
            p.Children.Add(Text(m.SpeedComment,19,m.SpeedInterpretable?Ink:Warn,true));
            p.Children.Add(Text($"Matching: {m.Hits}/80   •   Non-matching: {m.CorrectRejections}/120\nIncorrect rejection: {m.IncorrectRejections}   •   False alarm: {m.FalseAlarms}   •   Omitted: {m.Omitted}\nWorking time: {m.WorkingMinutes:0.00} min   •   Mean: {F(m.MeanSeconds," s")}\nCorrect match mean: {F(m.MeanHitSeconds," s")}   •   Correct non-match mean: {F(m.MeanRejectionSeconds," s")}\nMedian: {F(m.MedianSeconds," s")}   •   SD: {F(m.StdDevSeconds," s")}\nAbove {rules.SlowSeconds:0.##} s: {m.Slow} ({F(m.SlowPercent,"%")})",17));
            if(scored.Any(x=>x.Restarts>0))p.Children.Add(Text("Interrupted items were restarted; review exposure flags before interpreting results.",14,Warn));
        }
        p.Children.Add(Button("Export review results (JSON)",Export,true));p.Children.Add(Button("Return to setup",Menu));p.Children.Add(Button("Close",Close));
    }
    private void Export()
    {
        var d=new SaveFileDialog{FileName="COG-review-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"),Filter="JSON (*.json)|*.json",DefaultExt=".json"};
        if(d.ShowDialog()!=true)return;
        try
        {
            var data=new{version="review-v2.0",provisional=true,seed,input=hardware?"Serial host receipt":"Keyboard host clock",timestampReference="WPF render event estimate",rules,practice,scored,metrics=mode==Mode.Scored?Scoring.Calculate(scored,rules):null,complete=scored.Count==200};
            File.WriteAllText(d.FileName,JsonSerializer.Serialize(data,new JsonSerializerOptions{WriteIndented=true}));
        }
        catch(Exception ex){ThemedDialog.Info(this,"Export failed",ex.Message);}
    }
}
