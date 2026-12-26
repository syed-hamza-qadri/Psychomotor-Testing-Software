using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using PsychomotorTesting.Infrastructure.Authentication;
using static PsychomotorTesting.Desktop.Views.Preview.PreviewUi;
namespace PsychomotorTesting.Desktop.Views.Preview;
public partial class WorkspaceWindow
{
    private int _candidateTotal,_reviewTotal;
    private long _pageVersion;
    private const int PageSize=50;
    private sealed record PagingActions(FrameworkElement Controls,Action Refresh,Func<FrameworkElement,FrameworkElement> Wrap);
    // One request at a time; coalesce rapid edits; ignore stale result after navigation.
    private PagingActions BindPaging<T>(Action<IReadOnlyList<T>> display,Func<int,Task<WorkspacePage<T>>> load,TextBox? search=null,ComboBox? filter=null)
    {
        int index=0,total=0,revision=0;bool busy=false,pending=false;long version=_pageVersion;
        var status=Note("Loading…");
        Button? prev=null,next=null;
        var skeleton=SkeletonUi.Table(6);skeleton.Visibility=Visibility.Collapsed;
        FrameworkElement? target=null;bool shown=false;
        // First load shows grey rows; later loads dim the table. Both end when the data arrives or fails.
        void Loading(bool on)
        {
            if(target==null)return;
            if(on){if(!shown){skeleton.Visibility=Visibility.Visible;target.Visibility=Visibility.Collapsed;}else{target.Opacity=.5;target.IsHitTestVisible=false;}return;}
            skeleton.Visibility=Visibility.Collapsed;target.IsHitTestVisible=true;target.Opacity=1;
            if(!shown){target.Visibility=Visibility.Visible;Motion.FadeIn(target,200);shown=true;}
        }
        async void Refresh()
        {
            if(_ending||version!=_pageVersion)return;
            revision++;if(busy){pending=true;return;}
            busy=true;
            try
            {
                do
                {
                    pending=false;int snapshot=revision,requested=index;
                    prev!.IsEnabled=next!.IsEnabled=false;status.Text="Loading…";Loading(true);
                    var page=await load(requested);
                    if(_ending||version!=_pageVersion)return;
                    if(snapshot!=revision){pending=true;continue;}
                    total=page.Total;
                    if(requested>0&&page.Rows.Count==0){index=Math.Max(0,(total-1)/PageSize);pending=true;continue;}
                    display(page.Rows);Loading(false);status.Text=total==0?"No matching records":$"{requested*PageSize+1}–{requested*PageSize+page.Rows.Count} of {total}";
                    prev.IsEnabled=index>0;next.IsEnabled=(index+1)*PageSize<total;
                }while(pending);
            }
            catch(UnauthorizedAccessException){if(!_ending&&version==_pageVersion)ReturnToLogin(this,new RoutedEventArgs());}
            catch(Exception ex){DiagnosticLog.Fault("workspace-page",ex);if(version==_pageVersion){status.Text="Could not load records. Refresh to retry.";}}
            finally{busy=false;Loading(false);}
        }
        prev=Button("Previous",()=>{if(index>0){index--;Refresh();}});next=Button("Next",()=>{if((index+1)*PageSize<total){index++;Refresh();}});
        prev.IsEnabled=next.IsEnabled=false;
        var delay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
        delay.Tick+=(_,_)=>{delay.Stop();index=0;Refresh();};
        if(search!=null)search.TextChanged+=(_,_)=>{delay.Stop();delay.Start();};
        if(filter!=null)filter.SelectionChanged+=(_,_)=>{delay.Stop();index=0;Refresh();};
        status.VerticalAlignment=VerticalAlignment.Center;
        var controls=Row(prev,next,Button("Refresh",Refresh),status);
        status.Margin=new Thickness(8,0,0,8);controls.Margin=new Thickness(0,16,0,0);
        return new(controls,Refresh,t=>{target=t;var cell=new Grid();cell.Children.Add(t);cell.Children.Add(skeleton);return cell;});
    }
    private Task<WorkspacePage<PreviewCandidate>> CandidatePage(int page,string query,string? norm=null)
        =>Task.Run(()=>
        {
            var data=_auth!.SearchCandidates(_session!,query,norm,page,PageSize);
            return new WorkspacePage<PreviewCandidate>(data.Rows.Select(ViewCandidate).ToArray(),data.Total);
        });
    private Task<WorkspacePage<PreviewSession>> ReviewPage(int page,string query,string? mode=null,string? candidate=null)
        =>Task.Run(()=>
        {
            var data=_auth!.SearchAssessmentReviews(_session!,query,mode,candidate,page,PageSize);
            return new WorkspacePage<PreviewSession>(data.Rows.Select(ToPreviewSession).ToArray(),data.Total);
        });
}
