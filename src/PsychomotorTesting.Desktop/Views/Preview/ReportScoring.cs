using System.Globalization;
using System.IO;
using System.Text.Json;
using PsychomotorTesting.Core.Scoring;
using PsychomotorTesting.Infrastructure.Authentication;

namespace PsychomotorTesting.Desktop.Views.Preview;

// Reads the saved module results and builds the extra measures and the combined score of
// the client document "Workflow and Scoring v1.1". The maths is in PsychomotorTesting.Core.Scoring.
internal static class ReportScoring
{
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

    internal static double? SignalDPrime(AssessmentModuleSummary? item)
    {
        if(item is null||!item.Completed)return null;
        var data=Record(item);
        if(Prop(data,"scored").ValueKind!=JsonValueKind.Array)return null;
        var m=Prop(data,"metrics");
        if(Num(m,"Targets") is not double targets||Num(m,"Distractors") is not double others||
           Num(m,"Hits") is not double hits||Num(m,"FalseAlarmTrials") is not double alarms)return null;
        if(targets!=40||others!=440)return null;
        return SignalScoring.DPrime((int)hits,(int)targets,(int)alarms,(int)others);
    }

    internal static TwoHandMeans? TwoHandMeansOf(AssessmentModuleSummary? item)
    {
        if(item is null||!item.Completed)return null;
        var runs=Prop(Record(item),"Runs");
        if(runs.ValueKind!=JsonValueKind.Array)return null;
        var byRun=new SortedDictionary<int,TwoHandRunMeasure>();
        foreach(var r in runs.EnumerateArray())
        {
            if(Prop(r,"Practice").ValueKind!=JsonValueKind.False)continue;
            var status=Prop(r,"Status");
            if(status.ValueKind!=JsonValueKind.String||status.GetString()!="Completed")continue;
            if(Prop(r,"Comparable").ValueKind!=JsonValueKind.True)continue;
            if(Num(r,"Run") is not double run||Num(r,"TotalSeconds") is not double seconds||Num(r,"ErrorDurationPct") is not double error)continue;
            byRun[(int)run]=new TwoHandRunMeasure((int)run,true,seconds,error); // a later attempt of the same run replaces the earlier one
        }
        return TwoHandScoring.Means(byRun.Values.ToList());
    }

    private static double? DtAccuracy(AssessmentModuleSummary? item)
    {
        if(item is null||!item.Completed)return null;
        var phases=Prop(Prop(Record(item),"scoredResults"),"Phases");
        if(phases.ValueKind!=JsonValueKind.Array)return null;
        double correct=0,total=0;int count=0;
        foreach(var p in phases.EnumerateArray())
        {
            if(Num(p,"Correct") is not double c||Num(p,"Total") is not double t)return null;
            correct+=c;total+=t;count++;
        }
        return count==3&&total==405?100*correct/total:null;
    }

    private static (double? Time,double? Position) Zba(AssessmentModuleSummary? item)
    {
        if(item is null||!item.Completed)return (null,null);
        var m=Prop(Record(item),"metrics");
        return (Num(m,"medianTimeS"),Num(m,"medianPosition"));
    }

    private static double? CogAccuracy(AssessmentModuleSummary? item)
    {
        if(item is null||!item.Completed)return null;
        var m=Prop(Record(item),"metrics");
        return Num(m,"Completed")==200?Num(m,"Accuracy"):null;
    }

    private static ReportSection NotAvailable(string status,params string[] lines)=>
        new("Combined score (provisional)","Not available",status,lines);

    internal static ReportSection Combined(IReadOnlyList<AssessmentModuleSummary> outcomes,string mode)
    {
        if(mode!="Full assessment")
            return new("Combined score (provisional)","Not applicable","Full assessment only",["A combined score is calculated only for a completed full assessment."]);
        AssessmentModuleSummary? Find(string code)=>outcomes.FirstOrDefault(x=>x.Code==code);
        var hand=TwoHandMeansOf(Find("2HAND"));
        var zba=Zba(Find("ZBA"));
        var measures=new ModuleMeasures(DtAccuracy(Find("DT")),SignalDPrime(Find("SIGNAL")),hand?.MeanDurationSeconds,hand?.MeanErrorPercent,zba.Time,zba.Position,CogAccuracy(Find("COG")));
        var missing=new List<string>();
        if(measures.DtAccuracy is null)missing.Add("Determination accuracy");
        if(measures.SignalDPrime is null)missing.Add("Signal Detection d prime");
        if(measures.TwoHandDuration is null)missing.Add("Two Hand means of ten runs");
        if(measures.ZbaMdt is null||measures.ZbaMdd is null)missing.Add("Time and Movement MDT and MDD");
        if(measures.CogAccuracy is null)missing.Add("Cognitrone accuracy");
        if(missing.Count>0)
            return NotAvailable("No partial grade is given","Missing or invalid: "+string.Join(", ",missing)+".","A module that was not completed gives no combined score.");
        var reference=ReferenceDataFile.Load(out var note);
        if(reference is null)
            return NotAvailable("No validated reference data",note,"Raw results are kept in the sections above. No partial grade is given.");
        var scores=NormalisedScoring.ModuleScores(reference,measures);
        var overall=OverallScoring.Combine(scores);
        if(overall is null)
            return NotAvailable("No partial grade is given","A module score could not be calculated from the reference data.");
        return Result(overall,scores,"Reference data: "+reference.Version,false);
    }

    // The fictional example of the client document: normalised scores 80, 75, 85, 65, 80 give 77.00 percent, grade B.
    internal static ReportSection Example()
    {
        double?[] scores=[80,75,85,65,80];
        return Result(OverallScoring.Combine(scores)!,scores,"Fictional normalised scores",true);
    }

    private static ReportSection Result(OverallResult overall,double?[] scores,string source,bool fictional)
    {
        string[] names=["Determination","Signal Detection","Two Hand Coordination","Time and Movement Anticipation","Cognitrone"];
        var lines=new List<string>();
        for(int i=0;i<names.Length;i++)lines.Add(names[i]+" (normalised): "+(scores[i]??0).ToString("0.00",CultureInfo.InvariantCulture)+" %");
        lines.Add("Equal weight of 20 % for each module. Overall index = average of the five scores.");
        lines.Add("An averaged index is not percentage correct, an overall percentile or a probability of safety.");
        return new("Combined score (provisional)",
            overall.Index.ToString("0.00",CultureInfo.InvariantCulture)+" % | Grade "+overall.Grade+" | "+overall.Performance,
            (fictional?"Fictional example | ":"Provisional | ")+source,lines.ToArray());
    }
}

// Optional file with reference results (see docs\SCORING.md). Nothing is installed with the software.
internal static class ReferenceDataFile
{
    internal static string FilePath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "EnduraLogics","ARSL-Psychomotor","ReferenceData","reference_results.json");

    internal static ReferenceData? Load(out string note)
    {
        try
        {
            string path=FilePath;
            if(!File.Exists(path)){note="No validated reference data is installed.";return null;}
            if(new FileInfo(path).Length>5_000_000){note="The reference data file is too large.";return null;}
            using var doc=JsonDocument.Parse(File.ReadAllBytes(path));
            var root=doc.RootElement;
            if(root.ValueKind!=JsonValueKind.Object){note="The reference data file is not valid.";return null;}
            string version=root.TryGetProperty("version",out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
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
            var data=ReferenceData.Create(version,map,out var problem);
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
