namespace DtReview;

internal record Trial(int Number,string Phase,string Target,int Row,int IntervalMs);
internal record Exposure(Trial Trial,double OnsetMs);
internal record Press(string Control,double AtMs);
internal record Outcome(Trial Trial,double OnsetMs,string Classification,string? Response,double? ReactionMs);
internal record Metrics(string Phase,int Total,int Correct,int Delayed,int Incorrect,int Missed,int ExtraPresses,double? AccuracyPercent,double? MeanCorrectMs,double? MedianCorrectMs,double? MeanDelayedMs);
internal record Evaluation(Outcome[] Outcomes,Metrics[] Phases,Metrics Overall,Press[] ExtraPresses);

internal static class Plan
{
    public static readonly string[] Colours=["RED","GREEN","BLUE","YELLOW","WHITE"];
    public static readonly string[] Audio=["AUDIOLOW","AUDIOHIGH"];
    public static readonly string[] Pedals=["PEDALLEFT","PEDALRIGHT"];
    public static readonly string[] All=[..Colours,..Audio,..Pedals];
    public static readonly string[] PracticeNames=["Colour practice","Audio self-check","Pedal practice","Combined practice","Fast-paced practice"];
    public static Trial[] Practice(int stage,int seed)
    {
        var pool=stage switch {0=>Colours,2=>Pedals,3 or 4=>All,_=>throw new ArgumentOutOfRangeException(nameof(stage))};
        int count=stage switch{0=>10,2=>8,3 or 4=>18,_=>throw new ArgumentOutOfRangeException(nameof(stage))};
        // For two-alternative practice allow repeats, because strict alternation is predictable.
        return Block(new Random(seed),PracticeNames[stage],pool,count,stage==4?1000:1500,0,null,pool.Length>2).ToArray();
    }
    public static Trial[] Test(int seed)
    {
        var r=new Random(seed); var trials=new List<Trial>();
        foreach(var phase in new[]{("Normal",1500,135),("Stress",1000,135),("Recovery",1500,135)})
            trials.AddRange(Block(r,phase.Item1,All,phase.Item3,phase.Item2,trials.Count,trials.LastOrDefault()?.Target,true));
        return trials.ToArray();
    }
    private static List<Trial> Block(Random r,string phase,string[] pool,int count,int interval,int offset,string? previous,bool noRepeat)
    {
        // Balanced exposure counts within phase; retry shuffled list until a safe sequence is obtained via local swaps.
        var order=pool.OrderBy(_=>r.Next()).ToArray();
        var items=Enumerable.Range(0,count).Select(i=>order[i%order.Length]).OrderBy(_=>r.Next()).ToArray();
        if(noRepeat)
        {
            // Greedy selection with preference for larger remaining groups avoids a stranded same-target tail.
            var remaining=items.GroupBy(x=>x).ToDictionary(g=>g.Key,g=>g.Count());
            for(int i=0;i<count;i++)
            {
                var choices=remaining.Where(x=>x.Value>0 && x.Key!=previous).ToArray();
                if(choices.Length==0)throw new InvalidOperationException("Cannot create balanced schedule.");
                // Choose randomly among feasible next targets; no repeated adjacent target.
                var feasible=choices.Where(x=>remaining.All(y=>y.Value-(y.Key==x.Key?1:0)<=((count-i-1)+(y.Key==x.Key?0:1))/2)).ToArray();
                var choice=(feasible.Length>0?feasible:choices.OrderByDescending(x=>x.Value).Take(1).ToArray());
                var selected=choice[r.Next(choice.Length)].Key;
                items[i]=selected;remaining[selected]--;previous=selected;
            }
        }
        return items.Select((x,i)=>new Trial(offset+i+1,phase,x,r.Next(2),interval)).ToList();
    }
}
// Pause checkpoint operates on the existing schedule; no trial is re-randomized.
internal static class Interruption
{
    internal static double? Rewind(List<Exposure> exposures,List<Press> presses,ref int index,double? pending)
    {
        if(pending.HasValue||exposures.Count==0)return pending;
        double onset=exposures[^1].OnsetMs;
        exposures.RemoveAt(exposures.Count-1);index--;
        presses.RemoveAll(p=>p.AtMs>=onset);
        return onset;
    }
}
internal static class Scoring
{
    public static Evaluation Evaluate(IReadOnlyList<Exposure> exposures,IReadOnlyList<Press> presses,double endMs)
    {
        var rows=new Outcome?[exposures.Count]; var extras=new List<Press>();int current=-1;
        foreach(var p in presses.OrderBy(p=>p.AtMs))
        {
            if(p.AtMs>=endMs)continue;
            while(current+1<exposures.Count&&exposures[current+1].OnsetMs<=p.AtMs)current++;
            if(current<0){extras.Add(p);continue;}
            var now=exposures[current];
            double rt=p.AtMs-now.OnsetMs;
            // Current correct response takes priority. A delayed response may match only the preceding unanswered
            // stimulus in the same phase, before one extra interval expires. Repeated target ambiguity is avoided in test.
            if(rows[current]==null&&p.Control==now.Trial.Target&&rt<now.Trial.IntervalMs)
                rows[current]=new(now.Trial,now.OnsetMs,"Correct",p.Control,rt);
            else if(rows[current]==null&&p.Control==now.Trial.Target&&rt>=now.Trial.IntervalMs&&rt<2*now.Trial.IntervalMs)
                rows[current]=new(now.Trial,now.OnsetMs,"Delayed",p.Control,rt);
            else if(current>0&&rows[current-1]==null&&exposures[current-1].Trial.Phase==now.Trial.Phase
                &&now.Trial.Target!=exposures[current-1].Trial.Target
                &&p.Control==exposures[current-1].Trial.Target
                &&p.AtMs-exposures[current-1].OnsetMs<2*exposures[current-1].Trial.IntervalMs)
            {
                var prev=exposures[current-1];rows[current-1]=new(prev.Trial,prev.OnsetMs,"Delayed",p.Control,p.AtMs-prev.OnsetMs);
            }
            else if(rows[current]==null&&rt<now.Trial.IntervalMs)
                rows[current]=new(now.Trial,now.OnsetMs,"Incorrect",p.Control,rt);
            else extras.Add(p);
        }
        // Only fully exposed trials are counted, with the final interrupted exposure excluded by the caller.
        var outcomes=exposures.Select((e,i)=>rows[i]??new Outcome(e.Trial,e.OnsetMs,"Missed",null,null)).ToArray();
        var phases=outcomes.GroupBy(x=>x.Trial.Phase).Select(g=>
        {
            var group=g.ToArray();int first=Array.FindIndex(outcomes,x=>x.Trial.Number==group[0].Trial.Number);
            int after=first+group.Length;
            double start=group[0].OnsetMs,stop=after<outcomes.Length?outcomes[after].OnsetMs:endMs;
            return Summarize(g.Key,group,extras.Count(x=>x.AtMs>=start&&x.AtMs<stop));
        }).ToArray();
        return new(outcomes,phases,Summarize("Overall",outcomes,extras.Count),extras.ToArray());
    }
    private static Metrics Summarize(string phase,Outcome[] a,int extra)
    {
        int Count(string s)=>a.Count(x=>x.Classification==s);
        var correct=a.Where(x=>x.Classification=="Correct").Select(x=>x.ReactionMs!.Value).Order().ToArray();
        var late=a.Where(x=>x.Classification=="Delayed").Select(x=>x.ReactionMs!.Value).ToArray();
        return new(phase,a.Length,Count("Correct"),Count("Delayed"),Count("Incorrect"),Count("Missed"),extra,
            a.Length==0?null:100.0*correct.Length/a.Length,correct.Length==0?null:correct.Average(),
            correct.Length==0?null:(correct[(correct.Length-1)/2]+correct[correct.Length/2])/2,late.Length==0?null:late.Average());
    }
}
