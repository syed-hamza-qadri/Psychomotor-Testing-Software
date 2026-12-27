using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using Microsoft.Win32;
using PsychomotorTesting.Core.Scoring;
using PsychomotorTesting.Infrastructure.Authentication;

namespace PsychomotorTesting.Desktop.Views.Preview;

public partial class WorkspaceWindow
{
    private static JsonElement Property(JsonElement e,string key)=>e.ValueKind==JsonValueKind.Object&&e.TryGetProperty(key,out var v)?v:default;
    private static string Value(JsonElement e,string key)
    {
        var v=Property(e,key);
        return v.ValueKind switch{JsonValueKind.String=>v.GetString()??"—",JsonValueKind.Number=>v.TryGetDouble(out var n)?n.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture):"—",_=>"—"};
    }
    private static (string Input,string Detail,string Grade) Describe(AssessmentModuleSummary item)
    {
        try
        {
            using var doc=JsonDocument.Parse(item.Payload);var root=doc.RootElement;
            var data=Property(root,"record");if(data.ValueKind!=JsonValueKind.Object)data=root;
            string input=Value(root,"input"),grade="—";var lines=new List<string>();
            var m=Property(data,"metrics");
            if(Property(root,"practiceSkipped").ValueKind==JsonValueKind.True)lines.Add("Operator skipped remaining practice.");
            void Metric(string label,string key,string unit=""){var value=Value(m,key);if(value!="—")lines.Add(label+": "+value+unit);}
            switch(item.Code)
            {
                case "COG":
                    if(m.ValueKind==JsonValueKind.Object)
                    {
                        Metric("Correct responses","Correct");Metric("Accuracy","Accuracy","%");Metric("Correct matches","Hits");Metric("Correct rejections","CorrectRejections");
                        Metric("Incorrect rejections","IncorrectRejections");Metric("False alarms","FalseAlarms");Metric("Omissions","Omitted");
                        Metric("Working time","WorkingMinutes"," min");Metric("Mean response time","MeanSeconds"," s");
                        if(item.Completed&&Value(m,"Grade")!="—")grade=Value(m,"Grade");
                    }
                    break;
                case "DT":
                    if(Value(data,"operatorInterruptions") is string interruptions&&interruptions!="—"&&interruptions!="0")lines.Add("Operator interruptions: "+interruptions+"; interrupted exposure repeated.");
                    var phases=Property(Property(data,"scoredResults"),"Phases");
                    if(phases.ValueKind==JsonValueKind.Array)
                        foreach(var p in phases.EnumerateArray())lines.Add(Value(p,"Phase")+": correct "+Value(p,"Correct")+"/"+Value(p,"Total")+", delayed "+Value(p,"Delayed")+", incorrect "+Value(p,"Incorrect")+", missed "+Value(p,"Missed")+".");
                    break;
                case "SIGNAL":
                    Metric("Targets detected","Hits");Metric("Targets presented","Targets");Metric("Missed targets","Misses");Metric("False alarm intervals","FalseAlarmTrials");Metric("Hit rate","HitRate","%");Metric("False alarm rate","FalseAlarmRate","%");
                    Metric("Extra presses on non target intervals","FalseAlarmPresses");Metric("Extra presses on target intervals","ExtraTargetPresses");
                    Metric("Mean first hit response time","MeanHitSeconds"," s");Metric("Median first hit response time","MedianHitSeconds"," s");
                    if(ReportScoring.SignalDPrime(item) is double dPrime)lines.Add("Detection sensitivity (d prime): "+dPrime.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture));
                    if(Property(data,"scored").ValueKind==JsonValueKind.Null)lines.Insert(0,"Practice metrics only.");
                    break;
                case "2HAND":
                    var runs=Property(data,"Runs");
                    if(runs.ValueKind==JsonValueKind.Array)
                        foreach(var r in runs.EnumerateArray())
                            lines.Add((Property(r,"Practice").ValueKind==JsonValueKind.True?"Practice ":"")+"Run "+Value(r,"Run")+" / attempt "+Value(r,"Attempt")+": "+Value(r,"TotalSeconds")+" s; excursions "+Value(r,"Excursions")+"; error duration "+Value(r,"ErrorDurationPct")+"%; "+Value(r,"Status"));
                    var changes=Property(data,"Improvement");
                    var improvement=Value(changes,"TimeImprovementPct");
                    if(improvement!="—")lines.Add("Time improvement from run 1 to run 10: "+improvement+"%");
                    var errorChange=Value(changes,"ErrorImprovementPoints");
                    if(errorChange!="—")lines.Add("Error duration reduction: "+errorChange+" percentage points");
                    var excursions=Value(changes,"ExcursionReduction");
                    if(excursions!="—")lines.Add("Excursion reduction: "+excursions);
                    break;
                case "ZBA":
                    Metric("Median absolute time deviation","medianTimeS"," s");Metric("Median position deviation","medianPosition"," design units");
                    break;
            }
            return (input=="—"?"Legacy review":input,string.Join("\n",lines),grade);
        }
        catch(JsonException){return ("Unavailable","Recorded detail could not be read.","—");}
    }
    private AssessmentReport BuildReport(PreviewSession s,IReadOnlyList<AssessmentModuleSummary> outcomes,string norm,bool demo)
    {
        var scoring=ReportScoring.Evaluate(outcomes,s.Mode);
        var sections=PreviewModules.All.Select(module=>
        {
            var r=outcomes.FirstOrDefault(x=>x.Code==module.Code);
            if(r==null)return new ReportSection(module.Name,"No results recorded",s.Modules.Split(", ").Contains(module.Code)?"Not measured":"Not included",[]);
            var d=Describe(r);
            var lines=d.Detail.Split('\n',StringSplitOptions.RemoveEmptyEntries).ToList();
            if(d.Grade!="—"&&s.Mode=="Full assessment")lines.Add((module.Code=="COG"?"Pilot raw grade (not the EL-PILOT-2.0 grade): ":"Grade: ")+d.Grade);
            if(!demo)lines.AddRange(ReportScoring.ModuleLines(module.Code,r,scoring));
            if(!demo&&ElapsedLine(r) is string elapsed)lines.Add(elapsed);
            if(lines.Count==0)lines.Add("No additional metrics recorded.");
            return new ReportSection(module.Name,r.Summary,(r.Completed?"Completed":"Incomplete")+" · "+(demo?"Synthetic example":d.Input),lines.ToArray(),module.Code=="2HAND"?ReadRunTimes(r,demo):null);
        }).ToArray();
        var combined=demo?ReportScoring.Example():ReportScoring.Combined(scoring);
        var withCombined=sections.Append(combined).ToArray();
        string interpretation="Results are descriptive and provisional. No approved overall grade or occupational norms are installed. Console and display timing have not been physically calibrated. Do not use this report for fitness or employment decisions.";
        if(!demo&&combined.Summary.Contains("Grade ")&&combined.Summary!="Grade withheld")
            interpretation=interpretation.Replace("No approved overall grade or occupational norms are installed.","The grades use the approved reference profile installed on this computer. They are not a fitness determination.");
        return new(demo?"Allied Rental Services Limited":_organization,s.Candidate,s.CandidateId,s.Id,s.Date,s.Mode,norm,s.Status,s.Reason,
            demo?"FICTIONAL SAMPLE — NOT A REAL ASSESSMENT":s.Mode=="Practice"?"PRACTICE ONLY — NOT A VALIDATED ASSESSMENT":"DEVELOPMENT REVIEW — NOT A VALIDATED FITNESS REPORT",
            interpretation,withCombined,demo,System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)??"");
    }
    private static string? ElapsedLine(AssessmentModuleSummary item)
    {
        try
        {
            using var doc=JsonDocument.Parse(item.Payload);
            var v=Property(doc.RootElement,"elapsedSeconds");
            if(v.ValueKind!=JsonValueKind.Number||!v.TryGetDouble(out var seconds)||seconds<0)return null;
            var t=TimeSpan.FromSeconds(Math.Round(seconds));
            return "Actual module elapsed time: "+(int)t.TotalMinutes+" min "+t.Seconds+" s (separate from working time).";
        }
        catch(JsonException){return null;}
    }
    private static double?[]? ReadRunTimes(AssessmentModuleSummary item,bool demo)
    {
        try
        {
            using var doc=JsonDocument.Parse(item.Payload);var data=Property(doc.RootElement,"record");
            if(data.ValueKind!=JsonValueKind.Object)data=doc.RootElement;
            var runs=Property(data,"Runs");if(runs.ValueKind!=JsonValueKind.Array)return null;
            var times=new double?[10];
            foreach(var r in runs.EnumerateArray())
            {
                if(Property(r,"Practice").ValueKind!=JsonValueKind.False||Value(r,"Status")!="Completed")continue;
                if(!demo&&Property(r,"Comparable").ValueKind!=JsonValueKind.True)continue;
                if(Property(r,"Run").TryGetInt32(out int run)&&run is >=1 and <=10&&Property(r,"TotalSeconds").TryGetDouble(out double duration)&&double.IsFinite(duration)&&duration>=0)
                    times[run-1]=duration;
            }
            return times.Any(x=>x.HasValue)?times:null;
        }
        catch(JsonException){return null;}
        catch(InvalidOperationException){return null;}
    }
    private void ShowDemoReport()
    {
        AssessmentModuleSummary Sample(string code,string summary,object data)=>new(code,true,summary,JsonSerializer.Serialize(new{input="Synthetic",record=data}));
        var durations=new[]{38.9,35.2,33.8,31.7,30.1,29.5,27.8,26.1,24.2,22.1};
        var outcomes=new[]{
            Sample("DT","365 / 405 correct on time",new{scoredResults=new{Phases=new[]{
                new{Phase="Normal",Correct=126,Total=135,Delayed=5,Incorrect=2,Missed=2},
                new{Phase="Stress",Correct=112,Total=135,Delayed=12,Incorrect=6,Missed=5},
                new{Phase="Recovery",Correct=127,Total=135,Delayed=4,Incorrect=2,Missed=2}}}}),
            Sample("SIGNAL","37 / 40 targets detected",new{scored=new[]{1},metrics=new{Hits=37,Targets=40,Distractors=440,Misses=3,FalseAlarmTrials=2,HitRate=92.5,MedianHitSeconds=0.82}}),
            Sample("2HAND","10 runs completed",new{Runs=durations.Select((v,i)=>new{Run=i+1,Attempt=1,Practice=false,Comparable=true,TotalSeconds=v,Excursions=4-i/3,ErrorDurationPct=Math.Round(4.5-i*0.32,2),Status="Completed"}).ToArray(),Improvement=new{TimeImprovementPct=Math.Round((durations[0]-durations[^1])/durations[0]*100,2),ErrorImprovementPoints=2.88,ExcursionReduction=3}}),
            Sample("ZBA","48 trials completed",new{metrics=new{medianTimeS=0.72,medianPosition=36.0}}),
            Sample("COG","192 / 200 correct · 96% accuracy",new{metrics=new{Correct=192,Accuracy=96,Hits=77,CorrectRejections=115,IncorrectRejections=3,FalseAlarms=5,Omitted=0,WorkingMinutes=16.2,MeanSeconds=4.86}})
        };
        ShowReport(new("SAMPLE-0001","FICTIONAL-001","Example Candidate","Full assessment","2026-12-20","Completed","","DT, SIGNAL, 2HAND, ZBA, COG"),outcomes,"Drivers (example)",true);
    }
    private void ExportSample(AssessmentReport report)
    {
        if(!report.Demo||_modalOpen)return;
        try
        {
            var target=new SaveFileDialog{Filter="PDF report (*.pdf)|*.pdf",FileName="ARSL_Sample_Assessment_Report.pdf",AddExtension=true,DefaultExt=".pdf",OverwritePrompt=false};
            _modalOpen=true;
            if(target.ShowDialog(this)!=true)return;
            if(Live&&!_auth!.IsSessionValid(_session!)){ReturnToLogin(this,new RoutedEventArgs());return;}
            ReportPdfWriter.Save(target.FileName,report);
            Toast("Sample PDF report saved.",ToastKind.Success);
        }
        catch(IOException){ThemedDialog.Info(this,"PDF not saved","Choose a new filename or a writable folder. Existing files are not overwritten.");}
        catch{ThemedDialog.Info(this,"PDF not saved","The report could not be generated. Please try again.");}
        finally{_modalOpen=false;_=VerifySession();}
    }
    private async void ExportReview(PreviewSession s,IReadOnlyList<AssessmentModuleSummary> outcomes,bool csv,string currentNormGroup)
    {
        if(!Live||!CanEdit||outcomes.Count==0||_modalOpen)return;
        _modalOpen=true;var busy=NoToast;
        try
        {
            if(!ThemedDialog.Confirm(this,"Export assessment report","The exported file is not encrypted. Keep it secure. This development report is not a validated fitness report.",csv?"Export CSV":"Save PDF"))return;
            var target=new SaveFileDialog{Filter=csv?"CSV report (*.csv)|*.csv":"PDF report (*.pdf)|*.pdf",
                FileName=s.Id+(csv?".csv":".pdf"),AddExtension=true,DefaultExt=csv?".csv":".pdf",OverwritePrompt=false};
            if(target.ShowDialog(this)!=true)return;
            busy=BusyToast(csv?"Saving CSV report…":"Saving PDF report…");
            await Task.Run(()=>_auth!.AuthorizeReviewExport(_session!,s.Id));
            if(csv)
            {
                string Q(string value)
                {
                    if(value.TrimStart().StartsWith("=")||value.TrimStart().StartsWith("+")||value.TrimStart().StartsWith("-")||value.TrimStart().StartsWith("@")||value.StartsWith("\t")||value.StartsWith("\r"))value="'"+value;
                    return "\""+value.Replace("\"","\"\"")+"\"";
                }
                var rows=new List<string>{"Session,Candidate ID,Current norm group,Mode,Module,Input,Status,Summary,Details,Provisional grade"};
                foreach(var r in outcomes)
                {
                    var d=Describe(r);
                    rows.Add(string.Join(",",new[]{s.Id,s.CandidateId,currentNormGroup,s.Mode,PreviewModules.All.Single(m=>m.Code==r.Code).Name,d.Input,r.Completed?"Completed":"Incomplete",r.Summary,d.Detail,d.Grade}.Select(Q)));
                }
                var combined=ReportScoring.Combined(ReportScoring.Evaluate(outcomes,s.Mode));
                rows.Add(string.Join(",",new[]{s.Id,s.CandidateId,currentNormGroup,s.Mode,combined.Title,"Calculated",combined.Status,combined.Summary,string.Join("\n",combined.Lines),"—"}.Select(Q)));
                using var stream=new FileStream(target.FileName,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                using var writer=new StreamWriter(stream,new UTF8Encoding(true));foreach(var row in rows)writer.WriteLine(row);
            }
            else await ReportPdfWriter.SaveAsync(target.FileName,BuildReport(s,outcomes,currentNormGroup,false));
            FooterStatus.Text="Report export completed.";
            Toast(csv?"CSV report saved.":"PDF report saved.",ToastKind.Success);
        }
        catch(UnauthorizedAccessException ex){DiagnosticLog.Fault("report-authorization",ex);ThemedDialog.Info(this,"Export not available","Check administrator permissions and destination folder access.");}
        catch(IOException){ThemedDialog.Info(this,"Report not saved","Choose a new filename or a writable folder. Existing files are not overwritten.");}
        catch(Exception ex){DiagnosticLog.Fault("report-export",ex);Notice("Report export failed.");ThemedDialog.Info(this,"Report not saved","The report could not be generated. Please try again.");}
        finally{busy.Close();_modalOpen=false;_=VerifySession();}
    }
}
