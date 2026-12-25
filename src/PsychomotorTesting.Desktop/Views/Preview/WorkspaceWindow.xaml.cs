using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using PsychomotorTesting.Desktop.Hardware;
using PsychomotorTesting.Infrastructure.Authentication;
using PsychomotorTesting.Desktop.Views.Authentication;
using static PsychomotorTesting.Desktop.Views.Preview.PreviewUi;

namespace PsychomotorTesting.Desktop.Views.Preview;

public partial class WorkspaceWindow : Window
{
    private readonly List<PreviewCandidate> _candidates = [];
    private readonly List<PreviewSession> _sessions = [];
    private readonly List<PreviewAccount> _accounts = [new("Demo administrator","Administrator","Preview")];
    private readonly Dictionary<string,Button> _nav = new();
    private PreviewCandidate? _selected;
    private string _role = "Administrator";
    private string _organization = OrganizationRecord.Default.Name, _branch = "", _address = OrganizationRecord.Default.Address;
    private string _phone=OrganizationRecord.Default.Phone,_email=OrganizationRecord.Default.Email,_website=OrganizationRecord.Default.Website;
    private string _page = "Dashboard";
    private string _settingsSection = "Users & roles";
    private ManufacturerRecord _manufacturer=ManufacturerRecord.Default;
    private int _runs = 3;
    private readonly DispatcherTimer _consoleTimer=new(){Interval=TimeSpan.FromMilliseconds(200)};
    private Action? _diagnosticUpdate;
    private bool _consoleMode;
    private long _checkedGeneration=-1;
    private PracticeConsoleCheck? _practiceCheck;
    private bool _precheckReused;
    private static bool CheckCurrent(PracticeConsoleCheck check,ConsoleLink.Snapshot c)=>
        check.IsCurrent(c.Port,c.Generation,c.Fresh,c.Invalid,c.Seen.Length,ConsoleLink.Controls.Length);
    private bool CanReusePractice(string candidateId,ConsoleLink.Snapshot c,bool full=false,bool forceCheck=false)=>
        _practiceCheck is {} check&&check.CanReuse(candidateId,full,forceCheck,c.Port,c.Generation,c.Fresh,c.Invalid,c.Seen.Length,ConsoleLink.Controls.Length);
    private static bool Released(ConsoleLink.Snapshot c)=>c.Neutral&&c.X is >1600 and <2500&&c.Y is >1600 and <2500;
    private void RefreshConsoleBadge()
    {
        var c=ConsoleLink.Get();
        if(_practiceCheck is {} check&&!CheckCurrent(check,c))_practiceCheck=null;
        ConsoleBadgeText.Text=c.Fresh?$"Console connected · {c.Port}":c.Port.Length>0?$"Console not connected · {c.Port}":"Console not connected";
        ConsoleBadge.Background=B(c.Fresh?"#E1F3EA":"#FCEDED");
        ConsoleIndicator.Fill=B(c.Fresh?"#14633F":"#B3162D");
        ConsoleBadgeText.Foreground=B(c.Fresh?"#14633F":"#9B1226");
        _diagnosticUpdate?.Invoke();
    }

    private readonly StagingAuthentication? _auth;
    private readonly AuthSession? _session;
    private DispatcherTimer? _expiryTimer;
    private bool _ending, _loading, _verifying, _modalOpen;
    private bool Live => _auth is not null && _session is not null;
    private bool CanEdit => _role=="Administrator";

    public WorkspaceWindow() : this(null,null) { }

    internal WorkspaceWindow(StagingAuthentication? auth,AuthSession? session)
    {
#if !DEBUG
        throw new InvalidOperationException("Design preview is available only in Debug builds.");
#else
        if ((auth is null)!=(session is null)) throw new ArgumentException("Account session is required.");
        _auth=auth; _session=session;
        InitializeComponent();
        WorkspaceScrolling.Attach(PageScroll);
        _consoleTimer.Tick+=(_,_)=>RefreshConsoleBadge();_consoleTimer.Start();
        Closed+=(_,_)=>{_consoleTimer.Stop();try{ConsoleLink.Disconnect();}catch(Exception ex){DiagnosticLog.Fault("console-disconnect",ex);}};

        if(!Live) ModeBanner.Text="Fictional data only. Keyboard or console hardware review; no persistent storage or authentication.";
        if(!Live) _candidates.Add(new("DEMO-001","Sample Candidate","Operations","1990-01-01","Not specified","General",true,
            "Fictional example for UI review.",DateTime.Today.ToString("yyyy-MM-dd")));
        foreach (var item in new[]{("Dashboard","\uE80F"),("Candidates","\uE716"),("Testing","\uE9D9"),
            ("Results & reports","\uE9F9"),("Settings","\uE713"),("About","\uE946")})
        {
            var name = item.Item1;
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            var navIcon = GlyphIcon(item.Item2, 19, null, true); ((FrameworkElement)navIcon).Margin = new Thickness(0,0,11,0);
            content.Children.Add(navIcon);
            content.Children.Add(new TextBlock { Text = name, FontSize=14, FontWeight = FontWeights.Medium, VerticalAlignment = VerticalAlignment.Center });
            var nav = new Button { Content = content, Height = 42, Margin = new Thickness(0,0,0,4) };
            nav.SetResourceReference(FrameworkElement.StyleProperty, "WorkspaceNav");
            System.Windows.Automation.AutomationProperties.SetName(nav,name);
            nav.Click += (_,_) => Navigate(name);
            Navigation.Children.Add(nav); _nav.Add(name, nav);

        }
        if(Live)
        {
            _role=_session!.Mode.ToString(); UserLabel.Text=_session.Username; RoleLabel.Text=_role; AvatarLabel.Text=_role.Length>0?_role[..1]:"";
            UpdateNavigation();
            Title="Psychomotor Testing | Hardware review";
            ModeBannerTitle.Text="Hardware review";
            ModeBanner.Text="Encrypted workspace. Use fictional records only; hardware timing and grading norms are not validated.";
            FooterMode.Text="Local encrypted workspace · Hardware review";
            _expiryTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(30)};
            _expiryTimer.Tick+=async (_,_)=>await VerifySession();
            _expiryTimer.Start();
            Closing+=(_,e)=>{if(_modalOpen&&!_ending){e.Cancel=true;return;} _expiryTimer.Stop(); if(!_ending) {try{_auth!.SignOut(_session!);}catch(Exception ex){DiagnosticLog.Fault("sign-out-on-close",ex);}} };
            Loaded+=async (_,_)=>await LoadLive();
        }
        else Navigate("Dashboard");
#endif
    }
    private void ConfirmLogout(object sender,RoutedEventArgs e)
    {
        if(_ending||_modalOpen)return;
        _modalOpen=true;
        try
        {
            if(new LogoutConfirmationWindow(this).ShowDialog()!=true)return;
            ReturnToLogin(sender,e);
        }
        finally{_modalOpen=false;}
    }
    private void ReturnToLogin(object sender, RoutedEventArgs e)
    {
        if(_ending)return;
        _ending=true;_expiryTimer?.Stop();
        if(Live){try{_auth!.SignOut(_session!);}catch(Exception ex){DiagnosticLog.Fault("sign-out",ex);}}
        var login = new global::PsychomotorTesting.Desktop.MainWindow(_auth);
        System.Windows.Application.Current.MainWindow = login;
        login.Show(); Close();
    }
    private static PreviewCandidate ViewCandidate(CandidateRecord record)=>new(record.Id,record.Name,record.Department,
        record.BirthDate,record.Gender,record.NormGroup,record.Consent,record.Notes,record.Registered,record.Revision,record.Cnic,record.Mobile);
    private async Task LoadLive()
    {
        _loading=true;
        var skeletonDelay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(120)};
        skeletonDelay.Tick+=(_,_)=>
        {
            skeletonDelay.Stop();
            if(!_loading||_ending)return;
            ClearPage();Breadcrumb.Text="Workspace  /  Dashboard";PageHost.Children.Add(SkeletonUi.DashboardPage());
        };
        skeletonDelay.Start();
        try
        {
            var profiles=await Task.Run(()=>_auth!.SearchCandidates(_session!,"",null,0,1));
            var organization=await Task.Run(()=>_auth!.GetOrganization(_session!));
            var manufacturer=await Task.Run(()=>_auth!.GetManufacturer(_session!));
            var reviews=await Task.Run(()=>_auth!.SearchAssessmentReviews(_session!,"",null,null,0,6));
            if(_ending)return;
            _candidates.Clear();_candidateTotal=profiles.Total;
            _sessions.Clear();_sessions.AddRange(reviews.Rows.Reverse().Select(ToPreviewSession));_reviewTotal=reviews.Total;
            _organization=organization.Name;_branch=organization.Branch;_address=organization.Address;
            CompanyLabel.Text=_organization;_manufacturer=manufacturer;
            _phone=organization.Phone;_email=organization.Email;_website=organization.Website;
        }
        catch { if(!_ending) { Notice("Encrypted workspace unavailable. Sign in again."); ReturnToLogin(this,new RoutedEventArgs()); } return; }
        finally{_loading=false;skeletonDelay.Stop();}
        if(!_ending) Navigate("Dashboard");
    }
    private async Task VerifySession()
    {
        if(_ending||_loading||_verifying||_modalOpen||!Live)return;
        _verifying=true;
        try
        {
            if(!await Task.Run(()=>_auth!.IsSessionValid(_session!)) && !_ending)ReturnToLogin(this,new RoutedEventArgs());
        }
        catch(Exception ex){DiagnosticLog.Fault("session-check",ex);if(!_ending)Notice("Account status check unavailable. Protected operations still require authorization.");}
        finally{_verifying=false;}
    }

    private void Navigate(string page)
    {
        if(_ending||_loading||_modalOpen)return;
        if (page == "Settings" && _role == "Operator") { FooterStatus.Text = "Settings are for administrators only"; Toast("Settings are for administrators only."); return; }
        _page = page; ClearPage(); Breadcrumb.Text = "Workspace  /  " + page;
        FooterStatus.Text = Live ? "Signed-in workspace" : "Ready for UI review";
        UpdateNavigation();
        RoleLabel.Text = _role; AvatarLabel.Text = _role.Length>0?_role[..1]:"";
        switch(page)
        {
            case "Dashboard": Dashboard(); break;
            case "Candidates": Candidates(); break;
            case "Testing": Testing(); break;
            case "Results & reports": Results(); break;
            case "Settings": Settings(); break;
            case "About": About(); break;
        }
    }
    private void UpdateNavigation()
    {
        foreach(var item in _nav)
        {
            item.Value.Tag=item.Key==_page?"Selected":"";
            item.Value.Visibility=item.Key=="Settings"&&!CanEdit?Visibility.Collapsed:Visibility.Visible;
            item.Value.IsEnabled=item.Key!="Settings"||CanEdit;
        }
    }
    private void ClearPage()
    {
        _pageVersion++;_diagnosticUpdate=null;PageHost.Children.Clear();Motion.PageIn(PageHost);
        PageScroll.ScrollToTop();
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() => PageScroll.ScrollToTop()));
    }
    private void BackLink(Action action)
    {
        var back=Button("",action);
        back.Content=new System.Windows.Shapes.Path {Data=Geometry.Parse("M15,4 L7,12 15,20 M7,12 L21,12"),
            Width=15,Height=15,Stretch=Stretch.Uniform,Stroke=B("#4A3A3D"),StrokeThickness=1.8,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round};
        back.Width=34;back.Height=32;back.MinHeight=0;back.Padding=new Thickness(7);
        back.ToolTip="Back";System.Windows.Automation.AutomationProperties.SetName(back,"Back");
        back.HorizontalAlignment=HorizontalAlignment.Left;
        back.Margin=new Thickness(0,0,0,8);
        Add(back);
    }
    private void PageHeader(string title, string subtitle, params UIElement[] actions)
    {
        var pageTitle = Text(title,26,true); pageTitle.FontWeight = FontWeights.Bold;
        var content = Stack(pageTitle,Gap(4),Note(subtitle));
        if(actions.Length > 0)
        {
            var buttons = Row(actions); buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.VerticalAlignment = VerticalAlignment.Center;
            var grid = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(buttons,Dock.Right); grid.Children.Add(buttons); grid.Children.Add(content);
            PageHost.Children.Add(grid);
        }
        else PageHost.Children.Add(content);
        PageHost.Children.Add(Gap(22));
    }
    private void Add(params UIElement[] elements) { foreach(var element in elements) PageHost.Children.Add(element); }
    private void Notice(string message)
    {
        FooterStatus.Text = message;
        if (message.EndsWith("…") || message.EndsWith("...")) return;
        Toast(message, KindOf(message));
    }
    private void Dashboard()
    {
        PageHeader("Assessment dashboard","Manage candidates, prepare sessions and review assessment history.",
            Button("Register candidate", () => CandidateForm(), true));
        Border Metric(string name,string value,string hint,string icon)
        {
            var top = new DockPanel { LastChildFill = true };
            var tile = IconTile(icon); tile.VerticalAlignment = VerticalAlignment.Center; tile.Margin = new Thickness(0,0,16,0);
            DockPanel.SetDock(tile,Dock.Left); top.Children.Add(tile);
            var metricValue = Text(value,32,true); metricValue.FontWeight = FontWeights.Bold;
            top.Children.Add(Stack(Note(name),Gap(2),metricValue,Gap(2),Note(hint)));
            return Card(top);
        }
        var metrics = new System.Windows.Controls.Primitives.UniformGrid { Columns=3 };
        var metricCards = new[]{
            Metric("Candidates",(Live?_candidateTotal:_candidates.Count).ToString(),Live?"Stored candidate profiles":"Registered preview profiles","\uE716"),
            Metric("Sessions",(Live?_reviewTotal:_sessions.Count).ToString(),Live?"Stored development reviews":"Practice and assessment previews","\uE787"),
            Metric("Assessment modules","5","Console and keyboard review","\uE80F")};
        for(var i=0;i<metricCards.Length;i++)
        {
            metricCards[i].Margin=new Thickness(0,0,i==metricCards.Length-1?0:16,16);
            metrics.Children.Add(metricCards[i]);
        }
        Add(metrics);
        var main = Card(Stack(Heading("New assessment"),Gap(8),Note("Select a registered candidate and choose practice or a full assessment."),
            Gap(16),Row(Button("Set up session",()=>Navigate("Testing"),true),Button("View candidates",()=>Navigate("Candidates")))));
        var hardware = Card(Stack(Heading("Console status"),Gap(8),Status(ConsoleLink.Fresh?"Console connected · "+ConsoleLink.Get().Port:"Console not connected",!ConsoleLink.Fresh,true),
            Gap(10),Row(Button("Hardware pre-check",()=>HardwareCheck(null)))));
        Add(Columns(main,hardware,1.25,1));
        Add(Card(Stack(Heading("Recent sessions"),Gap(8),_sessions.Count == 0 ? Note(Live?"No assessment sessions recorded.":"No preview sessions yet.") : SessionTable(_sessions.TakeLast(6).Reverse()))));
        if(Live)return;
        var role = Select(new[]{"Administrator","Operator"},_role=="Administrator"?0:1,220);
        role.SelectionChanged += (_,_) => { if(role.SelectedItem is string r) { _role=r; Navigate("Dashboard"); }};
        var roleRow = new DockPanel();
        DockPanel.SetDock(role,Dock.Right); roleRow.Children.Add(role);
        var roleText=Stack(Text("Preview role",14,true),Note("Review administrator or operator navigation only."));
        roleText.VerticalAlignment=VerticalAlignment.Center; roleRow.Children.Add(roleText);
        Add(Card(roleRow,16));
    }
    private static DataGrid SessionTable(IEnumerable<PreviewSession> s) => Table(s.ToArray(),
        ("Session","Id",1),("Candidate","Candidate",1.5),("Mode","Mode",1),("Date","Date",1),("Status","Status",1.4));
    private void Candidates()
    {
        PageHeader("Candidates","Register, search and select a candidate.",Button("New candidate",()=>CandidateForm(),true));
        var search = Input("",320); var groupFilter = Select(new[]{"All norm groups"}.Concat(CandidateNormGroups.All).Concat(_candidates.Select(c=>c.NormGroup)).Distinct(),0,240);
        var searchField=Field("Search name, ID, CNIC or mobile",search); search.Width=double.NaN; search.HorizontalAlignment=HorizontalAlignment.Stretch; search.Height=groupFilter.Height=44;
        var groupField=Field("Norm group",groupFilter); groupFilter.Width=double.NaN; groupFilter.HorizontalAlignment=HorizontalAlignment.Stretch;
        Add(Columns(searchField,groupField,3,1));
        var table = Table(_candidates.ToArray(),("ID","Id",1),("Full name","Name",1.5),
            ("Norm group","NormGroup",1.5),("Consent","ConsentStatus",1.2));
        void Filter(){var q=search.Text.Trim(); table.ItemsSource=_candidates.Where(c=>
            (q.Length==0 || (c.Name+" "+c.Id+" "+c.Registered+" "+c.Cnic+" "+c.Mobile).Contains(q,StringComparison.OrdinalIgnoreCase)) &&
            (groupFilter.SelectedIndex==0 || c.NormGroup==(string?)groupFilter.SelectedItem)).ToArray();}
        if(!Live){search.TextChanged+=(_,_)=>Filter(); groupFilter.SelectionChanged+=(_,_)=>Filter();}
        var view=Button("View profile",()=>{if(table.SelectedItem is PreviewCandidate c) CandidateProfile(c);});
        var start=Button("Set up session",()=>{if(table.SelectedItem is PreviewCandidate c){_selected=c;Navigate("Testing");}},true);
        view.IsEnabled=false; start.IsEnabled=false;
        table.SelectionChanged+=(_,_)=>{view.IsEnabled=start.IsEnabled=table.SelectedItem is PreviewCandidate;};
        if(Live)
        {
            var paging=BindPaging<PreviewCandidate>(rows=>table.ItemsSource=rows,
                page=>CandidatePage(page,search.Text,groupFilter.SelectedIndex==0?null:(string?)groupFilter.SelectedItem),search,groupFilter);
            Add(Card(Stack(Heading("Registered candidates"),Gap(8),paging.Wrap(table),paging.Controls,Gap(),Row(view,start))));
            paging.Refresh();
        }
        else Add(Card(Stack(Heading("Registered candidates"),Gap(8),table,Gap(),Row(view,start))));
    }
    private void CandidateForm(PreviewCandidate? existing=null)
    {
        var origin=_page;
        ClearPage(); Breadcrumb.Text="Workspace  /  Candidates  /  "+(existing==null?"Registration":"Edit");
        if(existing is not null&&!CanEdit){Navigate("Candidates");return;}
        void GoBack(){if(existing!=null)CandidateProfile(existing);else Navigate(origin);}
        BackLink(GoBack);
        PageHeader(existing==null?"Register candidate":"Edit candidate",Live?"Use fictional details only. Changes are saved in encrypted staging storage.":"Use fictional details in this preview. Information is held in memory only.");
        var id=Input(existing?.Id??"Assigned automatically"); id.IsReadOnly=true; var name=Input(existing?.Name??""); name.MaxLength=120;
        var dob=new BirthDateFields(existing?.BirthDate);
        var cnic=new CnicEditor(existing?.Cnic);
        var mobile=Input(existing?.Mobile??"");mobile.MaxLength=20;
        var genders=new[]{"Not specified","Male","Female","Other / prefer not to say"};
        var gender=Select(genders,Math.Max(0,Array.IndexOf(genders,existing?.Gender??"Not specified")));
        var norms=CandidateNormGroups.All.ToArray();
        var norm=Select(norms,Math.Max(0,Array.IndexOf(norms,existing?.NormGroup??"General")));
        var notes=Input(existing?.Notes??"",620); notes.MaxLength=2000; notes.AcceptsReturn=true;notes.MinHeight=78;notes.TextWrapping=TextWrapping.Wrap;
        var consent=Check(Live?"Candidate consent recorded (fictional staging only)":"Candidate consent recorded (fictional preview only)",existing?.Consent??false);
        var error=Text("",13,false,B("#9B1226"));
        consent.Checked+=(_,_)=>{if(error.Text=="Record candidate consent before saving.")error.Text="";};
        Border? formCard=null;
        Button? saveButton=null;
        bool saving=false;
        async void Save()
        {
            if(saving||_ending)return;
            if(existing==null&&consent.IsChecked!=true)
            {error.Text="Record candidate consent before saving.";consent.Focus();return;}
            if(string.IsNullOrWhiteSpace(name.Text)||norm.SelectedItem is not string)
            {error.Text="Enter full name and select a norm group.";return;}
            if(!cnic.Validate()){cnic.FocusInput();return;}
            if(!dob.TryGetAdultDate(out var birth)){error.Text="Select a valid birth date. Candidate must be at least 18 years old.";return;}
            string cn,mob;
            try{cn=CandidateIdentity.NormalizeCnic(cnic.Value);mob=CandidateIdentity.NormalizeMobile(mobile.Text);}
            catch(ArgumentException ex){error.Text=ex.Message;return;}
            if(_candidates.Any(c=>c.Id!=existing?.Id && c.Cnic==cn)){cnic.ShowError("This CNIC is already registered.");cnic.FocusInput();return;}
            if(Live)
            {
                var input=new CandidateInput(existing?.Id??"",name.Text.Trim(),existing?.Department??"",birth,
                    (string)gender.SelectedItem,(string)norm.SelectedItem,consent.IsChecked==true,notes.Text,cn,mob);
                saving=true;Motion.SetBusy(saveButton!,true,"Saving…");
                try
                {
                    var result=await Task.Run(()=>_auth!.SaveCandidate(_session!,input,existing?.Revision));
                    if(_ending)return;
                    var stored=ViewCandidate(result);
                    _candidates.Clear();_candidates.Add(stored);if(existing==null)_candidateTotal++;
                    if(_selected?.Id==stored.Id)_selected=stored;
                    if(PageHost.Children.Contains(formCard!))CandidateProfile(stored);
                    Toast(existing==null?"Candidate registered.":"Candidate changes saved.",ToastKind.Success);
                }
                catch(ArgumentException ex){if(ex.Message.Contains("CNIC",StringComparison.OrdinalIgnoreCase))cnic.ShowError(ex.Message);else error.Text=ex.Message;}
                catch(UnauthorizedAccessException){if(!_ending)ReturnToLogin(this,new RoutedEventArgs());}
                catch{error.Text="Candidate could not be saved. Reopen the profile and try again.";Toast("Candidate could not be saved.",ToastKind.Error);}
                finally{saving=false;Motion.SetBusy(saveButton!,false);}
                return;
            }
            var nextId=1;
            while(existing==null&&_candidates.Any(x=>x.Id==$"ARSL-{nextId:D6}"))nextId++;
            var c=new PreviewCandidate(existing?.Id??$"ARSL-{nextId:D6}",name.Text.Trim(),existing?.Department??"",birth,
                (string)gender.SelectedItem,(string)norm.SelectedItem,consent.IsChecked==true,notes.Text,
                existing?.Registered??DateTime.Today.ToString("yyyy-MM-dd"),0,cn,mob);
            if(existing!=null){_candidates.Remove(existing);if(_selected==existing)_selected=c;}
            _candidates.Add(c);CandidateProfile(c);
            Toast(existing==null?"Candidate registered (preview).":"Candidate changes saved (preview).",ToastKind.Success);
        }
        if(existing!=null)id.IsReadOnly=true;
        saveButton=Button(Live?"Save candidate":"Save preview profile",Save,true);
        formCard=Card(Stack(Heading("Personal information"),Gap(),Row(Field("Candidate ID",id),Field("Full name *",name)),
            Row(Field("CNIC number *",cnic),Field("Mobile number *",mobile)),Row(Field("Date of birth *",dob),Field("Gender",gender)),Field("Norm group *",norm),Note("Candidate category only — no validated occupational norms are installed."),Gap(16),
            Field("Additional notes",notes),consent,Gap(6),Note(existing==null?"Consent is required before registration.":"Consent may be withdrawn; assessment will then be blocked."),error,Gap(),Row(saveButton,Button("Back",GoBack))));
        Add(formCard);
    }
    private void CandidateProfile(PreviewCandidate c)
    {
        ClearPage();Breadcrumb.Text="Workspace  /  Candidates  /  "+c.Id;
        BackLink(()=>Navigate("Candidates"));
        PageHeader(c.Name,c.Id+"  •  "+c.NormGroup,Button("Edit profile",CanEdit?()=>CandidateForm(c):null));
        Add(Card(Stack(Heading("Candidate details"),Gap(),Row(Field("Date of birth",Text(c.BirthDate==""?"Not supplied":c.BirthDate)),
            Field("Gender",Text(c.Gender)),Field("Norm group",Text(c.NormGroup))),Gap(),Row(Field("CNIC number",Text(c.Cnic==""?"Not supplied":CandidateIdentity.FormatCnic(c.Cnic))),Field("Mobile number",Text(c.Mobile==""?"Not supplied":c.Mobile))),Status(c.ConsentStatus,!c.Consent,true),Gap(),
            Note(c.Notes),Gap(),Row(Button("Start session",()=>{_selected=c;Navigate("Testing");},true),Button("Back",()=>Navigate("Candidates"))))));
        if(Live)
        {
            var history=SessionTable(Array.Empty<PreviewSession>());
            var paging=BindPaging<PreviewSession>(rows=>history.ItemsSource=rows,page=>ReviewPage(page,"",candidate:c.Id));
            Add(Card(Stack(Heading("Session history"),Gap(),paging.Wrap(history),paging.Controls)));
            paging.Refresh();
        }
        else Add(Card(Stack(Heading("Session history"),Gap(),SessionTable(_sessions.Where(s=>s.CandidateId==c.Id)))));
    }
}
