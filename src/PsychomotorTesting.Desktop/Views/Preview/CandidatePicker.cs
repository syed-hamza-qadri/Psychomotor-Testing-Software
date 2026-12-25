using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using static PsychomotorTesting.Desktop.Views.Preview.PreviewUi;

namespace PsychomotorTesting.Desktop.Views.Preview;

public partial class WorkspaceWindow
{
    // A single searchable dropdown: query bounded pages of matches, without
    // a separate search box or paging buttons on the session setup screen.
    private void ConfigureCandidatePicker(ComboBox picker,TextBlock error)
    {
        picker.IsEditable=true;
        picker.IsTextSearchEnabled=false;
        picker.StaysOpenOnEdit=true;
        picker.ToolTip="Type a candidate name or ID, then select a matching candidate.";
        TextSearch.SetTextPath(picker,"Display");
        long pageVersion=_pageVersion;
        var debounce=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
        bool updating=false,busy=false,pending=false;
        int revision=0;
        string requested="";
        bool Current()=>!_ending&&pageVersion==_pageVersion&&picker.IsLoaded;
        bool HasSelection()=>picker.SelectedItem is PreviewCandidate c&&picker.Text==c.Display;
        async void Refresh(string query)
        {
            if(!Current())return;
            requested=query;revision++;
            if(busy){pending=true;return;}
            busy=true;
            try
            {
                do
                {
                    pending=false;
                    int snapshot=revision;
                    string filter=requested;
                    string originalText=picker.Text;
                    var page=await CandidatePage(0,filter);
                    if(!Current())return;
                    if(snapshot!=revision){pending=true;continue;}
                    // Do not replace selection or text changed while the query ran.
                    if(picker.Text!=originalText)continue;
                    var prior=HasSelection()?picker.SelectedItem as PreviewCandidate:null;
                    var rows=page.Rows.ToList();
                    if(prior!=null&&!rows.Any(c=>c.Id==prior.Id))rows.Insert(0,prior);
                    var wasOpen=picker.IsDropDownOpen;
                    updating=true;
                    try
                    {
                        picker.ItemsSource=rows;
                        picker.SelectedItem=prior==null?null:rows.FirstOrDefault(c=>c.Id==prior.Id);
                        if(prior==null)
                        {
                            picker.Text=originalText;
                            if(picker.Template.FindName("PART_EditableTextBox",picker) is TextBox editor)
                                editor.CaretIndex=editor.Text.Length;
                        }
                        picker.IsDropDownOpen=wasOpen;
                    }
                    finally{updating=false;}
                    if(!HasSelection()&&filter.Length>0)
                        error.Text=rows.Count==0?"No matching candidates.":page.Total>PageSize?"More matches available — refine the name or ID.":"";
                }while(pending);
            }
            catch(UnauthorizedAccessException){if(Current())ReturnToLogin(this,new RoutedEventArgs());}
            catch(Exception ex){DiagnosticLog.Fault("candidate-picker",ex);if(Current())error.Text="Could not load candidates. Open the dropdown to retry.";}
            finally{busy=false;}
        }
        debounce.Tick+=(_,_)=>{
            debounce.Stop();
            if(!Current()||HasSelection())return;
            if(picker.IsKeyboardFocusWithin&&!picker.IsDropDownOpen)
                picker.IsDropDownOpen=true; // DropDownOpened performs the query.
            else Refresh(picker.Text.Trim());
        };
        picker.AddHandler(TextBoxBase.TextChangedEvent,new TextChangedEventHandler((_,_)=>{
            if(updating||!Current())return;
            // WPF updates Text and SelectedItem during the same input event.
            // Defer reading them until that update has finished.
            picker.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{
                if(updating||!Current())return;
                debounce.Stop();
                if(HasSelection()){error.Text="";return;}
                if(picker.IsKeyboardFocusWithin)debounce.Start();
            }));
        }));
        picker.DropDownOpened+=(_,_)=>{
            if(updating||!Current())return;
            debounce.Stop();
            Refresh(HasSelection()?"":picker.Text.Trim());
        };
        picker.SelectionChanged+=(_,_)=>{if(!updating&&picker.SelectedItem is PreviewCandidate){debounce.Stop();error.Text="";}};
        picker.Loaded+=(_,_)=>{
            if(picker.SelectedItem is PreviewCandidate c)
            {
                updating=true;
                try{picker.Text=c.Display;}finally{updating=false;}
            }
            Refresh("");
        };
        picker.Unloaded+=(_,_)=>{debounce.Stop();revision++;};
    }
}
