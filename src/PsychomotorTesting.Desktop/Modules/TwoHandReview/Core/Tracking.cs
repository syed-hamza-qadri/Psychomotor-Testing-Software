namespace TwoHandReview.Core;

public readonly record struct Coord(double X,double Y)
{
    public double Distance(Coord p)=>Math.Sqrt(Math.Pow(X-p.X,2)+Math.Pow(Y-p.Y,2));
}
public static class Track
{
    public const double Width=34,Speed=140,Limit=180,Deadzone=.065,EndRadius=14;
    public static readonly Coord[] Points=Build();
    public static readonly Coord[] Gates=BuildGates();
    private static Coord[] Build()
    {
        Coord a=new(780,401),r=new(780,178),l=new(570,178),v=new(508,362),c=new(284,297);
        const double radius=129;
        var d=v.Distance(c);var angle=Math.Atan2(c.Y-v.Y,c.X-v.X)+Math.Asin(radius/d);
        var length=Math.Sqrt(d*d-radius*radius);
        Coord tangent=new(v.X+length*Math.Cos(angle),v.Y+length*Math.Sin(angle));
        var theta=Math.Atan2(tangent.Y-c.Y,tangent.X-c.X);
        var end=Math.PI/2-2*Math.PI;
        var list=new List<Coord>{a,r,l,v};
        for(int i=0;i<=90;i++){var t=theta+(end-theta)*i/90;list.Add(new(c.X+radius*Math.Cos(t),c.Y+radius*Math.Sin(t)));}
        list.Add(new(c.X+32,c.Y+radius));return list.ToArray();
    }
    private static Coord[] BuildGates()
    {
        // Sample the curve by arc distance; used for diagnostic coverage only.
        const double step=32;double next=step,travel=0;
        var list=new List<Coord>();
        for(int i=1;i<Points.Length;i++)
        {
            var a=Points[i-1];var b=Points[i];var len=a.Distance(b);
            while(next<=travel+len && len>0){double f=(next-travel)/len;list.Add(new(a.X+(b.X-a.X)*f,a.Y+(b.Y-a.Y)*f));next+=step;}
            travel+=len;
        }
        return list.ToArray();
    }
    public static double SegmentDistance(Coord p,Coord a,Coord b)
    {
        double dx=b.X-a.X,dy=b.Y-a.Y,den=dx*dx+dy*dy;
        double u=den==0?0:Math.Clamp(((p.X-a.X)*dx+(p.Y-a.Y)*dy)/den,0,1);
        return p.Distance(new(a.X+u*dx,a.Y+u*dy));
    }
    public static double Distance(Coord p)
    {
        double min=double.MaxValue;
        for(int i=1;i<Points.Length;i++)min=Math.Min(min,SegmentDistance(p,Points[i-1],Points[i]));
        return min;
    }
    public static bool Outside(Coord p)=>Distance(p)>Width/2;
    public static double Axis(double adc,double center)
    {
        double a=Math.Clamp((adc-center)/2048,-1,1);
        return Math.Abs(a)<Deadzone?0:a;
    }
}
public record PositionSample(double Seconds,double X,double Y,int AdcX,int AdcY,bool Outside);
public record RunResult(int Run,int Attempt,bool Practice,string Status,double TotalSeconds,double OutsideSeconds,
    int Excursions,double ErrorDurationPct,double CoveragePct,double CenterX,double CenterY,string Note,
    List<PositionSample> Samples)
{
    public bool Comparable=>Status=="Completed" && CoveragePct>=95;
}
public sealed class TrackingRun
{
    public Coord Cursor {get;private set;}=Track.Points[0];
    public double Elapsed {get;private set;}
    public double OutsideSeconds {get;private set;}
    public int Excursions {get;private set;}
    public bool IsOutside {get;private set;}
    public double Coverage=>100.0*_gate/Math.Max(1,Track.Gates.Length);
    private int _gate;
    private double _sampleAt;
    private readonly List<PositionSample> _samples=[];
    public string? Advance(double seconds,double ax,double ay,int adcX,int adcY)
    {
        if(seconds<=0)return null;
        // Supply actual monotonic frame interval; caller interrupts on excessive delay.
        double dt=Math.Min(seconds,Track.Limit-Elapsed);
        if(dt<=0)return "TimedOut";
        // Restrict only the outer playfield so the enlarged cursor stays visible.
        Cursor=new(Math.Clamp(Cursor.X+ax*Track.Speed*dt,110,830),Math.Clamp(Cursor.Y+ay*Track.Speed*dt,115,490));
        Elapsed+=dt;
        IsOutside=Track.Outside(Cursor);
        if(IsOutside){OutsideSeconds+=dt;if(!_wasOutside)Excursions++;}
        _wasOutside=IsOutside;
        while(_gate<Track.Gates.Length && Cursor.Distance(Track.Gates[_gate])<=Track.Width/2+5)_gate++;
        if(Elapsed>=_sampleAt){_samples.Add(new(Elapsed,Cursor.X,Cursor.Y,adcX,adcY,IsOutside));_sampleAt=Elapsed+.1;}
        if(Cursor.Distance(Track.Points[^1])<=Track.EndRadius)return "Completed";
        return Elapsed>=Track.Limit?"TimedOut":null;
    }
    private bool _wasOutside;
    public RunResult Result(int run,int attempt,bool practice,string status,double cx,double cy,string note="")
    {
        var reason=status=="Completed" && Coverage<95?"Route coverage below 95%; comparison excluded. "+note:note;
        return new(run,attempt,practice,status,Elapsed,OutsideSeconds,Excursions,
           Elapsed>0?100*OutsideSeconds/Elapsed:0,Coverage,cx,cy,reason,_samples.ToList());
    }
}
public record Improvement(double? TimeImprovementPct,double? ErrorImprovementPoints,double? ExcursionReduction);
public static class ProgressMath
{
    // Positive means improved. Percentage-point difference avoids division by zero for a perfect baseline.
    public static Improvement Compare(RunResult? basis,RunResult current)
    {
        if(basis is null || !basis.Comparable || !current.Comparable)return new(null,null,null);
        return new(basis.TotalSeconds>0?100*(basis.TotalSeconds-current.TotalSeconds)/basis.TotalSeconds:null,
            basis.ErrorDurationPct-current.ErrorDurationPct,basis.Excursions-current.Excursions);
    }
}
