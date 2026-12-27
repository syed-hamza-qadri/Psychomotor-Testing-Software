using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PsychomotorTesting.Desktop.Hardware;
using PsychomotorTesting.Infrastructure.Authentication;
using PsychomotorTesting.Desktop.Views.Authentication;
using PsychomotorTesting.Desktop.Modules;
using static PsychomotorTesting.Desktop.Views.Preview.PreviewUi;

namespace PsychomotorTesting.Desktop.Views.Preview;

public partial class WorkspaceWindow
{
    private void Testing()
    {
        PageHeader("Session setup","Choose the candidate, assessment mode and console pre-check.",StepPills(1));
        var candidates = Live?(_selected is null?Array.Empty<PreviewCandidate>():new[]{_selected}):_candidates.ToArray();
        var candidate = new ComboBox { ItemsSource=candidates, DisplayMemberPath="Display", Width=320, MinHeight=44,
            SelectedIndex=Math.Max(0,Array.IndexOf(candidates,_selected)), Padding=new Thickness(8) };
        var mode=Select(new[]{"Practice — single module","Full assessment — all five modules"},0,320);
        var module=Select(PreviewModules.All.Select(m=>m.Name),0,320);
        var runs=Select(Enumerable.Range(1,10).Select(n=>n.ToString()),_runs-1,120);
        var runField=Field("Two-Hand Coordination practice runs",runs);
        var error=Text("",13,false,B("#9B1226"));
        foreach(var field in new FrameworkElement[]{candidate,mode,module})
        { field.Width=double.NaN; field.HorizontalAlignment=HorizontalAlignment.Stretch; }
        StackPanel WideField(string title, FrameworkElement control)
        { var field=Field(title,control);control.HorizontalAlignment=HorizontalAlignment.Stretch;return field; }
        void Update(){module.IsEnabled=mode.SelectedIndex==0;runField.Visibility=(mode.SelectedIndex==0&&module.SelectedIndex==2)?Visibility.Visible:Visibility.Collapsed;}
        mode.SelectionChanged+=(_,_)=>Update(); module.SelectionChanged+=(_,_)=>Update(); Update();
        var sequence=Stack(Heading("Module sequence"),Gap(8),Note("Full assessments use this order. Guided practice may be skipped by the operator."),Gap(16));
        for(int i=0;i<PreviewModules.All.Length;i++)
        {
            var m=PreviewModules.All[i];
            var line=new DockPanel { LastChildFill=true };
            var badge=NumberBadge(i+1);
            DockPanel.SetDock(badge,Dock.Left);line.Children.Add(badge);
            var title=Text(m.Name,15,false);title.VerticalAlignment=VerticalAlignment.Center;title.Margin=new Thickness(12,0,0,0);
            line.Children.Add(title);
            sequence.Children.Add(line);
            sequence.Children.Add(Gap(12));
        }
        void Next(bool forceCheck=false)
        {
            if(candidate.SelectedItem is not PreviewCandidate c||(candidate.IsEditable&&candidate.Text!=c.Display)){error.Text="Select a candidate.";return;}
            if(!c.Consent){error.Text="Record candidate consent in the profile before continuing.";return;}
            if(Live && (!DateTime.TryParseExact(c.BirthDate,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var birth)
                || birth>DateTime.Today.AddYears(-18) || c.Cnic.Length!=13 || c.Mobile.Length==0))
            {error.Text="Candidate profile requires a valid adult birth date, CNIC and mobile number. Ask an administrator to update the profile.";return;}
            _selected=c;_runs=runs.SelectedIndex+1;
            var full=mode.SelectedIndex==1; var selected=full?PreviewModules.All:new[]{PreviewModules.All[module.SelectedIndex]};
            var snapshot=ConsoleLink.Get();
            if(CanReusePractice(c.Id,snapshot,full,forceCheck))
            {
                if(!Released(snapshot)){error.Text="Release the buttons, pedals and joysticks before starting.";return;}
                _consoleMode=true;_checkedGeneration=snapshot.Generation;_precheckReused=true;
                LaunchSession(c,false,selected);return;
            }
            HardwareCheck(()=>LaunchSession(c,full,selected),full?null:c.Id);
        }
        var config=Stack(Heading("Session configuration"),Gap());
        config.Children.Add(WideField("Candidate",candidate));
        if(Live)ConfigureCandidatePicker(candidate,error);
        config.Children.Add(WideField("Session mode",mode));config.Children.Add(WideField("Practice module",module));
        config.Children.Add(runField);
        var precheckStatus=Note("");
        var start=Button("Continue to pre-check",()=>Next(),true);
        var recheck=Button("Re-check console",()=>Next(true));
        void RefreshPracticeCheck()
        {
            var c=ConsoleLink.Get();
            bool reusable=mode.SelectedIndex==0&&candidate.SelectedItem is PreviewCandidate chosen
                &&(!candidate.IsEditable||candidate.Text==chosen.Display)&&CanReusePractice(chosen.Id,c);
            precheckStatus.Text=reusable?(Released(c)?"Console verified for this candidate.":"Console verified. Release controls before starting."):
                mode.SelectedIndex==1?"A new console pre-check is required for every full assessment.":"Complete the console pre-check before the first practice.";
            start.Content=reusable?"Start practice":"Continue to pre-check";
            recheck.Visibility=reusable?Visibility.Visible:Visibility.Collapsed;
        }
        mode.SelectionChanged+=(_,_)=>RefreshPracticeCheck();
        candidate.SelectionChanged+=(_,_)=>RefreshPracticeCheck();
        _diagnosticUpdate=RefreshPracticeCheck;
        config.Children.Add(precheckStatus);config.Children.Add(error);config.Children.Add(Gap());config.Children.Add(start);config.Children.Add(recheck);
        RefreshPracticeCheck();
        Add(Columns(Card(config),Card(sequence),1.3,1));
        if(Live)ShowInterruptedSessions();
        Add(Card(Stack(Heading("Session rules"),Gap(),Note("Practice sessions remain separate. Full assessments follow the fixed module order. Use the verified console or keyboard review mode. No approved fitness decisions."))));
    }
    // Full assessments that stopped before the last module. Resume continues the same session; close keeps the results and marks it incomplete.
    private async void ShowInterruptedSessions()
    {
        var auth=_auth;var session=_session;
        if(auth is null||session is null)return;
        IReadOnlyList<ReviewRecoveryEntry> entries;
        try{entries=await Task.Run(()=>auth.ListInterruptedReviews(session));}
        catch(Exception ex){DiagnosticLog.Fault("interrupted-list",ex);return;}
        if(entries.Count==0||_page!="Testing")return;
        var list=Stack(Heading("Interrupted sessions"),Gap(6),
            Note("A full assessment ended for a valid reason or stopped unexpectedly. Completed modules are kept. Resume restarts from the interrupted unit, within 24 hours and at most twice."),Gap(12));
        foreach(var e in entries)
        {
            var entry=e;
            var line=Stack(Text($"{entry.Candidate}  ·  {entry.State}  ·  {entry.CompletedModules} of {entry.TotalModules} modules done  ·  {entry.Updated}",14,true),
                Note("Reason: "+entry.Reason+(entry.Note.Length>0?"  ·  "+entry.Note:"")),Gap(8));
            var resumeButton=Button("Resume session",()=>
            {
                var c=new PreviewCandidate(entry.CandidateId,entry.Candidate,"","","","",true,"","");
                HardwareCheck(()=>LaunchSession(c,true,PreviewModules.All,entry.Id));
            },true);
            resumeButton.IsEnabled=entry.CanResume;
            var closeButton=Button("Close as incomplete",()=>
            {
                if(!ThemedDialog.Confirm(this,"Close this session?","Completed results are kept. The session is marked incomplete and cannot be resumed.","Close session"))return;
                try{auth.CloseInterruptedReview(session,entry.Id,"Operator closed the session without resuming.");}
                catch(Exception ex){DiagnosticLog.Fault("interrupted-close",ex);Notice("The session could not be closed.");return;}
                Navigate("Testing");
            });
            line.Children.Add(Row(resumeButton,closeButton));line.Children.Add(Gap(12));
            list.Children.Add(line);
        }
        PageHost.Children.Insert(Math.Max(0,PageHost.Children.Count-1),Card(list));
    }
    private void HardwareCheck(Action? continueAction,string? practiceCandidateId=null)
    {
        // Fresh manual diagnostic, including when the operator chooses to repeat it.
        _practiceCheck=null;_precheckReused=false;_checkedGeneration=-1;
        ConsoleLink.ResetDiagnosticEvidence();
        ClearPage();Breadcrumb.Text="Workspace  /  Testing  /  Console pre-check";
        BackLink(()=>Navigate(_page));
        if(continueAction!=null)PageHeader("Console pre-check","Select the input mode and verify the controls before starting.",StepPills(2));
        else PageHeader("Console pre-check","Select the input mode and verify the controls before starting.");
        var mode=Select(new[]{"Physical console","Keyboard review"},0,260);
        string[] portsAvailable;
        try{portsAvailable=ConsoleLink.Ports();}catch{portsAvailable=[];}
        var currentPort=ConsoleLink.Get().Port;
        var activeIndex=Array.FindIndex(portsAvailable,p=>string.Equals(p,currentPort,StringComparison.OrdinalIgnoreCase));
        var ports=Select(portsAvailable,activeIndex>=0?activeIndex:portsAvailable.Length>0?0:-1,190);
        var connection=Text("Console not connected",15,true);
        var messages=Text("",13,false,B("#9B1226"));
        var labels=new Dictionary<string,TextBlock>();
        var names=new[]{"Red button","Green button","Blue button","Yellow button","White button","Low tone button","High tone button","Left pedal","Right pedal"};
        var pills=new Dictionary<string,Border>();
        UIElement ControlRow(int i,bool last)
        {
            var t=Text("Not tested",12,true,B("#6F5F62"));t.HorizontalAlignment=HorizontalAlignment.Center;
            var pill=new Border{Child=t,Background=B("#F3EEED"),CornerRadius=new CornerRadius(12),Padding=new Thickness(11,4,11,4),VerticalAlignment=VerticalAlignment.Center,MinWidth=92};
            labels[ConsoleLink.Controls[i]]=t;pills[ConsoleLink.Controls[i]]=pill;
            var line=new DockPanel{LastChildFill=true,Margin=new Thickness(0,9,0,9)};
            DockPanel.SetDock(pill,Dock.Right);line.Children.Add(pill);line.Children.Add(Text(names[i],14,true));
            return new Border{Child=line,BorderBrush=B("#F3ECEA"),BorderThickness=new Thickness(0,0,0,last?0:1)};
        }
        StackPanel Group(string title,int from,int to)
        {
            var group=new StackPanel();
            var head=Text(title.ToUpperInvariant(),11,true,B("#6F5F62"));head.Margin=new Thickness(0,0,0,4);group.Children.Add(head);
            for(int i=from;i<to;i++)group.Children.Add(ControlRow(i,i==to-1));
            return group;
        }
        var controls=new Grid();
        controls.ColumnDefinitions.Add(new ColumnDefinition());controls.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(40)});controls.ColumnDefinitions.Add(new ColumnDefinition());
        var leftGroup=Group("Buttons",0,5);var rightGroup=Group("Tone buttons and pedals",5,9);
        Grid.SetColumn(rightGroup,2);controls.Children.Add(leftGroup);controls.Children.Add(rightGroup);
        var axis=Text("Waiting for joystick data",13);
        var axisHead=Text("JOYSTICKS",11,true,B("#6F5F62"));axisHead.Margin=new Thickness(0,0,0,8);
        var axisBox=new Border{Child=axis,Background=B("#F7F3F2"),CornerRadius=new CornerRadius(10),Padding=new Thickness(14,12,14,12)};
        var acknowledgment=Check("I have checked the controls and will use fictional candidate data only.");
        int minX=4095,maxX=0,minY=4095,maxY=0;long generation=-1;
        bool connecting=false;
        bool Ready(ConsoleLink.Snapshot c)=>c.Fresh&&Released(c)&&c.Generation==generation&&
            c.Seen.Length==ConsoleLink.Controls.Length&&c.Invalid==0&&minX<1600&&maxX>2500&&minY<1600&&maxY>2500;
        var proceed=Button("Continue to session",()=>{
            var c=ConsoleLink.Get();
            bool physical=mode.SelectedIndex==0;
            if(connecting||continueAction==null||acknowledgment.IsChecked!=true||(physical&&!Ready(c)))
            {messages.Text="Complete the input verification before continuing.";return;}
            _consoleMode=physical;_checkedGeneration=physical?c.Generation:-1;_precheckReused=false;
            if(physical&&practiceCandidateId!=null)_practiceCheck=new(practiceCandidateId,c.Port,c.Generation);
            continueAction.Invoke();
        },true);
        var connect=Button("Connect",async ()=>{
            if(connecting||ports.SelectedItem is not string port)return;connecting=true;
            try{await Task.Run(()=>ConsoleLink.Connect(port));messages.Text="";}
            catch{messages.Text="Unable to open the selected port. Close other serial applications and retry.";}
            finally{connecting=false;}
        });
        var refresh=Button("Refresh ports",()=>{try{ports.ItemsSource=ConsoleLink.Ports();ports.SelectedIndex=ports.Items.Count>0?0:-1;messages.Text="";}catch{messages.Text="Ports could not be listed."; }});
        var disconnect=Button("Disconnect",async ()=>{if(connecting)return;connecting=true;try{await Task.Run(ConsoleLink.Disconnect);messages.Text="";}catch{messages.Text="Console is still closing; please wait.";}finally{connecting=false;}});
        void Update()
        {
            var c=ConsoleLink.Get();bool physical=mode.SelectedIndex==0;
            ports.IsEnabled=physical&&!connecting;connect.IsEnabled=physical&&!connecting&&ports.SelectedItem!=null;refresh.IsEnabled=physical&&!connecting;disconnect.IsEnabled=physical&&!connecting;
            connection.Text=c.Status+(c.Port.Length>0?" · "+c.Port:"");
            if(generation!=c.Generation||!c.Fresh)
            {
                minX=minY=4095;maxX=maxY=0;generation=c.Generation;
                if(physical&&acknowledgment.IsChecked==true)acknowledgment.IsChecked=false;
            }
            if(c.Fresh){minX=Math.Min(minX,c.X);maxX=Math.Max(maxX,c.X);minY=Math.Min(minY,c.Y);maxY=Math.Max(maxY,c.Y);}
            foreach(var k in labels.Keys)
            {
                labels[k].Text=c.Held.Contains(k)?"Pressed":c.Seen.Contains(k)?"Checked":"Not tested";
                labels[k].Foreground=B(c.Held.Contains(k)?"#B3162D":c.Seen.Contains(k)?"#14633F":"#6F5F62");
                pills[k].Background=B(c.Held.Contains(k)?"#FCEDED":c.Seen.Contains(k)?"#E1F3EA":"#F3EEED");
            }
            bool range=minX<1600&&maxX>2500&&minY<1600&&maxY>2500;
            bool centered=c.X is >1600 and <2500&&c.Y is >1600 and <2500;
            axis.Text=c.Fresh?$"Horizontal: {PsychomotorTesting.Core.JoystickState.Horizontal(c.X)}   Vertical: {PsychomotorTesting.Core.JoystickState.Vertical(c.Y)}   ·   "+(range?"Travel checked":"Move both joysticks through their range")+(centered?" · Centred":" · Release both joysticks"):"Waiting for joystick data";
            bool ready=Ready(c);
            proceed.IsEnabled=!connecting&&continueAction!=null&&acknowledgment.IsChecked==true&&(!physical||ready);
            if(physical&&c.Invalid>0)messages.Text="Unexpected serial messages. Verify firmware protocol, then reconnect.";
            acknowledgment.Content=physical?"I have checked the controls and will use fictional candidate data only.":"Keyboard simulation only. I will use fictional candidate data.";
        }
        mode.SelectionChanged+=(_,_)=>{acknowledgment.IsChecked=false;Update();}; acknowledgment.Checked+=(_,_)=>Update();acknowledgment.Unchecked+=(_,_)=>Update();
        ports.SelectionChanged+=(_,_)=>Update();
        _diagnosticUpdate=Update;
        Add(Card(Stack(Heading("Input configuration"),Gap(),Field("Input mode",mode),Field("Serial port",ports),
            Row(connect,refresh,disconnect),Gap(),connection,messages)));
        Add(Card(Stack(Heading("Live input diagnostic"),Note("Press and release every button and pedal, move both joysticks in both directions, then release all controls."),Gap(18),controls,Gap(22),axisHead,axisBox,Gap(20),acknowledgment,Gap(16),Row(proceed,Button("Back",()=>Navigate(_page))))));
        Update();
    }
    private readonly Dictionary<string,List<AssessmentModuleSummary>> _reviewRows=new();
    // A short file lock (for example a virus scanner reading the database) must not lose a finished module
    // and stop the rest of a one hour assessment. The save is one transaction, so a second try cannot duplicate it.
    private static async Task SaveModuleResult(StagingAuthentication auth,AssessmentReviewGrant grant,ReviewModuleResult result)
    {
        for(int attempt=1;;attempt++)
        {
            try{await Task.Run(()=>auth.AppendAssessmentModule(grant,result.Code,result.Completed,result.Summary,result.Payload));return;}
            catch(Exception ex) when (attempt<3&&(ex is Microsoft.Data.Sqlite.SqliteException||ex is IOException))
            {DiagnosticLog.Fault("assessment-module-save-retry",ex);await Task.Delay(500);}
        }
    }
    private static PreviewSession ToPreviewSession(AssessmentReviewSummary s)=>new(s.Id,s.CandidateId,s.Candidate,s.Mode,s.Date,s.Status,s.Reason,s.Modules);

    private async void LaunchSession(PreviewCandidate candidate,bool full,ModuleDefinition[] modules,string? resumeId=null)
    {
        if(_ending||_loading||_verifying||_modalOpen)return;
        if(_consoleMode)
        {
            var c=ConsoleLink.Get();
            if(!c.Fresh||!Released(c)||c.Generation!=_checkedGeneration||c.Invalid!=0||c.Seen.Length!=ConsoleLink.Controls.Length)
            {Notice("Console not ready. Release all controls; repeat the pre-check if the connection changed.");return;}
        }
        using var power=AssessmentPowerScope.TryAcquire();
        if(power is null){ThemedDialog.Info(this,"Assessment not started","Windows did not accept the keep-awake request. Check the computer power settings and retry.");return;}
        var mode=full?"Full assessment":"Practice";
        string id="RV-"+Guid.NewGuid().ToString("N").ToUpperInvariant();
        AssessmentReviewGrant? grant=null;
        var rows=new List<AssessmentModuleSummary>();
        bool completed=false;string reason="Operator ended the review.";
        bool persisted=true,paused=false,resumeFailed=false;
        ReviewResume? resume=null;CheckpointWriter? writer=null;int first=0;
        AssessmentShell shell=new(this);
        _modalOpen=true;PageHost.IsEnabled=false;
        try
        {
            shell.Show();shell.ShowStatus("Preparing assessment...");
            Notice("Preparing assessment...");
            if(Live&&resumeId is not null)
            {
                try{resume=await Task.Run(()=>_auth!.ResumeAssessmentReview(_session!,resumeId));}
                catch(InvalidOperationException ex){resumeFailed=true;ThemedDialog.Info(shell,"Session cannot be resumed",ex.Message);}
                catch(UnauthorizedAccessException ex){resumeFailed=true;ThemedDialog.Info(shell,"Session cannot be resumed",ex.Message);}
                if(resume is not null)
                {
                    grant=resume.Grant;id=grant.Id;first=resume.CompletedCodes.Length;
                    rows.AddRange(await Task.Run(()=>_auth!.GetAssessmentModules(_session!,id)));
                }
            }
            else if(Live){grant=await Task.Run(()=>_auth!.BeginAssessmentReview(_session!,candidate.Id,full,modules.Select(m=>m.Code).ToArray()));id=grant.Id;}
            if(grant is not null&&full){var g=grant;writer=new CheckpointWriter((code,json)=>_auth!.SaveAssessmentCheckpoint(g,code,json));}
            for(int i=first;i<modules.Length&&!resumeFailed;i++)
            {
                var module=modules[i];
                if(!await shell.AskAsync($"{module.Name}",
                    $"Module {i+1} of {modules.Length}. Operator: ensure the candidate is ready. Instructions follow; practice can be skipped in full assessments. Input: {(_consoleMode?"Physical console":"Keyboard review")}.",
                    "Continue to instructions",_consoleMode)){reason=shell.Reason;break;}
                shell.ShowStatus("Module in progress...");
                ModuleCheckpoint? progress=writer is null?null:new(resume is not null&&resume.CheckpointCode==module.Code?resume.CheckpointJson:null,json=>writer!.Post(module.Code,json));
                ReviewModuleResult result=ReviewRunner.Run(shell,module.Code,full,_runs,_consoleMode,_checkedGeneration,_precheckReused,progress);
                if(writer is not null)await writer.FlushAsync();
                if(!result.Completed&&full&&grant is not null)
                {
                    // A valid reason keeps the session so it can be resumed; the unfinished module is not stored.
                    var stop=result.EndReason??"Technical or timing issue: the module did not complete.";
                    if(EndReasons.CanResume(stop)){reason=stop;break;}
                }
                shell.ShowStatus("Saving result...");
                if(grant is not null)await SaveModuleResult(_auth!,grant,result);
                rows.Add(new(result.Code,result.Completed,result.Summary,result.Payload));
                if(_consoleMode&&result.Completed&&result.VerifiedGeneration>=0)
                {
                    _checkedGeneration=result.VerifiedGeneration;
                    var verified=ConsoleLink.Get();
                    if(!full&&verified.Fresh&&verified.Generation==_checkedGeneration&&verified.Invalid==0&&verified.Seen.Length==ConsoleLink.Controls.Length)
                        _practiceCheck=new(candidate.Id,verified.Port,_checkedGeneration);
                }
                if(!result.Completed)
                {
                    reason=result.EndReason??"Module incomplete or interrupted. Remaining modules were not started.";
                    if(result.EndReason is null)ThemedDialog.Info(shell,"Module incomplete","The remaining modules will not start. Completed results are retained.");
                    break;
                }
            }
            completed=rows.Count==modules.Length&&rows.All(r=>r.Completed);
        }
        catch(UnauthorizedAccessException){reason="Review authorization expired or access denied.";persisted=false;}
        catch(Exception ex){DiagnosticLog.Fault("assessment-workflow",ex);reason="Technical or timing issue: the review was interrupted by a storage or module error.";persisted=false;}
        finally
        {
            shell.ShowStatus("Finishing assessment...");
            if(grant is not null)
            {
                try
                {
                    if(!completed&&full&&EndReasons.CanResume(reason)){await Task.Run(()=>_auth!.PauseAssessmentReview(grant,reason));paused=true;}
                    else await Task.Run(()=>_auth!.FinishAssessmentReview(grant,completed,reason));
                }
                catch(Exception ex){DiagnosticLog.Fault("assessment-finalize",ex);persisted=false;}
            }
            shell.Finish();
            _modalOpen=false;PageHost.IsEnabled=true;
        }
        if(!Live)
        {
            _reviewRows[id]=rows;
            _sessions.Add(new(id,candidate.Id,candidate.Name,mode,DateTime.Today.ToString("yyyy-MM-dd"),
                completed?"Completed":"Incomplete",completed?"":reason,string.Join(", ",modules.Select(m=>m.Code))));
        }
        else
        {
            // Recheck account authorization after the review; elapsed time never signs out.
            _modalOpen=true;PageHost.IsEnabled=false;
            try
            {
                if(!await Task.Run(()=>_auth!.IsSessionValid(_session!))){ReturnToLogin(this,new RoutedEventArgs());return;}
                var saved=await Task.Run(()=>_auth!.SearchAssessmentReviews(_session!,"",null,null,0,6));
                _sessions.Clear();_sessions.AddRange(saved.Rows.Reverse().Select(ToPreviewSession));_reviewTotal=saved.Total;
            }
            catch(Exception ex){DiagnosticLog.Fault("review-list-refresh",ex);Notice("Review list refresh failed. Open Results & reports to retry.");}
            finally{_modalOpen=false;PageHost.IsEnabled=true;}
        }
        Navigate(paused||resumeFailed?"Testing":"Results & reports");
        if(resumeFailed)Notice("The session could not be resumed. Check its status under Interrupted sessions.");
        else if(!persisted)Notice("Review storage or module error. Check saved session status before continuing.");
        else if(paused){FooterStatus.Text="Session paused; it can be resumed within 24 hours.";Toast("Session paused. Resume it from Session setup within 24 hours.");}
        else if(completed)Notice("Review completed.");
        else{FooterStatus.Text="Review ended; completed modules retained.";Toast("Review ended. Completed modules are retained.");}
    }
    private void Results()
    {
        PageHeader("Results & reports","Review stored development metrics. Hardware and keyboard results are development records, not validated assessments.");
        var filter=Select(new[]{"All sessions","Practice","Full assessment"},0,220);
        var search=Input("",300);
        var table=SessionTable(_sessions);
        var searchField=Field("Search candidate, ID or date",search);search.Width=double.NaN;search.HorizontalAlignment=HorizontalAlignment.Stretch;search.Height=filter.Height=44;
        var filterField=Field("Session type",filter);filter.Width=double.NaN;filter.HorizontalAlignment=HorizontalAlignment.Stretch;
        Add(Columns(searchField,filterField,3,1));
        var detail=Button("Open session",()=>{if(table.SelectedItem is PreviewSession s)SessionDetail(s);},true);
        detail.IsEnabled=false;table.SelectionChanged+=(_,_)=>detail.IsEnabled=table.SelectedItem is PreviewSession;
        void Refresh(){table.ItemsSource=_sessions.Where(s=>(filter.SelectedIndex==0||s.Mode==(string)filter.SelectedItem)
            && (s.Candidate+" "+s.CandidateId+" "+s.Date).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)).Reverse().ToArray();}
        if(Live)
        {
            var paging=BindPaging<PreviewSession>(rows=>table.ItemsSource=rows,page=>ReviewPage(page,search.Text,filter.SelectedIndex==0?null:(string?)filter.SelectedItem),search,filter);
            Add(Card(Stack(Heading("Sessions"),Gap(8),paging.Wrap(table),paging.Controls,Gap(),Row(detail))));
            paging.Refresh();
        }
        else
        {
            filter.SelectionChanged+=(_,_)=>Refresh();search.TextChanged+=(_,_)=>Refresh();
            Add(Card(Stack(Heading("Sessions"),Gap(8),table,Gap(),Row(detail))));
        }
        if(Live&&CanEdit)Add(Card(Stack(Heading("Anonymised aggregate export"),Note("Module completion counts only; no candidate identity, individual scores or timestamps."),Gap(),Button("Export aggregate CSV",ExportAggregate))));
        Add(Card(Stack(Heading("Example assessment report"),Gap(5),Note("Fictional candidate and synthetic results. Review the report layout without taking an assessment."),
            Gap(12),Button("Open sample report",()=>ShowDemoReport(),true))));
    }
    private async void ExportAggregate()
    {
        if(!Live||!CanEdit||_modalOpen)return;_modalOpen=true;
        try
        {
            var target=new Microsoft.Win32.SaveFileDialog{Filter="CSV report (*.csv)|*.csv",FileName="ARSL-aggregate.csv",AddExtension=true,OverwritePrompt=false};
            if(target.ShowDialog(this)!=true)return;
            var busy=BusyToast("Saving CSV…");
            try{await Task.Run(()=>{
                var lines=_auth!.GetAnonymousModuleCounts(_session!);
                using var f=new System.IO.FileStream(target.FileName,System.IO.FileMode.CreateNew,System.IO.FileAccess.Write,System.IO.FileShare.None);
                using var writer=new System.IO.StreamWriter(f,new System.Text.UTF8Encoding(true));foreach(var line in lines)writer.WriteLine(line);
            });}
            finally{busy.Close();}
            Toast("Aggregate CSV saved.",ToastKind.Success);
        }
        catch(Exception ex){DiagnosticLog.Fault("aggregate-export",ex);ThemedDialog.Info(this,"Export failed","Choose a new filename and check administrator authorization.");}
        finally{_modalOpen=false;}
    }
    private async void SessionDetail(PreviewSession s)
    {
        if(_modalOpen)return;long version=_pageVersion;
        IReadOnlyList<AssessmentModuleSummary> outcomes;string norm="Not available";
        var opening=Live?BusyToast("Opening report…"):NoToast;
        try{outcomes=Live?await Task.Run(()=>_auth!.GetAssessmentModules(_session!,s.Id)):(_reviewRows.GetValueOrDefault(s.Id)??new List<AssessmentModuleSummary>());
            norm=Live?(await Task.Run(()=>_auth!.GetCandidate(_session!,s.CandidateId)))?.NormGroup??"Not available":_candidates.FirstOrDefault(c=>c.Id==s.CandidateId)?.NormGroup??"Not available";}
        catch(UnauthorizedAccessException){ReturnToLogin(this,new RoutedEventArgs());return;}
        catch{Notice("Review data unavailable.");return;}
        finally{opening.Close();}
        if(!_ending&&version==_pageVersion)ShowReport(s,outcomes,norm,false);
    }
    // One detail line of a report on screen: "Label: value" as two columns with a thin line under it, or a plain note.
    // The same rule is used by the PDF (ReportPdfBuilder), so the screen and the PDF read the same way.
    private static FrameworkElement ReportLine(string line)
    {
        var border=new Border{BorderBrush=PreviewUi.BorderBrush,BorderThickness=new Thickness(0,0,0,1),Padding=new Thickness(0,7,0,7)};
        int cut=line.IndexOf(": ",StringComparison.Ordinal);
        if(cut<=0||cut>48){border.Child=Note(line);return border;}
        var grid=new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(260)});
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        var label=Note(line[..cut]);var value=Text(line[(cut+2)..],13);Grid.SetColumn(value,1);
        grid.Children.Add(label);grid.Children.Add(value);
        border.Child=grid;return border;
    }
    private void ShowReport(PreviewSession s,IReadOnlyList<AssessmentModuleSummary> outcomes,string norm,bool demo)
    {
        ClearPage();Breadcrumb.Text="Workspace  /  Results & reports  /  "+(demo?"Sample report":s.Id);
        BackLink(()=>Navigate("Results & reports"));
        PageHeader(demo?"Sample Assessment Report":"Assessment Report",demo?"Fictional example — not a stored candidate or assessment.":s.Id+"  •  "+s.Date);
        var report=BuildReport(s,outcomes,norm,demo);
        Add(Card(Stack(Heading(report.Organization),Gap(5),Text(s.Candidate,24,true),
            Note(s.CandidateId+"  •  "+s.Mode),Gap(10),
            Row(Field("Session",Text(s.Id)),Field("Date",Text(s.Date)),Field("Current norm group",Text(norm)),Field("Status",Text(s.Status))),
            Status(report.Warning,true),Note(string.IsNullOrWhiteSpace(report.Reason)?"No interruption recorded.":"Interruption: "+report.Reason),Gap(8),
            demo?Row(Button("Save sample PDF",()=>ExportSample(report),true)):
                Live&&CanEdit&&outcomes.Count>0?Row(Button("Save PDF",()=>ExportReview(s,outcomes,false,norm),true),Button("Export CSV",()=>ExportReview(s,outcomes,true,norm))):
                Note("Export is available to administrators for saved reviews with recorded results."))));
        foreach(var section in report.Sections)
        {
            var content=Stack(Heading(section.Title),Gap(6),Text(section.Summary,16,true),Gap(5),Note(section.Status));
            content.Children.Add(Gap(6));
            foreach(var line in section.Lines)if(!string.IsNullOrWhiteSpace(line))content.Children.Add(ReportLine(line));
            if(section.RunTimes is { } times)
            {
                content.Children.Add(Gap(10));content.Children.Add(Text("Comparable scored run durations",15,true));
                double max=Math.Max(1,times.Max(x=>x??0));
                for(int i=0;i<times.Length;i++)
                {
                    var row=new DockPanel{Margin=new Thickness(0,3,0,3)};
                    var label=Text("Run "+(i+1),12);label.Width=66;DockPanel.SetDock(label,Dock.Left);row.Children.Add(label);
                    var value=Text(times[i] is double v?$"{v:0.00} s":"Not comparable",12);value.Width=110;DockPanel.SetDock(value,Dock.Right);row.Children.Add(value);
                    var track=new Grid{Background=B("#F0E8E6"),Height=11,VerticalAlignment=VerticalAlignment.Center};
                    if(times[i] is double t)
                    {
                        var bar=new Border{Background=Red,CornerRadius=new CornerRadius(3),HorizontalAlignment=HorizontalAlignment.Left};
                        track.SizeChanged+=(_,_)=>bar.Width=Math.Max(0,track.ActualWidth*t/max);
                        track.Children.Add(bar);
                    }
                    row.Children.Add(track);content.Children.Add(row);
                }
            }
            Add(Card(content));
        }
        Add(Card(Stack(Heading("Interpretation"),Gap(7),Note(report.Interpretation),Gap(12),Button("Back to results",()=>Navigate("Results & reports")))));
    }
    private void Settings()
    {
        var tabs=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(var section in new[]{"Users & roles","Hardware & calibration","Norms","Backup & restore"})
        {
            var name=section;var b=Button(name,()=>{_settingsSection=name;Navigate("Settings");},false);
            b.SetResourceReference(FrameworkElement.StyleProperty,_settingsSection==name?"WorkspacePillOn":"WorkspacePill");
            b.MinHeight=34;b.Height=34;b.Padding=new Thickness(15,0,15,0);b.FontSize=13;b.FontWeight=_settingsSection==name?FontWeights.SemiBold:FontWeights.Normal;
            b.Margin=new Thickness(tabs.Children.Count==0?0:8,0,0,0);
            tabs.Children.Add(b);
        }
        PageHeader("System settings","Administration and system configuration screens.",tabs);
        switch(_settingsSection)
        {
            
            case "Users & roles": Users(); break;
            case "Hardware & calibration": Calibration(); break;
            case "Norms": Norms(); break;
            case "Backup & restore": Backup(); break;
            
        }
    }
    private void Users()
    {
        if(Live){LoadLiveUsers();return;}
        var username=Input();var role=Select(new[]{"Administrator","Operator"});var status=Note("");
        var table=Table(_accounts.ToArray(),("Account","Username",1.5),("Role","Role",1),("State","Status",1));
        Add(Card(Stack(Heading("User accounts"),Gap(),table,Gap(),Row(Field("Preview username",username),Field("Role",role)),
            Button("Add preview user",()=>{if(string.IsNullOrWhiteSpace(username.Text)||_accounts.Any(a=>a.Username.Equals(username.Text.Trim(),StringComparison.OrdinalIgnoreCase)))
                {status.Text="Enter a unique fictional username.";return;}
                _accounts.Add(new(username.Text.Trim(),(string)role.SelectedItem,"Preview only"));table.ItemsSource=_accounts.ToArray();username.Clear();
                status.Text="Preview entry added. No account or credentials were created.";},true),Gap(),status,Gap(),
            Note("Password setup, role enforcement, lockouts and audit logs will be connected to the authentication service. No credentials are stored here."))));
        Add(Card(Stack(Heading("Role permissions"),Gap(),Text("Administrator",14,true),Note("User management, company profile, calibration, norms, backup and operator functions."),
            Gap(),Text("Operator",14,true),Note("Candidate registration, assessments, results and report access. No system configuration access."))));
    }
    private async void LoadLiveUsers()
    {
        var placeholder=Card(Stack(Heading("User accounts"),Gap(),Note("Loading accounts...")));
        Add(placeholder);
        try
        {
            var rows=await Task.Run(()=>_auth!.ListAccounts(_session!));
            if(_ending||!PageHost.Children.Contains(placeholder))return;
            var table=Table(rows,("Username","Username",1.5),("Role","Role",1),("Status","Status",1));
            void OpenEditor(AccountSummary? account)
            {
                var dialog=new AccountSetupWindow(account is null?"Create operator account":"Edit operator account",
                    (u,p)=>{if(account is null)_auth!.CreateOperator(_session!,u,p);
                    else _auth!.UpdateOperator(_session!,account.Id,u,p.Length==0?null:p);},
                    account?.Username??"",account is not null){Owner=this};
                var saved=false;
                _modalOpen=true;try{saved=dialog.ShowDialog()==true;}finally{_modalOpen=false;}
                _=VerifySession();if(!_ending){Navigate("Settings");if(saved)Toast(account is null?"Operator account created.":"Operator account updated.",ToastKind.Success);}
            }
            var edit=Button("Edit operator",()=>{if(table.SelectedItem is AccountSummary a)OpenEditor(a);});
            var remove=Button("Delete operator",async ()=>{
                if(table.SelectedItem is not AccountSummary a || a.Role!="Operator" || !a.Enabled)return;
                if(!ThemedDialog.Confirm(this,"Delete operator","Remove access for "+a.Username+"? Historical account and audit records will be retained. This cannot be undone here.","Delete operator"))return;
                var removing=BusyToast("Removing operator…");
                try{await Task.Run(()=>_auth!.RemoveOperator(_session!,a.Id));if(!_ending){Navigate("Settings");Toast("Operator removed.",ToastKind.Success);}}
                catch(UnauthorizedAccessException){if(!_ending)ReturnToLogin(this,new RoutedEventArgs());}
                catch{Notice("Operator could not be removed.");}
                finally{removing.Close();}
            });
            void Selection(){var valid=table.SelectedItem is AccountSummary a && a.Role=="Operator" && a.Enabled;edit.IsEnabled=remove.IsEnabled=valid;}
            table.SelectionChanged+=(_,_)=>Selection();Selection();
            placeholder.Child=Stack(Heading("User accounts"),Gap(),table,Gap(),
                Row(Button("Create operator account",()=>OpenEditor(null),true),edit,remove),
                Note("Select an active operator to change their username, reset their password or remove access. Removed accounts are retained for audit history."));
        }
        catch(UnauthorizedAccessException){if(!_ending)ReturnToLogin(this,new RoutedEventArgs());}
        catch{if(!_ending)placeholder.Child=Status("Accounts could not be loaded.",true,true);}
    }
    private void Calibration()
    {
        Add(Card(Stack(Heading("Console configuration"),Gap(),Status(ConsoleLink.Fresh?"Console connected · "+ConsoleLink.Get().Port:"Console not connected",!ConsoleLink.Fresh,true),
            Gap(),Note("USB serial connection and live control verification. Calibration is performed before each coordination run."),Gap(),Button("Open input diagnostic",()=>HardwareCheck(null),true))));
    }
    private void Norms()
    {
        Add(Card(Stack(Heading("Norm groups and versions"),Gap(),Status("No approved normative tables installed.",true),Gap(),
            Table(CandidateNormGroups.All.Select(group=>new ModuleResultRow(group,"—","—","—","Not installed")),("Norm group","Module",1.5),("Version","Raw",1),("State","Status",1.4)),
            Gap(),Row(Button("Import approved norms (pending)",null),Button("Validate / activate (pending)",null)),Gap(),
            Note("Historical raw results must remain unchanged. Re-scoring will require approved norms, an audit record and a new result version."))));
    }
    private static string CapacityBytes(long bytes)
    {
        if(bytes>=1_000_000_000_000)return $"{bytes/1_000_000_000_000d:0.##} TB";
        if(bytes>=1_000_000_000)return $"{bytes/1_000_000_000d:0.##} GB";
        if(bytes>=1_000_000)return $"{bytes/1_000_000d:0.##} MB";
        return $"{bytes/1000d:0.##} KB";
    }
    private async void BackupReminder()
    {
        try
        {
            var last=await Task.Run(()=>_auth!.LastBackupUtc(_session!));
            if(_ending)return;
            if(last is null)Notice("No backup has been made yet. Create one in Settings, Backup & restore.");
            else if(DateTimeOffset.UtcNow-last.Value>TimeSpan.FromDays(7))Notice("The last backup is older than 7 days. Create a new one in Settings, Backup & restore.");
        }
        catch(Exception ex){DiagnosticLog.Fault("backup-reminder",ex);}
    }
    private async void Backup()
    {
        if(Live&&CanEdit)
        {
            try
            {
                var info=await Task.Run(()=>_auth!.GetDatabaseCapacity(_session!));
                if(_ending||_page!="Settings"||_settingsSection!="Backup & restore")return;
                Add(Card(Stack(Heading("Database storage"),Gap(),
                    Row(Field("Encrypted database size",Text(CapacityBytes(info.FileBytes),20,true)),Field("Available disk space",Text(info.FreeDiskBytes is long free?CapacityBytes(free):"Unavailable",20,true))),
                    Row(Field("Registered candidates",Text(info.CandidateCount.ToString("N0"),18,true)),Field("Completed full assessments",Text(info.CompletedAssessments.ToString("N0"),18,true)),Field("All sessions",Text(info.TotalSessions.ToString("N0"),18,true))),
                    Note("Engine file limit: "+CapacityBytes(info.MaximumBytes)+" · Page size: "+info.PageSize+" bytes."),
                    Note("Available space is shared with Windows and other applications. Reserve room for backups and exports; actual result sizes depend on recorded input."),
                    Gap(),Button("Refresh storage information",()=>Navigate("Settings")))));
            }
            catch(UnauthorizedAccessException){ReturnToLogin(this,new RoutedEventArgs());return;}
            catch{Add(Card(Stack(Heading("Database storage"),Note("Storage information unavailable. Reopen this page to retry."))));}
        }
        DateTimeOffset? lastBackup=null;var lastKnown=false;
        if(Live&&CanEdit)
        {
            try{lastBackup=await Task.Run(()=>_auth!.LastBackupUtc(_session!));lastKnown=true;}
            catch(UnauthorizedAccessException){ReturnToLogin(this,new RoutedEventArgs());return;}
            catch(Exception ex){DiagnosticLog.Fault("last-backup",ex);}
            if(_ending||_page!="Settings"||_settingsSection!="Backup & restore")return;
        }
        var lastText=!lastKnown?"Last backup: unavailable.":lastBackup is null?"Last backup: none yet. Create one now.":"Last backup: "+lastBackup.Value.ToLocalTime().ToString("dd MMM yyyy HH:mm",System.Globalization.CultureInfo.InvariantCulture)+(DateTimeOffset.UtcNow-lastBackup.Value>TimeSpan.FromDays(7)?". It is older than 7 days, create a new one.":".");
        Add(Card(Stack(Heading("Encrypted local backup"),Gap(),Note(lastText),Gap(),
            Note("Creates a verified copy of the encrypted database and its protected key envelope. This backup is recoverable only under the original Windows identity. Store it securely and test recovery before production."),Gap(),
            Button("Create encrypted backup",Live?async ()=> {
                if(_modalOpen)return;
                var dialog=new Microsoft.Win32.SaveFileDialog{Filter="Encrypted review backup (*.zip)|*.zip",FileName="ARSL-backup-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".zip",AddExtension=true,OverwritePrompt=true};
                if(dialog.ShowDialog(this)!=true)return;
                var busy=NoToast;
                try{_modalOpen=true;busy=BusyToast("Creating encrypted backup…");FooterStatus.Text="Creating encrypted backup…";await Task.Run(()=>_auth!.CreateHardwareReviewBackup(_session!,dialog.FileName));busy.Close();Notice("Encrypted backup created and verified (identical copy checked).");}
                catch(UnauthorizedAccessException){ReturnToLogin(this,new RoutedEventArgs());}
                catch{Notice("Backup failed. Choose a new destination and ensure the database is not in use.");}
                finally{busy.Close();_modalOpen=false;}
            }:null,true),Gap(),
            Button("Create portable encrypted backup",Live?async ()=>{
                if(_modalOpen)return;
                _modalOpen=true;
                try
                {
                    var target=new Microsoft.Win32.SaveFileDialog{Filter="Portable encrypted backup (*.zip)|*.zip",FileName="ARSL-portable-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".zip",AddExtension=true,OverwritePrompt=false};
                    if(target.ShowDialog(this)!=true)return;
                    var key=new RecoveryKeyDialog(this,StagingAuthentication.NewRecoveryKey());
                    if(key.ShowDialog()!=true)return;
                    FooterStatus.Text="Creating portable encrypted backup…";
                    var making=BusyToast("Creating portable encrypted backup…");
                    try{await Task.Run(()=>_auth!.CreatePortableBackup(_session!,target.FileName,key.KeyText));}finally{making.Close();}
                    ThemedDialog.Info(this,"Portable backup saved and verified","The copy was checked against the database. Keep the recovery key separate from the backup. Without the key the backup cannot be opened. Keep the backup on another drive, not on the same disk.");
                }
                catch(Exception ex){DiagnosticLog.Fault("portable-backup",ex);ThemedDialog.Info(this,"Backup not saved","Choose a new writable destination and finish any active assessment.");}
                finally{_modalOpen=false;}
            }:null,true),Gap(),Note("Restore and moving to another computer: use the portable backup. Install the software on the new computer, open it, and on the sign in screen choose Restore from backup. It is offered only while no administrator exists, so existing data is never overwritten."),Gap(),
            Button("Restore on this computer",()=>ThemedDialog.Info(this,"Restore on this computer","Restore needs an empty profile. Close the application, run Reset_Login_Data.bat (it moves the current data aside and deletes nothing), open the application and choose Restore from backup on the sign in screen. Use the recovery key of the portable backup."),false))));
    }
    private void About()
    {
        PageHeader("About","Psychomotor Testing  ·  Company and manufacturer information");
        var tabs=Row(Button("Company information",()=>{_aboutSection="Company";Navigate("About");},_aboutSection=="Company"),
            Button("Manufacturer information",()=>{_aboutSection="Manufacturer";Navigate("About");},_aboutSection=="Manufacturer"));
        Add(tabs,Gap(6));
        if(_aboutSection=="Company")CompanyAbout();else ManufacturerAbout();
        Add(Card(Stack(Heading("Application"),Gap(),Text("Psychomotor Testing",17,true),
            Note("Software version: 1.1.0 (hardware review)"),Note("Hardware and firmware version: not connected"))));
    }
    private string _aboutSection="Company";

    private static FrameworkElement InfoValue(string label,string value)
    {
        var panel=Stack(Text(label,12,true,B("#6F5F62")),Gap(5),
            SelectableInfo(string.IsNullOrWhiteSpace(value)?"Not configured":value,16));
        panel.Margin=new Thickness(0,12,18,15);
        return panel;
    }
    private static TextBox SelectableInfo(string value,double size)
    {
        return new TextBox{Text=value,IsReadOnly=true,IsReadOnlyCaretVisible=true,FontSize=size,
            FontWeight=FontWeights.SemiBold,Foreground=Ink,Background=Brushes.Transparent,BorderThickness=new Thickness(0),
            Padding=new Thickness(0),MinHeight=0,TextWrapping=TextWrapping.Wrap,
            Style=new Style(typeof(TextBox))};
    }
    private static FrameworkElement InfoDivider()=>new Border{Height=1,Background=B("#EBE3E1"),Margin=new Thickness(0,7,0,7)};
    private static Image ProfileLogo(string filename,double width,double height)
    {
        return new Image{Source=new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/Images/"+filename)),
            Width=width,Height=height,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};
    }
    private void CompanyAbout()
    {
        var header=new DockPanel{LastChildFill=true};
        if(CanEdit)
        {
            var edit=Button("Edit information",EditCompanyAbout);
            edit.VerticalAlignment=VerticalAlignment.Center;
            DockPanel.SetDock(edit,Dock.Right);header.Children.Add(edit);
        }
        var identity=new StackPanel{Orientation=Orientation.Vertical};
        identity.Children.Add(ProfileLogo("AlliedLogo.png",250,76));
        identity.Children.Add(Gap(14));
        identity.Children.Add(SelectableInfo(_organization,25));
        header.Children.Add(identity);
        Add(Card(Stack(header,Gap(16),InfoDivider(),
            Columns(InfoValue("Testing centre",_branch),InfoValue("Contact number",_phone)),
            InfoDivider(),
            Columns(InfoValue("Email address",_email),InfoValue("Website",_website)),
            InfoDivider(),
            InfoValue("Head office address",_address)),28));
    }
    private static StackPanel WideInputField(string label,TextBox input)
    {
        var field=Field(label,input);
        input.Width=double.NaN;input.HorizontalAlignment=HorizontalAlignment.Stretch;
        field.Margin=new Thickness(0,0,0,14);
        return field;
    }
    private void EditCompanyAbout()
    {
        if(!CanEdit || _ending)return;
        ClearPage();Breadcrumb.Text="Workspace  /  About  /  Edit company";
        void GoBack()=>Navigate("About");
        BackLink(GoBack);
        PageHeader("Edit company information","Update the Allied Rental Services profile.");
        var name=Input(_organization);name.MaxLength=160;
        var branch=Input(_branch);branch.MaxLength=120;
        var address=Input(_address);address.MaxLength=500;address.TextWrapping=TextWrapping.Wrap;address.AcceptsReturn=true;address.MinHeight=76;
        var phone=Input(_phone);phone.MaxLength=80;
        var email=Input(_email);email.MaxLength=200;
        var website=Input(_website);website.MaxLength=200;
        var status=Text("",13,false,B("#9B1226"));Button? save=null;Button? back=null;Border? form=null;
        async void Save()
        {
            if(_ending || !CanEdit)return;
            var profile=new OrganizationRecord(name.Text.Trim(),branch.Text.Trim(),address.Text.Trim(),phone.Text.Trim(),email.Text.Trim(),website.Text.Trim());
            if(profile.Name.Length==0){status.Text="Enter a company name.";return;}
            Motion.SetBusy(save!,true,"Saving…");back!.IsEnabled=false;
            try
            {
                if(Live)await Task.Run(()=>_auth!.SaveOrganization(_session!,profile));
                if(_ending)return;
                _organization=profile.Name;_branch=profile.Branch;_address=profile.Address;
                _phone=profile.Phone;_email=profile.Email;_website=profile.Website;CompanyLabel.Text=_organization;
                if(PageHost.Children.Contains(form!))Navigate("About");
                Notice("Company information saved.");
            }
            catch(ArgumentException ex){status.Text=ex.Message;}
            catch(UnauthorizedAccessException){if(!_ending)ReturnToLogin(this,new RoutedEventArgs());}
            catch{status.Text="Company profile could not be saved.";}
            finally{Motion.SetBusy(save!,false);back!.IsEnabled=true;}
        }
        save=Button("Save information",Save,true);back=Button("Back",GoBack);
        form=Card(Stack(Heading("Company profile"),Gap(18),
            WideInputField("Company name",name),
            Columns(WideInputField("Testing centre",branch),WideInputField("Contact number",phone)),
            Columns(WideInputField("Email address",email),WideInputField("Website",website)),
            WideInputField("Head office address",address),status,Gap(),Row(save,back)),28);
        Add(form);
    }
    private void ManufacturerAbout()
    {
        // Fixed manufacturer build metadata; both roles see exactly the same read-only layout.
        var logo=ProfileLogo("EnduraLogo.png",226,226);
        var logoFrame=new Border{Background=Brushes.Black,CornerRadius=new CornerRadius(13),Width=226,Height=226,
            Child=logo,ClipToBounds=true,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,
            Margin=new Thickness(0,0,30,0)};
        var header=new DockPanel{LastChildFill=true};
        DockPanel.SetDock(logoFrame,Dock.Left);header.Children.Add(logoFrame);
        var identity=Stack(SelectableInfo(_manufacturer.Name,26),Gap(4),Note("Console and software manufacturer"),Gap(16),
            InfoDivider(),Columns(InfoValue("Contact number",_manufacturer.Phone),InfoValue("Support email",_manufacturer.Contact)),
            InfoDivider(),Columns(InfoValue("Website",_manufacturer.Website),InfoValue("Location",_manufacturer.Address)));
        identity.VerticalAlignment=VerticalAlignment.Center;
        header.Children.Add(identity);
        Add(Card(header,28));
    }
}
