using System.Globalization;
using System.IO;
using System.Text.Json;
using PsychomotorTesting.Core.Scoring;
using PsychomotorTesting.Infrastructure.Authentication;

namespace PsychomotorTesting.Desktop.Views.Preview;

// Reads the saved module results and builds the scores and grades of the Scoring and Grading
// Developer Specification v1.1 (EL-PILOT-2.0). The maths is in PsychomotorTesting.Core.Scoring.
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

    internal static DtMeasures? DtOf(AssessmentModuleSummary? item)
    {
        if(item is null||!item.Completed)return null;
        var phases=Prop(Prop(Record(item),"scoredResults"),"Phases");
        if(phases.ValueKind!=JsonValueKind.Array)return null;
        double?[] accuracy=new double?[3];
        string[] names=["Normal","Stress","Recovery"];
        foreach(var p in phases.EnumerateArray())
        {
            var name=Prop(p,"Phase");
            int index=name.ValueKind==JsonValueKind.String?Array.IndexOf(names,name.GetString()):-1;
            if(index<0||Num(p,"Correct") is not double c||Num(p,"Total") is not double t)return null;
            accuracy[index]=DtScoring.PhaseAccuracy((int)c,(int)t);
        }
        return accuracy.All(x=>x is not null)?new DtMeasures(accuracy[0]!.Value,accuracy[1]!.Value,accuracy[2]!.Value):null;
    }

    internal static double? SignalDPrime(AssessmentModuleSummary? item)
    {
        if(item is null||!item.Completed)return null;
        var data=Record(item);
        if(Prop(data,"scored").ValueKind!=JsonValueKind.Array)return null;
        var m=Prop(data,"metrics");
        if(Num(m,"Targets") is not double targets||Num(m,"Distractors") is not double others||
           Num(m,"Hits") is not double hits||Num(m,"FalseAlarmTrials") is not double alarms)return null;
        // A record of the earlier 20 minute test (440 non targets) keeps its own denominator and is not graded with the new norms.
        if(targets!=SignalScoring.Targets||others!=SignalScoring.NonTargets)return null;
        return SignalScoring.DPrime((int)hits,(int)targets,(int)alarms,(int)others);
    }

    internal static TwoHandResult? TwoHandOf(AssessmentModuleSummary? item)
    {
        if(item is null||!item.Completed)return null;
        var data=Record(item);
        var runs=Prop(data,"Runs");
        if(runs.ValueKind!=JsonValueKind.Array)return null;
        double cap=Num(data,"capSeconds")??0;
        if(cap<=0)return null;
        var byRun=new SortedDictionary<int,TwoHandRun>();
        foreach(var r in runs.EnumerateArray())
        {
            if(Prop(r,"Practice").ValueKind!=JsonValueKind.False)continue;
            var status=Prop(r,"Status");
            if(status.ValueKind!=JsonValueKind.String||status.GetString() is not ("Completed" or "TimedOut"))continue;
            if(Num(r,"Run") is not double run||Num(r,"TotalSeconds") is not double seconds||Num(r,"ErrorDurationPct") is not double error)continue;
            byRun[(int)run]=new TwoHandRun((int)run,seconds,error,status.GetString()=="TimedOut");
        }
        return TwoHandScoring.Evaluate(byRun.Values.ToList(),cap);
    }

    internal sealed record ZbaRows(int Trials,int TimingOnlyTrials,List<double> TimeErrors,List<double> PositionErrors,double TimingGrace,double PositionSeconds);

    internal static ZbaRows? ZbaRowsOf(AssessmentModuleSummary? item)
    {
        if(item is null||!item.Completed)return null;
        var data=Record(item);
        var rows=Prop(data,"test");
        if(rows.ValueKind!=JsonValueKind.Array)return null;
        var times=new List<double>();var positions=new List<double>();int count=0,timingOnly=0;
        foreach(var r in rows.EnumerateArray())
        {
            count++;
            bool only=Prop(r,"TimingOnly").ValueKind==JsonValueKind.True;
            if(only)timingOnly++;
            if(Num(r,"TimeErrorS") is double t)times.Add(t);
            if(!only&&Num(r,"PositionError") is double p)positions.Add(p);
        }
        var m=Prop(data,"metrics");
        return new ZbaRows(count,timingOnly,times,positions,Num(m,"timingGraceSeconds")??6,Num(m,"positionSeconds")??15);
    }

    internal static ZbaMeasures? ZbaOf(AssessmentModuleSummary? item)
    {
        var z=ZbaRowsOf(item);
        // 48 scored trials: 24 with time only and 24 with time and position. Records of the earlier form are not graded.
        if(z is null||z.Trials!=ZbaScoring.Trials||z.TimingOnlyTrials!=ZbaScoring.DirectionTrials)return null;
        return new ZbaMeasures(ZbaScoring.Median(z.TimeErrors.Select(Math.Abs).ToList()),z.TimeErrors.Count,
            ZbaScoring.Median(z.PositionErrors.Select(Math.Abs).ToList()),z.PositionErrors.Count);
    }

    internal sealed record CogFacts(int Hits,int CorrectRejections,int Omitted,int Restarted,double? MeanSeconds,double WorkingMinutes,double Accuracy);

    internal static CogFacts? CogOf(AssessmentModuleSummary? item)
    {
        if(item is null||!item.Completed)return null;
        var data=Record(item);
        var m=Prop(data,"metrics");
        if(Num(m,"Completed")!=CogScoring.Items||Num(m,"Hits") is not double hits||Num(m,"CorrectRejections") is not double cr)return null;
        if(CogScoring.Accuracy((int)hits,(int)cr) is not double accuracy)return null;
        int restarted=0;
        var scored=Prop(data,"scored");
        if(scored.ValueKind==JsonValueKind.Array)foreach(var r in scored.EnumerateArray())if(Num(r,"Restarts")>0)restarted++;
        return new CogFacts((int)hits,(int)cr,(int)(Num(m,"Omitted")??0),restarted,Num(m,"MeanSeconds"),Num(m,"WorkingMinutes")??0,accuracy);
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
        internal AssessmentMeasures Measures=new(null,null,null,null,null);
        internal List<string> Missing=new();
        internal ReferenceData? Reference;
        internal string Note="";
        internal AssessmentScore? Score;
        internal TwoHandResult? Hand;
        internal ZbaRows? Zba;
        internal CogFacts? Cog;
    }

    internal static Run Evaluate(IReadOnlyList<AssessmentModuleSummary> outcomes,string mode)
    {
        var run=new Run{Mode=mode,Applicable=mode=="Full assessment"};
        if(!run.Applicable)return run;
        AssessmentModuleSummary? Find(string code)=>outcomes.FirstOrDefault(x=>x.Code==code);
        var dt=DtOf(Find("DT"));
        double? dPrime=SignalDPrime(Find("SIGNAL"));
        run.Hand=TwoHandOf(Find("2HAND"));
        var zba=ZbaOf(Find("ZBA"));
        run.Zba=ZbaRowsOf(Find("ZBA"));
        run.Cog=CogOf(Find("COG"));
        run.Measures=new AssessmentMeasures(dt,dPrime,run.Hand is null?null:new TwoHandMeasures(run.Hand.MeanSeconds,run.Hand.MeanErrorPercent),zba,run.Cog?.Accuracy);
        if(dt is null)run.Missing.Add("Determination Test phases");
        if(dPrime is null)run.Missing.Add("Signal Detection (240 intervals)");
        if(run.Hand is null)run.Missing.Add("ten Two Hand runs");
        if(zba is null)run.Missing.Add("Time and Movement Anticipation (48 trials in two phases)");
        if(run.Cog is null)run.Missing.Add("200 Cognitrone items");
        var reference=ReferenceDataFile.Load(InputMode(outcomes),out var note);
        run.Reference=reference;run.Note=note;
        if(reference is not null)run.Score=AssessmentScoring.Score(reference,run.Measures);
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
                if(run.Measures.Dt is { } dt)
                {
                    lines.Add("On time accuracy: Normal "+F2(dt.Normal)+" %, Stress "+F2(dt.Stress)+" %, Recovery "+F2(dt.Recovery)+" %.");
                }
                break;
            case "2HAND":
                if(run.Hand is { } h)
                {
                    lines.Add("Mean adjusted duration: "+F2(h.MeanSeconds)+" s. Mean error duration: "+F2(h.MeanErrorPercent)+" %.");
                    lines.Add("Timeouts: "+h.Timeouts+" of 10 runs, counted as the time limit and 100 % error.");
                    lines.Add("Trainability: duration "+F2(h.TrainabilityTimePercent)+" % and error "+F2(h.TrainabilityErrorPoints)+" percentage points, from run 1 to run 10.");
                }
                break;
            case "ZBA":
                if(run.Zba is { } z)
                {
                    int timeMissing=z.Trials-z.TimeErrors.Count,directionMissing=ZbaScoring.DirectionTrials-z.PositionErrors.Count;
                    lines.Add("Valid responses: time "+z.TimeErrors.Count+" of "+z.Trials+", position "+z.PositionErrors.Count+" of "+ZbaScoring.DirectionTrials+". Missing: time "+timeMissing+", position "+directionMissing+".");
                    lines.Add("Deadlines: "+F2(z.TimingGrace)+" s after the crossing time for the time response and "+F2(z.PositionSeconds)+" s for confirming the position.");
                    int early=z.TimeErrors.Count(x=>x<0),late=z.TimeErrors.Count(x=>x>0);
                    lines.Add("Early responses: "+early+". Late responses: "+late+". On time: "+(z.TimeErrors.Count-early-late)+".");
                    if(z.TimeErrors.Count>0)lines.Add("Signed timing bias (mean of response time minus crossing time): "+F2(z.TimeErrors.Average())+" s.");
                }
                break;
            case "COG":
                if(run.Cog is { } c)
                {
                    lines.Add("Correct matches: "+c.Hits+"/"+CogScoring.MatchItems+" ("+F2(100.0*c.Hits/CogScoring.MatchItems)+" %). Correct rejections: "+c.CorrectRejections+"/"+CogScoring.NonMatchItems+" ("+F2(100.0*c.CorrectRejections/CogScoring.NonMatchItems)+" %).");
                    lines.Add("Errors: "+(CogScoring.Items-c.Hits-c.CorrectRejections-c.Omitted)+". Omissions: "+c.Omitted+".");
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
            else lines.Add("Grade withheld: this module has no valid result for scoring.");
        }
        return lines.ToArray();
    }

    private static ReportSection NotAvailable(string status,params string[] lines)=>
        new("Overall assessment","Not available",status,lines);

    internal static ReportSection Combined(Run run)
    {
        if(!run.Applicable)
            return new("Overall assessment","Not applicable","Full assessment only",["An overall score is calculated only for a completed full assessment."]);
        if(run.Missing.Count>0)
            return NotAvailable("Grade withheld",
                "Missing or invalid: "+string.Join(", ",run.Missing)+".",
                "Raw results are shown in the module sections. The overall score is never calculated from fewer than five modules.");
        if(run.Reference is null)
            return NotAvailable("Grade unavailable: no approved reference profile",run.Note,
                "Raw results are shown in the module sections. Scoring version "+ScoringSpec.Version+".");
        var score=run.Score!;
        if(score.Overall is null)
            return NotAvailable("Grade withheld","A module score could not be calculated from the reference data.");
        return Result(score,"Scoring version "+ScoringSpec.Version+" | Norm group "+run.Reference.Profile.NormGroup+" | Reference set "+run.Reference.Profile.Version,false);
    }

    // The fictional example of the specification: normalised scores 80, 75, 85, 65, 80 give 77.00 percent, grade B.
    internal static ReportSection Example()
    {
        double?[] scores=[80,75,85,65,80];
        var modules=new ModuleScore?[5];
        for(int i=0;i<5;i++)
        {
            var (g,p)=Grades.Lookup(scores[i]!.Value);
            modules[i]=new ModuleScore(AssessmentScoring.ModuleCodes[i],AssessmentScoring.ModuleNames[i],scores[i]!.Value,g,p,[]);
        }
        return Result(new AssessmentScore(modules,AssessmentScoring.Overall(scores)),"Fictional normalised scores",true);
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
                if(component.Grade is "C" or "C+")review.Add(module.Name+", "+component.Name.ToLowerInvariant());
            }
            if(module.Grade is "C" or "C+"&&module.Components.Count==0)review.Add(module.Name);
        }
        lines.Add("Equal weight of 20 % for each of the five modules. Overall = average of the five module scores.");
        if(review.Count>0)lines.Add("Areas requiring review: "+string.Join("; ",review)+".");
        lines.Add("A grade C or C+ marks an area for review. It is not a fitness determination.");
        lines.Add("The overall score is not percentage correct, an overall percentile or a probability of safety.");
        return new("Overall assessment",F2(Grades.Round2(overall.Score))+" % | Grade "+overall.Grade+" | "+overall.Performance,
            (fictional?"Fictional example | ":"")+source,lines.ToArray());
    }
}

// Reference file (see docs\SCORING.md). Nothing is installed with the software.
internal static class ReferenceDataFile
{
    internal static string FilePath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "EnduraLogics","ARSL-Psychomotor","ReferenceData","reference_results.json");

    private static string Text(JsonElement e,string key)=>e.ValueKind==JsonValueKind.Object&&e.TryGetProperty(key,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";

    internal static ReferenceData? Load(string inputMode,out string note)
    {
        try
        {
            string path=FilePath;
            if(!File.Exists(path)){note="No approved reference profile is installed.";return null;}
            if(new FileInfo(path).Length>5_000_000){note="The reference data file is too large.";return null;}
            using var doc=JsonDocument.Parse(File.ReadAllBytes(path));
            var root=doc.RootElement;
            if(root.ValueKind!=JsonValueKind.Object){note="The reference data file is not valid.";return null;}
            if(!root.TryGetProperty("profile",out var p)||p.ValueKind!=JsonValueKind.Object)
            {note="The reference data file has no profile. A file for an earlier scoring version cannot be used with "+ScoringSpec.Version+".";return null;}
            bool approved=p.TryGetProperty("approved",out var a)&&a.ValueKind==JsonValueKind.True;
            var profile=new ReferenceProfile(Text(p,"version"),Text(p,"normGroup"),Text(p,"occupation"),Text(p,"inputMode"),Text(p,"testForm"),Text(p,"scoringVersion"),approved,Text(p,"approvedBy"));
            if(!root.TryGetProperty("results",out var results)||results.ValueKind!=JsonValueKind.Object)
            {note="The reference data file has no results section.";return null;}
            var map=new Dictionary<ScoreMetric,IReadOnlyList<double>>();
            foreach(var metric in Enum.GetValues<ScoreMetric>())
            {
                if(!results.TryGetProperty(metric.ToString(),out var list)||list.ValueKind!=JsonValueKind.Array)
                {note="The reference data file is missing "+metric+".";return null;}
                var values=new List<double>();
                foreach(var entry in list.EnumerateArray())
                {
                    if(entry.ValueKind!=JsonValueKind.Number||!entry.TryGetDouble(out var number))
                    {note="The reference data file has a value that is not a number in "+metric+".";return null;}
                    values.Add(number);
                }
                map[metric]=values;
            }
            var data=ReferenceData.Create(profile,map,inputMode,ScoringSpec.TestForm,out var problem);
            note=data is null?"Reference data not accepted: "+problem:"";
            return data;
        }
        catch(Exception ex) when (ex is IOException||ex is UnauthorizedAccessException||ex is JsonException)
        {
            DiagnosticLog.Fault("reference-data",ex);
            note="The reference data file could not be read.";
            return null;
        }
    }
}
