using System.IO;

namespace CogReview;
public record Figure(string Id,int[] Nodes);
public record Trial(int Number,int Group,Figure[] Upper,Figure Lower)
{
    public int MatchIndex=>Array.FindIndex(Upper,f=>f.Id==Lower.Id);
    public bool Match=>MatchIndex>=0;
}
public record Plan(Trial[] Guided,Trial[] Practice,Trial[] Scored);
public static class Generator
{
    // Original 3x3 point-grid path library. No external figures or item sequences.
    public static List<Figure> Bank(int edges)
    {
        var result=new Dictionary<string,Figure>();
        void Visit(List<int> p)
        {
            if(p.Count==edges+1)
            {
                if(p.Max(x=>x%3)-p.Min(x=>x%3)!=2||p.Max(x=>x/3)-p.Min(x=>x/3)!=2)return;
                var segments=new HashSet<string>();
                for(int i=1;i<p.Count;i++)
                {
                    int a=p[i-1],b=p[i],dx=Math.Sign(b%3-a%3),dy=Math.Sign(b/3-a/3);
                    int n=Math.Max(Math.Abs(b%3-a%3),Math.Abs(b/3-a/3));
                    for(int j=0;j<n;j++)
                    {
                        int c=a+dx+3*dy;
                        if(!segments.Add($"{Math.Min(a,c)}-{Math.Max(a,c)}"))return;
                        a=c;
                    }
                }
                string id=string.Join(";",segments.OrderBy(x=>x,StringComparer.Ordinal));
                result.TryAdd(id,new(id,p.ToArray()));return;
            }
            int a0=p[^1];
            for(int b=0;b<9;b++)
            {
                if(p.Contains(b))continue;
                int dx=b%3-a0%3,dy=b/3-a0/3;
                if(dx!=0&&dy!=0&&Math.Abs(dx)!=Math.Abs(dy))continue;
                if(p.Count>1)
                {
                    int q=p[^2],px=a0%3-q%3,py=a0/3-q/3;
                    if(dx*py==dy*px)continue;
                }
                p.Add(b);Visit(p);p.RemoveAt(p.Count-1);
            }
        }
        for(int a=0;a<9;a++)Visit(new(){a});
        return result.Values.OrderBy(f=>f.Id,StringComparer.Ordinal).ToList();
    }
    public static int DiagonalCount(Figure f)
    {
        int count=0;
        for(int i=1;i<f.Nodes.Length;i++)
            if(f.Nodes[i]%3!=f.Nodes[i-1]%3&&f.Nodes[i]/3!=f.Nodes[i-1]/3)count++;
        return count;
    }
    public static Plan Create(int seed)
    {
        var rng=new Random(seed);
        // Easy: open angles and bracket-like figures, at most one diagonal.
        // Intermediate: three strokes, more diagonal comparisons.
        // Advanced: original four-stroke figures, reserved for final five groups.
        var banks=new[]{
            Bank(2).ToArray(),
            Bank(3).Where(f=>DiagonalCount(f)<=1).ToArray(),
            Bank(3).Where(f=>DiagonalCount(f)>1).ToArray(),
            Bank(4).ToArray()
        };
        foreach(var pool in banks)rng.Shuffle(pool.AsSpan());
        var cursor=new int[banks.Length];
        var used=new HashSet<string>();
        Figure[] Pick(int band)
        {
            var pool=banks[band];
            var chosen=new List<Figure>();
            while(chosen.Count<10)
            {
                int i=cursor[band]++;
                if(i>=pool.Length)throw new InvalidOperationException("Insufficient distinct generated figures.");
                if(used.Add(pool[i].Id))chosen.Add(pool[i]);
            }
            return chosen.ToArray();
        }
        Trial[] Group(int group,int first,int band)
        {
            var chosen=Pick(band);
            var upper=chosen.Take(4).ToArray();var lower=chosen.ToArray();
            rng.Shuffle(lower.AsSpan());
            return lower.Select((fig,i)=>new Trial(first+i,group,upper,fig)).ToArray();
        }
        var demo=Pick(0);var demoTop=demo.Take(4).ToArray();
        var guided=new[]{new Trial(1,0,demoTop,demoTop[2]),new Trial(2,0,demoTop,demo[4])};
        var practice=Group(0,1,1);
        var scored=new List<Trial>();
        for(int i=0;i<20;i++)scored.AddRange(Group(i+1,i*10+1,i<10?1:i<15?2:3));
        return new(guided,practice,scored.ToArray());
    }
}
public record Rules
{
    public double SlowSeconds {get;init;}=5;
    public double TimeoutSeconds {get;init;}=60;
    public double SpeedAccuracyMinimum {get;init;}=.85;
    public int[] GradeMinimum {get;init;}=new[]{190,180,170,160};
    public double[] SpeedMaximum {get;init;}=new[]{2d,3d,4d,5d,6d};
    public void Validate()
    {
        if(!double.IsFinite(SlowSeconds)||SlowSeconds<=0||!double.IsFinite(TimeoutSeconds)||TimeoutSeconds<=SlowSeconds||TimeoutSeconds>600
          ||!double.IsFinite(SpeedAccuracyMinimum)||SpeedAccuracyMinimum<=0||SpeedAccuracyMinimum>1
          ||GradeMinimum is not {Length:4}||GradeMinimum.Any(x=>x<=0||x>200)||!GradeMinimum.SequenceEqual(GradeMinimum.Distinct().OrderDescending())
          ||SpeedMaximum is not {Length:5}||SpeedMaximum.Any(x=>!double.IsFinite(x)||x<=0||x>=TimeoutSeconds)||!SpeedMaximum.SequenceEqual(SpeedMaximum.Distinct().Order()))
             throw new InvalidDataException("Invalid review rules. Check review-rules.json.");
    }
}
public record Response(int Number,int Group,bool Match,int MatchIndex,string[] UpperIds,string LowerId,bool? Answer,double? Seconds,bool Correct,string Outcome,int Restarts)
{
    public static Response Create(Trial t,bool? answer,double? seconds,int restarts=0)
    {
        if(answer.HasValue!=seconds.HasValue || (seconds.HasValue&&(!double.IsFinite(seconds.Value)||seconds.Value<0)))throw new ArgumentException("Invalid response.");
        bool ok=answer.HasValue && answer.Value==t.Match;
        string outcome=answer is null?"Omitted":t.Match?(ok?"Hit":"Incorrect rejection"):(ok?"Correct rejection":"False alarm");
        return new(t.Number,t.Group,t.Match,t.MatchIndex,t.Upper.Select(x=>x.Id).ToArray(),t.Lower.Id,answer,seconds,ok,outcome,restarts);
    }
}
public record Metrics(int Completed,int Hits,int CorrectRejections,int IncorrectRejections,int FalseAlarms,int Omitted,int Correct,double Accuracy,double MatchAccuracy,double NonMatchAccuracy,double WorkingMinutes,double? MeanSeconds,double? MeanHitSeconds,double? MeanRejectionSeconds,double? MedianSeconds,double? StdDevSeconds,int Slow,double? SlowPercent,string Grade,string SpeedComment,bool SpeedInterpretable);
public static class Scoring
{
    private static double? Mean(IEnumerable<double> xs){var a=xs.ToArray();return a.Length>0?a.Average():null;}
    public static Metrics Calculate(IReadOnlyList<Response> rows,Rules r)
    {
        int h=rows.Count(x=>x.Outcome=="Hit"),cr=rows.Count(x=>x.Outcome=="Correct rejection"),ir=rows.Count(x=>x.Outcome=="Incorrect rejection"),fa=rows.Count(x=>x.Outcome=="False alarm"),omit=rows.Count(x=>x.Outcome=="Omitted");
        var times=rows.Where(x=>x.Seconds.HasValue).Select(x=>x.Seconds!.Value).Order().ToArray();
        double? avg=Mean(times),med=times.Length==0?null:(times[(times.Length-1)/2]+times[times.Length/2])/2;
        double? sd=avg.HasValue?Math.Sqrt(times.Average(x=>Math.Pow(x-avg.Value,2))):null;
        bool full=rows.Count==200&&rows.Select(x=>x.Number).Distinct().Count()==200&&rows.Count(x=>x.Match)==80;
        int correct=h+cr,slow=times.Count(x=>x>r.SlowSeconds);
        string grade=!full?"Incomplete":correct>=r.GradeMinimum[0]?"A":correct>=r.GradeMinimum[1]?"B+":correct>=r.GradeMinimum[2]?"B":correct>=r.GradeMinimum[3]?"C+":"C";
        bool restarted=rows.Any(x=>x.Restarts>0);
        bool speed=full&&omit==0&&!restarted&&h/80d>=r.SpeedAccuracyMinimum&&cr/120d>=r.SpeedAccuracyMinimum&&avg.HasValue;
        var comments=new[]{"Very quick decision-making ability","Good decision-making speed","Normal decision-making speed","Slightly delayed decision-making ability","Delayed decision-making ability","Significantly delayed decision-making ability"};
        int band=avg.HasValue?r.SpeedMaximum.Count(x=>avg.Value>x):0;
        string comment=speed?comments[band]:!full?"Withheld — incomplete session":omit>0?"Withheld — omitted responses":restarted?"Withheld — interrupted item exposure": "Withheld — insufficient accuracy in one or both categories";
        if(full&&!speed&&omit==0&&!restarted&&avg.HasValue&&avg.Value<=r.SpeedMaximum[1])comment+="; rapid responses with insufficient accuracy";
        return new(rows.Count,h,cr,ir,fa,omit,correct,100*correct/200d,100*h/80d,100*cr/120d,times.Sum()/60,avg,Mean(rows.Where(x=>x.Outcome=="Hit").Select(x=>x.Seconds!.Value)),Mean(rows.Where(x=>x.Outcome=="Correct rejection").Select(x=>x.Seconds!.Value)),med,sd,slow,times.Length>0?100d*slow/times.Length:null,grade,comment,speed);
    }
}
