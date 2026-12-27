using System.Globalization;
using System.IO;
using System.Text.Json;
using PsychomotorTesting.Core.Scoring;
using PsychomotorTesting.Infrastructure.Authentication;

namespace PsychomotorTesting.Desktop.Views.Preview;

// Reads the saved module results and builds the scores and grades of the Scoring and Grading
// Developer Specification v1.3 (EL-PILOT-3.0). The maths is in PsychomotorTesting.Core.Scoring.
internal static class ReportScoring
{
    private static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    private static JsonElement Prop(JsonElement e,string key)=>e.ValueKind==JsonValueKind.Object&&e.TryGetProperty(key,out var v)?v:default;
    private static double? Num(JsonElement e,string key)
    {
        var v=Prop(e,key);
        return v.ValueKind==JsonValueKind.Number&&v.TryGetDouble(out var n)&&double.IsFinite(n)?n:null;
    }
    private static JsonElement Record(AssessmentModuleSummary item)
    {
        try
        {
            using var doc=JsonDocument.Parse(item.Payload);
            var root=doc.RootElement.Clone();
            var data=Prop(root,"record");
            return data.ValueKind==JsonValueKind.Object?data:root;
        }
        catch(JsonException){return default;}
    }
    private static string F2(double v)=>v.ToString("0.00",Inv);

    // ---- measures read from the saved results ----

    internal sealed record DtFacts(DtMeasures Scores,int[] OnTime,int[] Delayed,int[] Incorrect,int[] Missed,int[] Extra);

    internal static DtFacts? DtOf(AssessmentModuleSummary? item)
    {
        if(item is null||!item.Completed)return null;
        var phases=Prop(Prop(Record(item),"scoredResults"),"Phases");
        if(phases.ValueKind!=JsonValueKind.Array)return null;
        double?[] score=new double?[3];
        int[][] counts=[new int[3],new int[3],new int[3],new int[3],new int[3]];
        string[] names=["Normal","Stress","Recovery"];
        foreach(var p in phases.EnumerateArray())
        {
            var name=Prop(p,"Phase");
            int index=name.ValueKind==JsonValueKind.String?Array.IndexOf(names,name.GetString()):-1;
            if(index<0||Num(p,"Correct") is not double c||Num(p,"Total") is not double t||t!=DtScoring.CuesPerPhase)return null;
            score[index]=DtScoring.PhaseScore((int)c,(int)t);
            counts[0][index]=(int)c;counts[1][index]=(int)(Num(p,"Delayed")??0);counts[2][index]=(int)(Num(p,"Incorrect")??0);
            counts[3][index]=(int)(Num(p,"Missed")??0);counts[4][index]=(int)(Num(p,"ExtraPresses")??0);
        }
        return score.All(x=>x is not null)?new DtFacts(new DtMeasures(score[0]!.Value,score[1]!.Value,score[2]!.Value),counts[0],counts[1],counts[2],counts[3],counts[4]):null;
    }

    internal sealed record SignalFacts(double Score,int Hits,int FalseAlarmIntervals,int Misses,int ExtraPresses);

    internal static SignalFacts? SignalOf(AssessmentModuleSummary? item)
    {
        if(item is null||!item.Completed)return null;
        var data=Record(item);
        if(Prop(data,"scored").ValueKind!=JsonValueKind.Array)return null;
        var m=Prop(data,"metrics");
        if(Num(m,"Targets") is not double targets||Num(m,"Distractors") is not double others||
           Num(m,"Hits") is not double hits||Num(m,"FalseAlarmTrials") is not double alarms)return null;
        if(targets!=SignalScoring.Targets||others!=SignalScoring.NonTargets)return null;
        if(SignalScoring.Score((int)hits,(int)alarms) is not double score)return null;
        return new SignalFacts(score,(int)hits,(int)alarms,(int)(Num(m,"Misses")??targets-hits),(int)((Num(m,"FalseAlarmPresses")??0)+(Num(m,"ExtraTargetPresses")??0)));
    }

    internal static TwoHandResult? TwoHandOf(AssessmentModuleSummary? item)
    {
        if(item is null||!item.Completed)return null;
        var runs=Prop(Record(item),"Runs");
        if(runs.ValueKind!=JsonValueKind.Array)return null;
        var byRun=new SortedDictionary<int,TwoHandRun>();
        foreach(var r in runs.EnumerateArray())
        {
            if(Prop(r,"Practice").ValueKind!=JsonValueKind.False)continue;
            var status=Prop(r,"Status");
            if(status.ValueKind!=JsonValueKind.String||status.GetString() is not ("Completed" or "TimedOut"))continue;
            if(Num(r,"Run") is not double run||Num(r,"TotalSeconds") is not double seconds||Num(r,"ErrorDurationPct") is not double error)continue;
            byRun[(int)run]=new TwoHandRun((int)run,seconds,error,status.GetString()=="TimedOut",(int)(Num(r,"Excursions")??0));
        }
        return TwoHandScoring.Evaluate(byRun.Values.ToList());
    }

    internal sealed record ZbaFacts(ZbaResult Result,int Trials);

    internal static ZbaFacts? ZbaOf(AssessmentModuleSummary? item)
    {
        if(item is null||!item.Completed)return null;
        var rows=Prop(Record(item),"test");
        if(rows.ValueKind!=JsonValueKind.Array)return null;
        var trials=new List<ZbaTrial>();
        foreach(var r in rows.EnumerateArray())
        {
            if(Num(r,"HiddenS") is not double hidden||Num(r,"LineLength") is not double line)return null;
            bool only=Prop(r,"TimingOnly").ValueKind==JsonValueKind.True;
            double? time=Num(r,"ResponseTimeS") is double rt&&Num(r,"HideTimeS") is double ht?rt-ht:null;
            trials.Add(new ZbaTrial(only,hidden,line,time,only?null:Num(r,"PositionError")));
        }
        return ZbaScoring.Evaluate(trials) is { } result?new ZbaFacts(result,trials.Count):null;
    }

    internal sealed record CogFacts(double Score,int Hits,int CorrectRejections,int Omitted,int Restarted,double? MeanSeconds,double WorkingMinutes,double Accuracy);

    internal static CogFacts? CogOf(AssessmentModuleSummary? item)
    {
        if(item is null||!item.Completed)return null;
        var data=Record(item);
        var m=Prop(data,"metrics");
        if(Num(m,"Completed")!=CogScoring.Items||Num(m,"Hits") is not double hits||Num(m,"CorrectRejections") is not double cr)return null;
        if(CogScoring.Score((int)hits,(int)cr) is not double score||CogScoring.Accuracy((int)hits,(int)cr) is not double accuracy)return null;
        int restarted=0;
        var scored=Prop(data,"scored");
        if(scored.ValueKind==JsonValueKind.Array)foreach(var r in scored.EnumerateArray())if(Num(r,"Restarts")>0)restarted++;
        return new CogFacts(score,(int)hits,(int)cr,(int)(Num(m,"Omitted")??0),restarted,Num(m,"MeanSeconds"),Num(m,"WorkingMinutes")??0,accuracy);
    }

    internal static string InputMode(IReadOnlyList<AssessmentModuleSummary> outcomes)
    {
        foreach(var item in outcomes)
        {
            try
            {
                using var doc=JsonDocument.Parse(item.Payload);
                var input=Prop(doc.RootElement,"input");
                if(input.ValueKind==JsonValueKind.String&&input.GetString() is string text&&
                   (text.Contains("Serial",StringComparison.OrdinalIgnoreCase)||text.Contains("console",StringComparison.OrdinalIgnoreCase)))return "Hardware console";
                var record=Prop(doc.RootElement,"transport");
                if(record.ValueKind==JsonValueKind.String&&record.GetString() is string transport&&transport.Contains("CDC",StringComparison.OrdinalIgnoreCase))return "Hardware console";
            }
            catch(JsonException){}
        }
        return "Keyboard";
    }

    // ---- the scoring of one report ----

    internal sealed class Run
    {
        internal bool Applicable;
        internal string Mode="";
        internal string Input="";
        internal AssessmentMeasures Measures=new(null,null,null,null,null);
        internal List<string> Missing=new();
        internal AssessmentScore? Score;
        internal DtFacts? Dt;
        internal SignalFacts? Signal;
        internal TwoHandResult? Hand;
        internal ZbaFacts? Zba;
        internal CogFacts? Cog;
    }

    internal static Run Evaluate(IReadOnlyList<AssessmentModuleSummary> outcomes,string mode)
    {
        var run=new Run{Mode=mode,Applicable=mode=="Full assessment"};
        if(!run.Applicable)return run;
        AssessmentModuleSummary? Find(string code)=>outcomes.FirstOrDefault(x=>x.Code==code);
        run.Input=InputMode(outcomes);
        run.Dt=DtOf(Find("DT"));
        run.Signal=SignalOf(Find("SIGNAL"));
        run.Hand=TwoHandOf(Find("2HAND"));
        run.Zba=ZbaOf(Find("ZBA"));
        run.Cog=CogOf(Find("COG"));
        run.Measures=new AssessmentMeasures(run.Dt?.Scores,run.Signal?.Score,run.Hand,run.Zba?.Result,run.Cog?.Score);
        if(run.Dt is null)run.Missing.Add("Determination Test phases (135 cues each)");
        if(run.Signal is null)run.Missing.Add("Signal Detection (240 intervals, 40 targets)");
        if(run.Hand is null)run.Missing.Add("ten Two Hand runs");
        if(run.Zba is null)run.Missing.Add("Time and Movement Anticipation (48 trials in two phases)");
        if(run.Cog is null)run.Missing.Add("200 Cognitrone items");
        run.Score=AssessmentScoring.Score(run.Measures);
        return run;
    }

    private static string Line(string name,double score)
    {
        var (grade,performance)=Grades.Lookup(score);
        return name+": "+F2(Grades.Round2(score))+" % | "+grade+" | "+performance;
    }

    // Lines added to the section of one module.
    internal static string[] ModuleLines(string code,AssessmentModuleSummary? item,Run run)
    {
        var lines=new List<string>();
        if(item is null||!run.Applicable)return [];
        switch(code)
        {
            case "DT":
                if(run.Dt is { } dt)
                {
                    string[] names=["Normal","Stress","Recovery"];
                    for(int i=0;i<3;i++)lines.Add(names[i]+": on time correct "+dt.OnTime[i]+" of "+DtScoring.CuesPerPhase+", delayed "+dt.Delayed[i]+", incorrect "+dt.Incorrect[i]+", missed "+dt.Missed[i]+", extra presses "+dt.Extra[i]+".");
                }
                break;
            case "SIGNAL":
                if(run.Signal is { } sg)
                {
                    lines.Add("Hits (H): "+sg.Hits+" of "+SignalScoring.Targets+". False alarm intervals (F): "+sg.FalseAlarmIntervals+" of "+SignalScoring.NonTargets+". Misses: "+sg.Misses+". Extra presses: "+sg.ExtraPresses+".");
                    lines.Add("Hit rate: "+F2(100.0*sg.Hits/SignalScoring.Targets)+" %. False alarm rate: "+F2(100.0*sg.FalseAlarmIntervals/SignalScoring.NonTargets)+" %.");
                }
                break;
            case "2HAND":
                if(run.Hand is { } h)
                {
                    lines.Add("Timeouts: "+h.Timeouts+" of 10 runs. A timed out run scores 0 and keeps its measured time and error.");
                    var t=h.Trainability;
                    lines.Add("Trainability (not scored), run 1 and run 10: "+(t.DurationPercent is double d?"duration improvement "+F2(d)+" %":"duration improvement not reported because a run did not reach the end")+"; error change "+F2(t.ErrorPoints)+" percentage points; mistakes "+t.FirstMistakes+" and "+t.LastMistakes+"; run 1 "+(t.FirstCompleted?"completed":"timed out")+", run 10 "+(t.LastCompleted?"completed":"timed out")+".");
                }
                break;
            case "ZBA":
                if(run.Zba is { } z)
                {
                    var r=z.Result;
                    lines.Add("Missing responses: time "+r.TimeMissing+" of "+z.Trials+", position "+r.PositionMissing+" of "+ZbaScoring.PhaseTrials+". Deadlines: 60 s after the dot disappears for the time, 60 s after the marker appears for the position.");
                    lines.Add("Early responses: "+r.Early+". Late responses: "+r.Late+".");
                    if(r.MedianTimeError is double mt)lines.Add("Median absolute time error: "+F2(mt)+" s. Signed time bias: "+F2(r.TimeBias??0)+" s.");
                    if(r.MedianPositionError is double mp)lines.Add("Median absolute position error: "+F2(mp)+" units.");
                }
                break;
            case "COG":
                if(run.Cog is { } c)
                {
                    lines.Add("Correct matches: "+c.Hits+"/"+CogScoring.MatchItems+" ("+F2(100.0*c.Hits/CogScoring.MatchItems)+" %). Correct rejections: "+c.CorrectRejections+"/"+CogScoring.NonMatchItems+" ("+F2(100.0*c.CorrectRejections/CogScoring.NonMatchItems)+" %). Raw accuracy: "+F2(c.Accuracy)+" %.");
                    lines.Add("Errors: "+(CogScoring.Items-c.Hits-c.CorrectRejections-c.Omitted)+". Omissions: "+c.Omitted+". Working time: "+F2(c.WorkingMinutes)+" min.");
                    if(c.MeanSeconds is double mean)
                    {
                        lines.Add("Measured mean decision time: "+F2(mean)+" s.");
                        var (remark,withheld)=CogScoring.SpeedRemark(mean,CogScoring.Items,c.Omitted,c.Restarted,c.Hits,c.CorrectRejections);
                        lines.Add(remark is not null?"Decision speed remark: "+remark+".":"Decision speed remark withheld: "+withheld);
                    }
                }
                break;
        }
        if(run.Score is { } score)
        {
            int index=Array.IndexOf(AssessmentScoring.ModuleCodes,code);
            if(index>=0&&score.Modules[index] is { } module)
            {
                foreach(var component in module.Components)lines.Add("Score, "+Line(component.Name,component.Score));
                lines.Add("Score, "+Line("Final "+module.Name+" module",module.Score));
            }
            else lines.Add("Grade withheld: this module has no complete valid result for scoring.");
        }
        return lines.ToArray();
    }

    private static ReportSection NotAvailable(string status,params string[] lines)=>
        new("Overall assessment","Not available",status,lines);

    internal static ReportSection Combined(Run run)
    {
        if(!run.Applicable)
            return new("Overall assessment","Not applicable","Full assessment only",["An overall score is calculated only for a completed full assessment."]);
        if(run.Missing.Count>0||run.Score?.Overall is null)
            return NotAvailable("Grade withheld",
                "Missing, incomplete or invalid: "+string.Join(", ",run.Missing)+".",
                "Raw results are shown in the module sections. The overall score is never calculated from fewer than five modules.");
        return Result(run.Score,"Scoring version "+ScoringSpec.Version+" | Input mode "+run.Input,false);
    }

    // The fictional example of the specification: module scores 80, 75, 85, 65, 80 give 77.00 percent, grade B.
    internal static ReportSection Example()
    {
        double?[] scores=[80,75,85,65,80];
        var modules=new ModuleScore?[5];
        for(int i=0;i<5;i++)
        {
            var (g,p)=Grades.Lookup(scores[i]!.Value);
            modules[i]=new ModuleScore(AssessmentScoring.ModuleCodes[i],AssessmentScoring.ModuleNames[i],scores[i]!.Value,g,p,[]);
        }
        return Result(new AssessmentScore(modules,AssessmentScoring.Overall(scores)),"Fictional module scores",true);
    }

    private static ReportSection Result(AssessmentScore score,string source,bool fictional)
    {
        var overall=score.Overall!;
        var lines=new List<string>();
        var review=new List<string>();
        foreach(var module in score.Modules)
        {
            if(module is null)continue;
            lines.Add(Line(module.Name,module.Score));
            foreach(var component in module.Components)
            {
                lines.Add("  "+Line(component.Name,component.Score));
                if(component.Grade is "C")review.Add(module.Name+", "+component.Name.ToLowerInvariant());
            }
            if(module.Grade is "C"&&module.Components.Count==0)review.Add(module.Name);
        }
        lines.Add("Equal weight of 20 % for each of the five modules. Overall = average of the five module scores.");
        if(review.Count>0)lines.Add("Areas requiring review: "+string.Join("; ",review)+".");
        lines.Add("A grade C marks an area for review. It is not a fitness determination.");
        lines.Add("The overall score is not percentage correct, an overall percentile or a probability of safety.");
        return new("Overall assessment",F2(Grades.Round2(overall.Score))+" % | Grade "+overall.Grade+" | "+overall.Performance,
            (fictional?"Fictional example | ":"")+source,lines.ToArray());
    }
}
