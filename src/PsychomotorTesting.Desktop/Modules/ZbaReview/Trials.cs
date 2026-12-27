namespace ZbaReview;
public enum Shape { Straight, Diagonal, Sinusoidal }
public static class Limits
{
    // Seconds allowed after the dot disappears for the GREEN press, and after the marker appears for confirming the position.
    public const double TimeDeadlineSeconds=60,PositionSeconds=60;
    public const int PhaseTrials=24,ScoredTrials=48;
}
public record Trial(int Number, Shape Path, int Heading, bool Vertical, int Direction, int SpeedBand, double Travel, double CrossingSeconds, double HideFraction, double Offset, double Drift, double Amplitude, double Phase, bool TimingOnly, double Cycles=0, bool LateBoost=false)
{
    public static string[] HeadingNames=["Left to right","Upper left to lower right","Top to bottom","Upper right to lower left","Right to left","Lower right to upper left","Bottom to top","Lower left to upper right"];
    public string HeadingName=>HeadingNames[Heading];
    public double HideSeconds=>CrossingSeconds*HideFraction;
    public double Along(double fraction)=>Direction*Travel*(fraction-.5);
    // The path after the dot disappears is the same path function as before it, so a straight line stays straight,
    // a diagonal stays diagonal and a sine wave keeps repeating.
    public double MarkerLimit=>Vertical?450:260;
    public double LineLimit=>MarkerLimit+10;
    // Length of the selectable crossing line: the marker moves from -MarkerLimit to +MarkerLimit.
    public double LineLength=>2*MarkerLimit;
    public double HiddenSeconds=>CrossingSeconds-HideSeconds;
    public double Across(double fraction)
    {
        double bend=Path==Shape.Sinusoidal?Amplitude*Math.Sin(Phase+2*Math.PI*Cycles*fraction):0;
        return Offset+Drift*(fraction-.5)+bend;
    }
    public double TruePosition=>Across(1);
    public (double X,double Y) Screen(double fraction)=>ScreenAt(Along(fraction),Across(fraction));
    public (double X,double Y) ScreenAt(double along,double across)=>Vertical?(500+across,300+along):(500+along,300+across);
}
public record Result(int Trial,string Path,string Heading,string Axis,int Direction,int SpeedBand,bool TimingOnly,double TrueTimeS,double HideTimeS,double? ResponseTimeS,double? TimeErrorS,double TruePosition,double? ResponsePosition,double? PositionError,string Status,bool LateBoost,double HiddenS,double LineLength,int VisiblePresses);
public record Summary(int TimeValid,int DirectionValid,int TimeMissing,int DirectionMissing,int Early,int OnTime,int Late,double? MeanSignedTimeErrorS,double? MedianSignedTimeErrorS);
public static class Plan
{
    // Counts of valid and missing responses. A trial without a GREEN press has no valid time response,
    // and a combined trial without a confirmed position has no valid direction response.
    public static Summary Summarise(IReadOnlyList<Result> rows)
    {
        var times=rows.Where(r=>r.TimeErrorS.HasValue).Select(r=>r.TimeErrorS!.Value).ToArray();
        int positions=rows.Count(r=>!r.TimingOnly&&r.PositionError.HasValue),positionTrials=rows.Count(r=>!r.TimingOnly);
        double? median=null;if(times.Length>0){var a=times.Order().ToArray();median=(a[(a.Length-1)/2]+a[a.Length/2])/2;}
        return new(times.Length,positions,rows.Count-times.Length,positionTrials-positions,times.Count(x=>x<0),times.Count(x=>x==0),times.Count(x=>x>0),times.Length>0?times.Average():null,median);
    }
    public static List<Trial> Create(int seed,bool practice)
    {
        var rng=new Random(seed);var trials=new List<Trial>();
        if(practice)
        {
            // Two simple time-only examples, followed by four combined examples.
            trials.Add(Make(rng,0,Shape.Straight,0,false,true));
            trials.Add(Make(rng,3,Shape.Diagonal,1,true,true));
            trials.Add(Make(rng,6,Shape.Straight,0,true,false));
            trials.Add(Make(rng,1,Shape.Diagonal,1,false,false));
            trials.Add(Make(rng,4,Shape.Sinusoidal,1,false,false));
            trials.Add(Make(rng,7,Shape.Diagonal,2,false,false));
        }
        else
        {
            // Phase 1: 24 trials with time estimation only. Phase 2: 24 trials with time and direction (position) estimation.
            // Each phase has 8 straight, 8 diagonal and 8 sinusoidal paths, covering all 8 headings.
            var first=Phase(rng,true);
            var second=Phase(rng,false);
            // Reserve half of the fast trials of phase 2 for its last quarter. Most of those get a modest extra speed increase;
            // the last trial is fast.
            var fast=second.Where(t=>t.SpeedBand==2).ToList();
            var other=second.Where(t=>t.SpeedBand!=2).ToList();
            Shuffle(fast,rng);Shuffle(other,rng);
            int reserved=fast.Count/2,laterOther=other.Count/8;
            var early=fast.Take(fast.Count-reserved).Concat(other.Take(other.Count-laterOther)).ToList();
            Shuffle(early,rng);
            int boosted=Math.Max(0,reserved-1);
            var late=fast.Skip(fast.Count-reserved).Select((t,i)=>i<boosted?t with
                {CrossingSeconds=t.CrossingSeconds/1.18,LateBoost=true}:t)
                .Concat(other.Skip(other.Count-laterOther)).ToList();
            Shuffle(late,rng);
            int lastFast=late.FindLastIndex(t=>t.LateBoost);
            (late[lastFast],late[^1])=(late[^1],late[lastFast]);
            trials=first.Concat(early).Concat(late).ToList();
        }
        return trials.Select((t,i)=>t with{Number=i+1}).ToList();
    }
    private static List<Trial> Phase(Random rng,bool timingOnly)
    {
        var list=new List<Trial>();
        int r=timingOnly?0:1;
        for(int h=0;h<8;h++)
        {
            bool diagonal=h%2==1;
            // Straight paths use the four axis headings twice, diagonal paths the four diagonal headings twice,
            // sine waves all eight headings once.
            for(int k=0;k<2;k++)
            {
                var shape=diagonal?Shape.Diagonal:Shape.Straight;
                list.Add(Make(rng,h,shape,(h+(int)shape+k+2)%3,Vertical(h,(int)shape,k+(timingOnly?0:2)),timingOnly));
            }
            list.Add(Make(rng,h,Shape.Sinusoidal,(h+2+r+2)%3,Vertical(h,2,r),timingOnly));
        }
        Shuffle(list,rng);
        return list;
    }
    private static bool Vertical(int heading,int shape,int repeat)=>heading%2==0?heading==2||heading==6:(shape+repeat)%2==0;
    private static void Shuffle(List<Trial> list,Random rng)
        =>rng.Shuffle(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(list));
    private static Trial Make(Random rng,int heading,Shape shape,int band,bool vertical,bool timingOnly)
    {
        int[] dx=[1,1,0,-1,-1,-1,0,1],dy=[0,1,1,1,0,-1,-1,-1];
        int direction=vertical?dy[heading]:dx[heading];
        int cross=vertical?dx[heading]:dy[heading];
        // Main-axis travel uses most of the 1000 x 600 assessment field.
        double travel=vertical?440+rng.NextDouble()*60:730+rng.NextDouble()*120;
        // Retain the previous broad timing bands, with extra time for a
        // clearly observable periodic wave. Physical speeds depend on display scale.
        double nominalTravel=340+rng.NextDouble()*45;
        double speed=new[]{28.0,36.0,47.0}[band];
        double crossing=nominalTravel/speed*(shape==Shape.Sinusoidal?1.15:1.0);
        double drift=cross==0?0:cross*(vertical?300+rng.NextDouble()*100:220+rng.NextDouble()*50);
        if(shape==Shape.Straight)drift=0;
        double sign=rng.NextDouble()<.5?-1:1;
        double hide=.59+rng.NextDouble()*.09;
        double amplitude=sign*(45+rng.NextDouble()*25);
        double cycles=0,phase=0;
        if(shape==Shape.Sinusoidal)
        {
            // Compact, evenly spaced sine waves over the wide travel field.
            // More cycles reduce the stretched look without shrinking the
            // whole stimulus area. Scale amplitude to the wavelength.
            double visibleCycles=3.20+rng.NextDouble()*.25;
            double hiddenCycles=.65+rng.NextDouble()*.13;
            cycles=visibleCycles+hiddenCycles;
            hide=visibleCycles/cycles;
            double wavelength=travel/cycles;
            amplitude=sign*Math.Min(vertical?65:90,wavelength*(.46+rng.NextDouble()*.05));
            // Align the target with a true transverse extremum, including
            // diagonal drift. Randomly select upper or lower endpoint.
            double omega=2*Math.PI*cycles;
            double endAngle=Math.Acos(Math.Clamp(-drift/(amplitude*omega),-1,1));
            if(rng.NextDouble()<.5)endAngle=2*Math.PI-endAngle;
            phase=endAngle-omega;
        }
        // Leave margin for the entire oscillation, not only the crossing.
        double limit=vertical?450:260;
        double room=Math.Max(0,limit-16-Math.Abs(drift)/2-(shape==Shape.Sinusoidal?Math.Abs(amplitude):0));
        double offset=(rng.NextDouble()*2-1)*Math.Min(room,vertical?95:65);
        return new(0,shape,heading,vertical,direction,band,travel,crossing,hide,
            offset,drift,amplitude,phase,timingOnly,cycles);
    }
    public static Result Score(Trial t,double? time,double? pos,int visiblePresses=0)=>new(t.Number,t.Path.ToString(),t.HeadingName,t.Vertical?"Vertical":"Horizontal",t.Direction,t.SpeedBand,t.TimingOnly,t.CrossingSeconds,t.HideSeconds,time,time-t.CrossingSeconds,t.TruePosition,pos,pos-t.TruePosition,time.HasValue&&(t.TimingOnly||pos.HasValue)?"Complete":"Incomplete",t.LateBoost,t.HiddenSeconds,t.LineLength,visiblePresses);
    public static double? MedianAbsolute(IEnumerable<double?> values)
    {
        var a=values.Where(x=>x.HasValue).Select(x=>Math.Abs(x!.Value)).Order().ToArray();
        return a.Length==0?null:(a[(a.Length-1)/2]+a[a.Length/2])/2;
    }
}
