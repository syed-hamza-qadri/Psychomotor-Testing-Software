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
namespace DtReview;

public partial class MainWindow:Window
{
    private bool integrated,closingReview,confirming;
    private int operatorInterruptions;
    private double? restartDue;
    private readonly List<object> interruptions=new();
    private ModuleCheckpoint? checkpoint;
    private bool resumed,resumePending;
    private int resumedAt;
    internal void BeginIntegrated(bool fullSession,bool console,ModuleCheckpoint? progress=null)
    {
        integrated=true;hw.IsChecked=console;checkpoint=progress;
        Loaded+=(_,_)=>{if(checkpoint?.Resume is string saved&&fullSession&&ResumeSetup(saved))return;Setup(fullSession);};
    }
    private sealed record Saved(int Seed,int[] Numbers,double[] Onsets,Press[] Presses,int LateSteps,double MaxLateness,string[] AudioVerified,
        int OperatorInterruptions,JsonElement[] Interruptions,JsonElement[] Practice);
    // Saved every fifth stimulus of the scored test.
    private void SaveProgress()
    {
        if(checkpoint is null||!scored||!full||exposures.Count==0||exposures.Count%5!=0)return;
        checkpoint.Save(JsonSerializer.Serialize(new Saved(seed,exposures.Select(x=>x.Trial.Number).ToArray(),exposures.Select(x=>x.OnsetMs).ToArray(),presses.ToArray(),
            lateSteps,maxLateness,audioVerified,operatorInterruptions,
            JsonSerializer.SerializeToElement(interruptions).EnumerateArray().ToArray(),JsonSerializer.SerializeToElement(practiceRecords).EnumerateArray().ToArray())));
    }
    // Continues the scored test from the last saved stimulus. The stimulus that was running is shown again, as after a pause.
    private bool ResumeSetup(string json)
    {
        hardware=hw.IsChecked==true;
        Saved? saved;Trial[] test;
        try{saved=JsonSerializer.Deserialize<Saved>(json);test=saved is null?[]:Plan.Test(saved.Seed);}catch(Exception){return false;}
        if(saved is null||saved.Numbers.Length==0||saved.Numbers.Length>=test.Length||saved.Numbers.Length!=saved.Onsets.Length)return false;
        for(int i=0;i<saved.Numbers.Length;i++)if(saved.Numbers[i]!=i+1)return false;
        if(!hardware)serial.Dispose();
        if(!Tones.Preload()){ThemedDialog.Info(this,"Audio unavailable","The test audio could not be loaded.");Close();return true;}
        full=true;scored=true;seed=saved.Seed;plan=test;previousFeedback=null;
        practiceRecords.Clear();interruptions.Clear();
        foreach(var x in saved.Practice)practiceRecords.Add(x);
        foreach(var x in saved.Interruptions)interruptions.Add(x);
        operatorInterruptions=saved.OperatorInterruptions;audioVerified=saved.AudioVerified;
        exposures.Clear();presses.Clear();
        for(int i=0;i<saved.Numbers.Length;i++)exposures.Add(new(test[saved.Numbers[i]-1],saved.Onsets[i]));
        presses.AddRange(saved.Presses);index=exposures.Count;lateSteps=saved.LateSteps;maxLateness=saved.MaxLateness;
        resumedAt=exposures.Count;
        restartDue=Interruption.Rewind(exposures,presses,ref index,null);
        operatorInterruptions++;interruptions.Add(new{reason="Session resumed after the application or computer stopped",stage="Scored",trial=index+1});
        resumed=true;resumePending=true;
        Instructions();
        return true;
    }
    internal ReviewModuleResult CaptureIntegrated()
    {
        bool done=completed&&stage==Stage.Results&&(full?scored:practiceRecords.Count==4&&audioVerified.Length==2);
        var snapshot=evaluation;
        if((stage is Stage.Running or Stage.Paused)&&restartDue is double pending)
            snapshot=Scoring.Evaluate(exposures,presses,pending);
        else if(stage==Stage.Running&&exposures.Count>0)
            snapshot=Scoring.Evaluate(exposures.Take(exposures.Count-1).ToArray(),presses,exposures[^1].OnsetMs);
        var payload=new{version="DT-review-v6",resumed,resumedAtStimulus=resumed?resumedAt+1:0,full,scored,seed,completed=done,failure,actualMs=actualEnd,lateSteps,maxLateness,audioVerified,
            operatorInterruptions,interruptions,practice=practiceRecords,scoredResults=scored?snapshot:null,scoredPresses=scored?presses.ToArray():null};
        var summary=scored&&snapshot!=null?$"Correct {snapshot.Overall.Correct}/{snapshot.Overall.Total}; on-time accuracy {F(snapshot.Overall.AccuracyPercent)}%":$"Practice drills: {practiceRecords.Count}/4";
        return ReviewModuleResult.Create("DT",done,summary,payload);
    }
    private enum Stage {Menu,Instructions,Familiarization,Running,Paused,Results}
    private Stage stage=Stage.Menu;
    private bool resumeArmed;
    private Action? resumeAction;
    private readonly SerialInput serial=new();
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(15)};
    private readonly HashSet<string> held=new();
    private readonly List<Exposure> exposures=new();
    private readonly List<Press> presses=new();
    private readonly List<object> practiceRecords=new();
    private Trial[] plan=[];
    private int seed,practiceIndex,index,lateSteps;
    private bool full,scored,hardware,completed;
    private string? failure,previousFeedback;
    private long startTick,instructionTick;
    private double nextDue,actualEnd,maxLateness;
    private StimulusView field=null!;
    private TextBlock footer=null!,status=null!,notice=null!;
    private ComboBox ports=null!; private CheckBox hw=null!;
    private Evaluation? evaluation;
    private readonly HashSet<string> explored=new();
    private readonly Dictionary<string,Border> demoCards=new();
    private TextBlock demoInstruction=null!,demoStatus=null!;
    private Button demoContinue=null!;
    private long demoStart,highlightUntil;
    private string? demoHighlight;
    private int demoStep;
    private bool demoAudio,demoReady;
    private bool audioDemoFailed;
    private string[] audioVerified=[];
    // Menu, instruction, demo, pause and result screens use the light reference design. The scored stimulus screen stays black.
    private bool lightUi;
    private static readonly Brush LightInk=PreviewUi.Ink,LightMuted=PreviewUi.Muted,DarkInk=Brushes.White,DarkMuted=new SolidColorBrush(Color.FromRgb(170,170,170)),
        PageBrush=PreviewUi.Canvas,LineBrush=PreviewUi.B("#DCCFCD"),LightGreen=PreviewUi.B("#14633F"),DarkGreen=new SolidColorBrush(Color.FromRgb(83,211,126)),LightWarn=PreviewUi.B("#7A4E00");
    private Brush Ink=>lightUi?LightInk:DarkInk;
    private Brush Muted=>lightUi?LightMuted:DarkMuted;
    private Brush Green=>lightUi?LightGreen:DarkGreen;
    private Brush Warn=>lightUi?LightWarn:Brushes.Orange;
    private readonly Brush Red=new SolidColorBrush(Color.FromRgb(179,22,45));
    public MainWindow()
    {
        InitializeComponent();
        ModuleFlow.SetConnectionPause(this,()=>{if(stage==Stage.Running)Pause("Console connection interrupted. Reconnect to resume.");});
        PreviewKeyDown+=Keys;PreviewKeyUp+=Release;
        Closing+=(_,_)=>closingReview=true;
        Deactivated+=(_,_)=>{if(closingReview||confirming)return;held.Clear();if(IsLoaded&&stage==Stage.Running&&!hardware)Pause("Window lost focus.");else if(stage==Stage.Familiarization){Tones.Stop();demoHighlight=null;UpdateDemoCards();}};
        ModuleFlow.WatchPower(this,reason=>{if(!closingReview&&!confirming&&stage==Stage.Running)Pause(reason);});
        Activated+=(_,_)=>{if(!confirming&&stage==Stage.Familiarization){if(demoAudio)ReplayToneDemo();else{demoStatus.Text=explored.Count==2?"Both pedals checked. You may continue.":"Try both pedals before continuing.";UpdateDemoCards();}}};
        Closed+=(_,_)=>{timer.Stop();CompositionTarget.Rendering-=Render;Tones.Release();serial.Dispose();};
        timer.Tick+=(_,_)=>Tick();timer.Start();CompositionTarget.Rendering+=Render;Menu();
    }
    private TextBlock Text(string value,double size=17,Brush? brush=null,bool bold=false)=>new(){Text=value,FontSize=size,Foreground=brush??Ink,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,6)};
    private Button Button(string label,Action click,bool primary=false)
    {
        var b=new Button{Content=label,FontSize=16,FontWeight=FontWeights.SemiBold,Foreground=primary?Brushes.White:Ink,Background=primary?Red:lightUi?Brushes.White:new SolidColorBrush(Color.FromRgb(29,29,29)),BorderBrush=lightUi?LineBrush:new SolidColorBrush(Color.FromRgb(70,70,70)),Margin=new Thickness(0,5,0,5),Cursor=Cursors.Hand};
        var tpl=new ControlTemplate(typeof(Button));var border=new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));border.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        border.SetBinding(Border.BorderBrushProperty,new System.Windows.Data.Binding("BorderBrush"){RelativeSource=new(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        border.SetValue(Border.BorderThicknessProperty,new Thickness(1));var cp=new FrameworkElementFactory(typeof(ContentPresenter));cp.SetValue(FrameworkElement.MarginProperty,new Thickness(18,12,18,12));cp.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);border.AppendChild(cp);tpl.VisualTree=border;
        var hover=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};hover.Setters.Add(new Setter(UIElement.OpacityProperty,.8));tpl.Triggers.Add(hover);
        var focus=new Trigger{Property=UIElement.IsKeyboardFocusedProperty,Value=true};focus.Setters.Add(new Setter(UIElement.OpacityProperty,.9));tpl.Triggers.Add(focus);
        b.Template=tpl;b.Click+=(_,_)=>click();return b;
    }
    private StackPanel Center(double width=800)
    {
        lightUi=true;Root.Background=PageBrush;Root.Children.Clear();Root.RowDefinitions.Clear();var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
        var p=new StackPanel{Width=width,MaxWidth=width};
        var card=new Border{Child=p,Background=Brushes.White,BorderBrush=PreviewUi.BorderBrush,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(18),Padding=new Thickness(36,30,36,30),Margin=new Thickness(24),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Color.FromRgb(60,20,25),BlurRadius=24,ShadowDepth=5,Direction=270,Opacity=.07}};
        scroll.Content=card;Root.Children.Add(scroll);return p;
    }
    private void Menu()
    {
        if(integrated){Close();return;}
        stage=Stage.Menu;Tones.Stop();held.Clear();serial.Clear();var p=Center();
        p.Children.Add(Text("Determination Test",36,Ink,true));
        p.Children.Add(Text("Respond to coloured lights, two different tones, and left/right pedal cues.",18));
        p.Children.Add(Text("Practice: colours → audio → pedals → combined → fast-paced mixed practice. Full session: the same guided practice followed by Normal, Stress and Recovery.",16,Muted));
        p.Children.Add(Text("Keyboard review: R / G / B / Y / W   •   A = black/low, S = grey/high   •   Z = left, M = right",15,Muted));
        hw=new CheckBox{Content="Use physical console",IsChecked=hardware,Foreground=Ink,Margin=new Thickness(0,18,0,8),FontSize=16};p.Children.Add(hw);
        ports=new ComboBox{ItemsSource=SerialInput.Ports(),MinHeight=36};if(ports.Items.Count>0)ports.SelectedIndex=0;p.Children.Add(ports);
        p.Children.Add(Button("Connect selected port",()=>{if(ports.SelectedItem is string port){serial.Connect(port);hw.IsChecked=true;}}));status=Text("",14,Muted);p.Children.Add(status);
        p.Children.Add(Button("Practice session",()=>Setup(false),true));p.Children.Add(Button("Full test session • 9 min scored",()=>Setup(true),true));p.Children.Add(Button("Close review",Close));
        p.Children.Add(Text("Development review only. Use fictional data; timing and scores are not validated.",13,Muted));
    }
    private void Setup(bool fullSession)
    {
        hardware=hw.IsChecked==true;
        if(hardware&&!integrated&&(!serial.Fresh||!serial.Neutral)){ThemedDialog.Info(this,"Psychomotor Testing","Connect the console, wait for the input stream and release the controls.");if(integrated)Close();return;}
        if(!hardware)serial.Dispose();
        if(!Tones.Preload()){ThemedDialog.Info(this,"Audio unavailable","The test audio could not be loaded.");if(integrated)Close();return;}
        full=fullSession;scored=false;practiceIndex=0;seed=Random.Shared.Next();practiceRecords.Clear();interruptions.Clear();operatorInterruptions=0;audioVerified=[];previousFeedback=null;
        Instructions();
    }
    private void Instructions()
    {
        stage=Stage.Instructions;Tones.Stop();instructionTick=Stopwatch.GetTimestamp();var p=Center();
        p.Children.Add(Text("Determination Test",32,Ink,true));
        if(scored)
        {
            p.Children.Add(Text("Test instructions",24,Ink,true));
            if(resumed)p.Children.Add(Text($"The test continues from stimulus {index+1} of {plan.Length}.",16,Muted));
            p.Children.Add(Text("Respond to each colour, tone or pedal cue as quickly and accurately as possible. The pace will increase and then return to normal. Keep responding until the test ends.",19));
            p.Children.Add(Text("The scored session lasts approximately 9 minutes. No feedback or progress counter is shown during the test.",16,Muted));
        }
        else
        {
            p.Children.Add(Text($"{practiceIndex+1}. {Plan.PracticeNames[practiceIndex]}",24,Ink,true));
            if(previousFeedback!=null)p.Children.Add(Text(previousFeedback,15,Green));
            string instructions=practiceIndex switch
            {
                0=>"Press the corresponding colour button whenever a coloured circle lights up. The same colour may appear in the upper or lower row. Only colours are used in this stage.",
                2=>"When the left rectangular cue lights up, press the left pedal. When the right cue lights up, press the right pedal. Only pedal cues are used in this stage.",
                4=>"The pace will now increase. Respond to the same coloured lights, low/high tones and left/right pedal cues. Each new stimulus appears after one second. Keep responding as quickly and accurately as possible.",
                _=>"Now respond to all three types of stimuli: coloured lights, low/high tones, and left/right pedal cues. Respond as quickly and accurately as you can."
            };
            p.Children.Add(Text(instructions,22));
            p.Children.Add(Text(!hardware?practiceIndex switch{0=>"R / G / B / Y / W",1=>"A = black/low tone  •  S = grey/high tone",2=>"Z = left pedal  •  M = right pedal",_=>"R / G / B / Y / W  •  A / S  •  Z / M"}:"Use the corresponding console controls.",16,Muted));
        }
        notice=Text("",15,Warn);p.Children.Add(notice);
        p.Children.Add(Button(scored?"Begin scored test":"Begin practice",Start,true));
        p.Children.Add(Text(hardware?"Press the green button to enter.":"Press Enter or Space to continue.",14,Muted));
        if(!integrated)p.Children.Add(Button("Back",RequestExit));
        if(integrated)p.Children.Add(Button("End session",()=>{if(ModuleFlow.ConfirmEnd(this)){completed=false;Tones.Stop();Close();}}));
        if(integrated&&full&&!scored)p.Children.Add(ModuleFlow.SkipButton(SkipPractice));
    }
    private void DemoPage(bool audio)
    {
        stage=Stage.Familiarization;Tones.Stop();demoAudio=audio;demoReady=!audio;
        demoStart=Stopwatch.GetTimestamp();demoStep=0;demoHighlight=null;highlightUntil=0;audioDemoFailed=false;
        explored.Clear();demoCards.Clear();
        var p=Center(820);
        p.Children.Add(Text("Determination Test",32,Ink,true));
        p.Children.Add(Text(audio?"2. Audio buttons":"3. Foot pedals",24,Ink,true));
        demoInstruction=Text(audio?"Listen to each tone and observe its corresponding button.":"Press the left and right pedals to see their indicators light up.",19);
        p.Children.Add(demoInstruction);
        var cards=new Grid{Margin=new Thickness(0,22,0,18)};
        cards.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});cards.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
        var names=audio?Plan.Audio:Plan.Pedals;
        for(int i=0;i<2;i++)
        {
            string n=names[i];var cell=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(20)};
            var box=new Border{Width=112,Height=136,CornerRadius=new CornerRadius(5),Background=audio&&i==1?new SolidColorBrush(Color.FromRgb(138,138,138)):Brushes.Black,BorderBrush=new SolidColorBrush(Color.FromRgb(112,112,112)),BorderThickness=new Thickness(3)};
            demoCards[n]=box;cell.Children.Add(box);
            var label=Text(audio?(i==0?"Low tone — black":"High tone — grey"):(i==0?"Left pedal":"Right pedal"),17,Ink,true);label.TextAlignment=TextAlignment.Center;cell.Children.Add(label);
            if(!hardware){var key=Text(audio?(i==0?"A":"S"):(i==0?"Z":"M"),15,Muted);key.TextAlignment=TextAlignment.Center;cell.Children.Add(key);}
            Grid.SetColumn(cell,i);cards.Children.Add(cell);
        }
        p.Children.Add(cards);
        demoStatus=Text(audio?"The demonstration will begin automatically.":"Try both pedals before continuing.",17,Muted);p.Children.Add(demoStatus);
        if(audio)p.Children.Add(Button("Replay tone demonstration",ReplayToneDemo));
        demoContinue=Button(audio?"Next: 3. Pedals":"Begin pedal practice",ContinueDemo,true);demoContinue.IsEnabled=false;demoContinue.Opacity=.45;p.Children.Add(demoContinue);
        p.Children.Add(Text(hardware?"After trying both controls, press the green button to enter or select the next button.":"After trying both controls, press Enter or select the next button.",14,Muted));
        if(!integrated)p.Children.Add(Button("Back",RequestExit));
        if(integrated)p.Children.Add(Button("End session",()=>{if(ModuleFlow.ConfirmEnd(this)){completed=false;Tones.Stop();Close();}}));
        if(integrated&&full&&!scored)p.Children.Add(ModuleFlow.SkipButton(SkipPractice));
        UpdateDemoCards();
    }
    private void UpdateDemoCards()
    {
        foreach(var entry in demoCards)
        {
            bool lit=demoAudio?entry.Key==demoHighlight:held.Contains(entry.Key)&&explored.Contains(entry.Key);
            entry.Value.BorderBrush=lit?Brushes.Gold:new SolidColorBrush(Color.FromRgb(112,112,112));
            entry.Value.BorderThickness=new Thickness(lit?5:3);
            if(!demoAudio)entry.Value.Background=lit?Brushes.White:Brushes.Black;
        }
        bool ready=explored.Count==2&&!audioDemoFailed&&(!hardware||serial.Fresh);
        demoContinue.IsEnabled=ready;demoContinue.Opacity=ready?1:.45;
    }
    private void ReplayToneDemo()
    {
        if(stage!=Stage.Familiarization||!demoAudio)return;
        // Replay never erases the user's successful self-check. Next remains available.
        Tones.Stop();demoStart=Stopwatch.GetTimestamp();demoStep=0;demoHighlight=null;
        highlightUntil=0;audioDemoFailed=false;demoReady=false;
        demoInstruction.Text="Listen to each tone and observe its corresponding button.";
        demoStatus.Text=explored.Count==2?"Both controls already checked. You may continue at any time.":"The demonstration will begin automatically.";
        UpdateDemoCards();
    }
    private void DemoTone(string n)
    {
        if(!Tones.Play(n))
        {
            audioDemoFailed=true;demoStatus.Text="Audio playback failed. Check Windows audio, then replay the demonstration.";
            demoReady=false;demoHighlight=null;UpdateDemoCards();return;
        }
        demoHighlight=n;highlightUntil=Stopwatch.GetTimestamp()+(long)(Stopwatch.Frequency*.55);
        UpdateDemoCards();
    }
    private void DemoTick()
    {
        if(stage!=Stage.Familiarization||!IsActive)return;
        if(hardware&&!serial.Fresh){demoStatus.Text="Console disconnected. Reconnect to continue.";demoContinue.IsEnabled=false;demoContinue.Opacity=.45;Tones.Stop();return;}
        if(demoAudio&&!audioDemoFailed)
        {
            double t=Stopwatch.GetElapsedTime(demoStart).TotalMilliseconds;
            if(demoStep<2&&t>=(demoStep==0?650:1250))
            {
                string n=Plan.Audio[demoStep++];demoStart=Stopwatch.GetTimestamp();demoStatus.Text=n=="AUDIOLOW"?"Low tone — black rectangular button":"High tone — grey rectangular button";DemoTone(n);
            }
            if(demoHighlight!=null&&Stopwatch.GetTimestamp()>=highlightUntil){demoHighlight=null;UpdateDemoCards();}
            if(demoStep==2&&!demoReady&&Stopwatch.GetElapsedTime(demoStart).TotalMilliseconds>=800&&demoHighlight==null)
            {
                demoReady=true;demoInstruction.Text="Now press the black and grey buttons yourself. Each press plays its corresponding sound.";
                demoStatus.Text=explored.Count==2?"Both controls checked. You may continue.":"Try both audio buttons before continuing.";UpdateDemoCards();
            }
        }
    }
    private void DemoPress(string name)
    {
        if(audioDemoFailed||(hardware&&!serial.Fresh))return;
        if(!(demoAudio?Plan.Audio:Plan.Pedals).Contains(name))return;
        if(demoAudio)
        {
            // A deliberate button press takes over from any automatic demonstration.
            demoStep=2;demoReady=true;
            demoInstruction.Text="Press the black and grey buttons yourself. Each press plays its corresponding sound.";
            DemoTone(name);if(audioDemoFailed)return;
        }
        explored.Add(name);
        demoStatus.Text=explored.Count==2?"Both controls checked. You may continue.":demoAudio?"Now try the other audio button.":"Now try the other pedal.";
        UpdateDemoCards();
    }
    private void ContinueDemo()
    {
        if(stage!=Stage.Familiarization||!demoContinue.IsEnabled)return;
        Tones.Stop();
        if(demoAudio)
        {
            audioVerified=Plan.Audio.Where(explored.Contains).ToArray();
            practiceIndex=2;previousFeedback=null;DemoPage(false);
        }
        else Instructions();
    }
    private void Start()
    {
        if(stage!=Stage.Instructions)return;
        if(hardware&&!serial.Fresh){notice.Text="Console not connected.";return;}
        // Green may be held to start from console, but its press is not a response. Release before first stimulus.
        Tones.Stop();plan=scored?Plan.Test(seed):Plan.Practice(practiceIndex,seed+practiceIndex+1);
        if(resumePending){resumePending=false;startTick=0;nextDue=0;actualEnd=0;failure=null;completed=false;evaluation=null;}
        else{exposures.Clear();presses.Clear();index=0;startTick=0;nextDue=0;actualEnd=0;maxLateness=0;lateSteps=0;failure=null;completed=false;evaluation=null;restartDue=null;}
        stage=Stage.Running;instructionTick=Stopwatch.GetTimestamp();
        BuildRunningField();
    }
    private void BuildRunningField()
    {
        lightUi=false;Root.Background=Brushes.Black;Root.Children.Clear();Root.RowDefinitions.Clear();
        Root.RowDefinitions.Add(new(){Height=new GridLength(52)});Root.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});Root.RowDefinitions.Add(new(){Height=new GridLength(48)});
        var title=Text("Determination Test",20,Muted,true);title.HorizontalAlignment=HorizontalAlignment.Center;title.VerticalAlignment=VerticalAlignment.Center;Root.Children.Add(title);
        field=new StimulusView{ShowColours=scored||practiceIndex is 0 or 3 or 4,ShowPedals=scored||practiceIndex is 2 or 3 or 4};
        Grid.SetRow(field,1);Root.Children.Add(field);
        footer=Text("",17,Muted,true);footer.HorizontalAlignment=HorizontalAlignment.Center;footer.VerticalAlignment=VerticalAlignment.Center;Grid.SetRow(footer,2);Root.Children.Add(footer);
        if(!scored){footer.Text="Get ready";if(integrated&&full)footer.Margin=new Thickness(0,0,270,0);}
        if(integrated&&full&&!scored)ModuleFlow.AddSkip(Root,SkipPractice);Focus();
    }
    private double Elapsed(long tick)=>Stopwatch.GetElapsedTime(startTick,tick).TotalMilliseconds;
    private void Render(object? sender,EventArgs e)
    {
        if(stage!=Stage.Running||confirming)return;
        if(hardware&&!serial.Fresh){Pause("Console connection interrupted. Reconnect to resume.");return;}
        Drain();
        if(stage!=Stage.Running)return;
        long now=Stopwatch.GetTimestamp();
        if(restartDue is double due)
        {
            if(Stopwatch.GetElapsedTime(instructionTick,now).TotalMilliseconds<1000||!Released())return;
            startTick=now-(long)Math.Round(due/1000*Stopwatch.Frequency);nextDue=due;restartDue=null;
            ShowTrial(index,due);return;
        }
        if(startTick==0)
        {
            if(Stopwatch.GetElapsedTime(instructionTick,now).TotalMilliseconds<1000 || !Released())return;
            startTick=now;ShowTrial(0,0);return;
        }
        var t=Elapsed(now);if(t<nextDue)return;
        double lateness=t-nextDue;maxLateness=Math.Max(maxLateness,lateness);
        if(lateness>25)lateSteps++;
        if(index==plan.Length){Finish(true,t);return;}
        ShowTrial(index,t);
    }
    private void ShowTrial(int i,double t)
    {
        var trial=plan[i];exposures.Add(new(trial,t));index=i+1;nextDue+=trial.IntervalMs;
        SaveProgress();
        field.Current=trial;field.InvalidateVisual();
        if(!scored)footer.Text="";
        // A tone that cannot play is tried once more. If it still fails the test pauses so it can be resumed; the session is not ended.
        if(Plan.Audio.Contains(trial.Target)&&!Tones.Play(trial.Target)&&!PlayAgain(trial.Target))Pause("Audio playback failed. Check the speakers, then resume.");
    }
    private static bool PlayAgain(string control){Tones.Stop();return Tones.Play(control);}
    private void Tick()
    {
        if(confirming)return;
        if(stage==Stage.Menu){status.Text=serial.Status+(serial.Fresh?" • stream ready":"");serial.Clear();return;}
        if(hardware&&stage==Stage.Running&&!serial.Fresh){Pause("Console connection interrupted. Reconnect to resume.");return;}
        if(stage==Stage.Paused)
        {
            while(serial.Take(out var pe))if(hardware&&pe!=null&&pe.Name=="GREEN"){if(pe.Down)resumeArmed=true;else if(resumeArmed){resumeArmed=false;resumeAction?.Invoke();break;}}
            return;
        }
        Drain();DemoTick();
    }
    private void Drain(){while(serial.Take(out var e))if(hardware&&e!=null)Input(e.Name,e.Down,e.Tick);}
    private void Input(string name,bool down,long tick)
    {
        if(confirming||!Plan.All.Contains(name))return;
        if(!down){held.Remove(name);if(stage==Stage.Familiarization)UpdateDemoCards();return;}if(!held.Add(name))return;
        if(stage==Stage.Familiarization){if(name=="GREEN"&&hardware)ContinueDemo();else DemoPress(name);return;}
        if(stage==Stage.Instructions&&name=="GREEN"&&hardware&&tick>=instructionTick){Start();return;}
        if(stage!=Stage.Running||restartDue.HasValue||startTick==0||tick<startTick)return;
        double t=Elapsed(tick);presses.Add(new(name,t));
        if(!scored&&exposures.Count>0)
        {
            // Use the same attribution rules as the exported metrics, including delayed and extra presses.
            var result=Scoring.Evaluate(exposures,presses,t+.001);
            var response=result.Outcomes.LastOrDefault(o=>o.Response==name&&o.ReactionMs.HasValue&&Math.Abs(o.OnsetMs+o.ReactionMs.Value-t)<.001);
            footer.Text=response?.Classification??"Extra press";
            footer.Foreground=response?.Classification=="Correct"?Green:Brushes.Orange;
        }
    }
    private static string? ControlName(Key k)=>k switch{Key.R=>"RED",Key.G=>"GREEN",Key.B=>"BLUE",Key.Y=>"YELLOW",Key.W=>"WHITE",Key.A=>"AUDIOLOW",Key.S=>"AUDIOHIGH",Key.Z=>"PEDALLEFT",Key.M=>"PEDALRIGHT",_=>null};
    private void Keys(object sender,KeyEventArgs e)
    {
        if(e.Key==Key.Escape){e.Handled=true;if(!e.IsRepeat){if(integrated)RequestExit();else if(stage==Stage.Running)Pause("Review paused by operator.");else if(stage==Stage.Paused)return;else if(stage==Stage.Menu)Close();else Menu();}return;}
        if(e.Key==Key.P&&Keyboard.Modifiers.HasFlag(ModifierKeys.Control)){e.Handled=true;if(!e.IsRepeat&&stage==Stage.Running)RequestPause();return;}
        if(stage==Stage.Familiarization&&e.Key==Key.Enter&&!hardware){e.Handled=true;if(!e.IsRepeat)ContinueDemo();return;}
        if(stage==Stage.Instructions&&(e.Key is Key.Enter or Key.Space)&&!hardware){e.Handled=true;if(!e.IsRepeat)Start();return;}
        if(stage==Stage.Paused&&e.Key==Key.Enter&&!hardware){e.Handled=true;if(!e.IsRepeat)resumeAction?.Invoke();return;}
        if(hardware)return;
        if(ControlName(e.Key) is string c){if(stage is Stage.Running or Stage.Instructions or Stage.Familiarization){e.Handled=true;if(!e.IsRepeat)Input(c,true,Stopwatch.GetTimestamp());}}
    }
    private void Release(object sender,KeyEventArgs e){if(!hardware&&ControlName(e.Key) is string c)Input(c,false,Stopwatch.GetTimestamp());}
    private void SkipPractice()
    {
        if(!full||scored)return;
        Tones.Stop();ModuleFlow.MarkSkip(this);scored=true;completed=false;
        exposures.Clear();presses.Clear();evaluation=null;held.Clear();serial.Clear();Instructions();
    }
    private bool Released()=>held.Count==0&&(hardware?serial.Neutral:
        !new[]{Key.R,Key.G,Key.B,Key.Y,Key.W,Key.A,Key.S,Key.Z,Key.M}.Any(Keyboard.IsKeyDown));
    private void RequestExit()
    {
        if(stage==Stage.Running)Pause("Operator requested a pause.");
        if(!integrated){if(stage==Stage.Paused)return;Menu();return;}
        confirming=true;Tones.Stop();
        try
        {
            if(stage is Stage.Instructions or Stage.Familiarization)
            {
                if(ModuleFlow.ConfirmEnd(this)){completed=false;Close();}
                return;
            }
            if(!scored)
            {
                if(ModuleFlow.ConfirmPracticeExit(this))
                {
                    completed=false;exposures.Clear();presses.Clear();held.Clear();serial.Clear();
                    restartDue=null;Instructions();
                }
            }
            else if(ModuleFlow.ConfirmEnd(this))Interrupt(ModuleFlow.Reason(this)??"Operator ended session.");
            // Cancel leaves the explicit pause page visible.
        }
        finally{confirming=false;}
    }
    private void RequestPause()=>Pause("Operator paused the test.");
    private void Pause(string reason)
    {
        if(stage!=Stage.Running)return;
        Tones.Stop();
        operatorInterruptions++;
        interruptions.Add(new{reason,stage=scored?"Scored":Plan.PracticeNames[practiceIndex],
            trial=restartDue.HasValue||exposures.Count==0?index+1:exposures[^1].Trial.Number});
        // Remove the interrupted exposure and its responses; retain completed trials.
        // The original logical onset becomes the restart point, excluding paused time.
        restartDue=Interruption.Rewind(exposures,presses,ref index,restartDue);
        if(!restartDue.HasValue)startTick=0;
        stage=Stage.Paused;held.Clear();serial.Clear();
        var p=Center();p.Children.Add(Text("Session paused",32,Ink,true));
        p.Children.Add(Text(reason,19));
        p.Children.Add(Text("Completed responses are retained. Resume repeats the interrupted stimulus; time spent paused is excluded.",17,Muted));
        var message=Text("",15,Warn);p.Children.Add(message);
        void Resume()
        {
            if(stage!=Stage.Paused)return;
            if(hardware&&!serial.Fresh){message.Text="Reconnect the console and complete the recovery check.";return;}
            if(!Released()){message.Text="Release all controls before resuming.";return;}
            serial.Clear();held.Clear();instructionTick=Stopwatch.GetTimestamp();
            stage=Stage.Running;BuildRunningField();
        }
        resumeArmed=false;resumeAction=Resume;ModuleFlow.SetConnectionResume(this,Resume);p.Children.Add(Button("Resume",Resume,true));
        p.Children.Add(Text(hardware?"Press the green button to resume.":"Press Enter to resume.",14,Muted));
        if(!scored&&integrated)p.Children.Add(Button("Return to instructions",RequestExit));
        p.Children.Add(Button("End session",()=>{
            confirming=true;
            try{if(!integrated||ModuleFlow.ConfirmEnd(this))Interrupt(ModuleFlow.Reason(this)??"Operator ended session.");}
            finally{confirming=false;}
        }));
        if(integrated&&full&&!scored)p.Children.Add(ModuleFlow.SkipButton(SkipPractice));
    }
    private void Interrupt(string reason)
    {
        if(stage is not (Stage.Running or Stage.Paused))return;
        failure=reason;
        double end=startTick==0?0:Elapsed(Stopwatch.GetTimestamp());
        if(restartDue is double pending){end=pending;restartDue=null;}
        else if(stage==Stage.Running&&exposures.Count>0){end=exposures[^1].OnsetMs;exposures.RemoveAt(exposures.Count-1);}
        else if(stage==Stage.Paused)end=0;
        presses.RemoveAll(p=>p.AtMs>=end);
        Finish(false,end);
    }
    private void Finish(bool success,double end)
    {
        stage=Stage.Results;Tones.Stop();completed=success;actualEnd=end;
        evaluation=Scoring.Evaluate(exposures,presses,end);
        if(!scored)
        {
            practiceRecords.Add(new{stage=Plan.PracticeNames[practiceIndex],completed=success,failure,actualMs=end,lateSteps,maxLateness,metrics=evaluation,presses=presses.ToArray()});
            if(success&&practiceIndex<4)
            {
                var m=evaluation.Overall;previousFeedback=$"Previous practice completed: {m.Correct} / {m.Total} on-time responses.";
                practiceIndex++;if(practiceIndex is 1 or 2)DemoPage(practiceIndex==1);else Instructions();return;
            }
            if(success&&full){scored=true;completed=false;evaluation=null;presses.Clear();exposures.Clear();Instructions();return;}
        }
        ResultsPage();
    }
    private static string F(double? n)=>n.HasValue?n.Value.ToString("0.0"):"—";
    private void ResultsPage()
    {
        stage=Stage.Results;if(integrated){Close();return;}var p=Center(860);
        p.Children.Add(Text(scored?"Determination Test — results":"Practice results",31,Ink,true));
        p.Children.Add(Text(completed?"Session completed": "Incomplete review — "+failure,18,completed?Green:Warn,true));
        if(scored&&evaluation!=null)
        {
            foreach(var m in evaluation.Phases.Append(evaluation.Overall))
            {
                p.Children.Add(Text(m.Phase,22,Ink,true));
                p.Children.Add(Text($"Stimuli: {m.Total}   •   Correct: {m.Correct}   •   Delayed: {m.Delayed}   •   Incorrect: {m.Incorrect}   •   Missed: {m.Missed}\nOn-time accuracy: {F(m.AccuracyPercent)}%   •   Extra presses: {m.ExtraPresses}\nMean correct response: {F(m.MeanCorrectMs)} ms   •   Median: {F(m.MedianCorrectMs)} ms   •   Mean delayed: {F(m.MeanDelayedMs)} ms",16));
            }
            if(completed&&evaluation.Phases.Length==3)
            {
                var q=evaluation.Phases;double stress=q[1].AccuracyPercent!.Value-q[0].AccuracyPercent!.Value;double recover=q[2].AccuracyPercent!.Value-q[1].AccuracyPercent!.Value;
                p.Children.Add(Text($"Stress vs normal accuracy: {stress:+0.0;-0.0;0.0} percentage points\nRecovery vs stress accuracy: {recover:+0.0;-0.0;0.0} percentage points",16,Muted));
            }
        }
        else
        {
            p.Children.Add(Text($"Practice drills recorded: {practiceRecords.Count} of 4. Audio self-check: {(audioVerified.Length==2?"completed":"not completed")}. Practice data is separate from scored results.",17));
            if(evaluation!=null)p.Children.Add(Text($"Latest stage — correct: {evaluation.Overall.Correct} / {evaluation.Overall.Total}",17,Muted));
        }
        p.Children.Add(Text($"Timing estimate: {actualEnd/1000:0.0} s • delayed render steps: {lateSteps} • max lateness: {maxLateness:0.0} ms",14,Muted));
        p.Children.Add(Text("Raw review scores only. No validated grade or fitness decision. Host-clock/audio playback estimates require physical calibration.",14,Muted));
        p.Children.Add(Button("Export review data (JSON)",Export,true));p.Children.Add(Button("Return to setup",Menu));p.Children.Add(Button("Close review",Close));
    }
    private void Export()
    {
        var dialog=new SaveFileDialog{FileName="Determination-review-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"),Filter="JSON (*.json)|*.json",DefaultExt=".json"};
        if(dialog.ShowDialog()!=true)return;
        try
        {
            File.WriteAllText(dialog.FileName,JsonSerializer.Serialize(new{version="DT-review-v6",full,scored,seed,input=hardware?"Serial host receipt (experimental)":"Keyboard host clock",timing="WPF render and asynchronous WAV request; not physical onset",completed,failure,actualMs=actualEnd,lateSteps,maxLateness,audioSelfCheck=new{completed=audioVerified.Length==2,controls=audioVerified},operatorInterruptions,interruptions,practice=practiceRecords,scoredResults=scored?evaluation:null,scoredPresses=scored?presses.ToArray():null},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch(Exception ex){ThemedDialog.Info(this,"Export failed",ex.Message);}
    }
}
