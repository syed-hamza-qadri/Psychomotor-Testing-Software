namespace ZbaReview;
public enum Shape { Linear, Curve, Sinusoidal }
public record Trial(int Number, Shape Path, int Heading, bool Vertical, int Direction, int SpeedBand, double Travel, double CrossingSeconds, double HideFraction, double Offset, double Drift, double Amplitude, double Phase, bool TimingOnly, double Cycles=0, bool LateBoost=false)
{
    public static string[] HeadingNames=["Left to right","Upper left to lower right","Top to bottom","Upper right to lower left","Right to left","Lower right to upper left","Bottom to top","Lower left to upper right"];
    public string HeadingName=>HeadingNames[Heading];
    public double HideSeconds=>CrossingSeconds*HideFraction;
    public double Along(double fraction)=>Direction*Travel*(fraction-.5);
    // Only the nonperiodic curve settles to a straight approach. A sine wave
    // repeats the exact observed pattern, with no hidden transition.
    public double MarkerLimit=>Vertical?450:260;
    public double LineLimit=>MarkerLimit+10;
    public double StraightFromFraction=>HideFraction*.72;
    public double Across(double fraction)
    {
        double u=Math.Clamp(fraction/StraightFromFraction,0,1);
        double bend=Path switch
        {
            Shape.Linear=>0,
            Shape.Curve=>Amplitude*(1-Math.Pow(1-u,3)),
            Shape.Sinusoidal=>Amplitude*Math.Sin(Phase+2*Math.PI*Cycles*fraction),
            _=>throw new ArgumentOutOfRangeException()
        };
        return Offset+Drift*(fraction-.5)+bend;
    }
    public double TruePosition=>Across(1);
    public (double X,double Y) Screen(double fraction)=>ScreenAt(Along(fraction),Across(fraction));
    public (double X,double Y) ScreenAt(double along,double across)=>Vertical?(500+across,300+along):(500+along,300+across);
}
public record Result(int Trial,string Path,string Heading,string Axis,int Direction,int SpeedBand,bool TimingOnly,double TrueTimeS,double HideTimeS,double? ResponseTimeS,double? TimeErrorS,double TruePosition,double? ResponsePosition,double? PositionError,string Status,bool LateBoost);
public static class Plan
{
    public static List<Trial> Create(int seed,bool practice)
    {
        var rng=new Random(seed);var trials=new List<Trial>();
        if(practice)
        {
            // Two simple time-only examples, followed by four combined examples.
            trials.Add(Make(rng,0,Shape.Linear,0,false,true));
            trials.Add(Make(rng,3,Shape.Linear,1,true,true));
            trials.Add(Make(rng,6,Shape.Linear,0,true,false));
            trials.Add(Make(rng,1,Shape.Curve,1,false,false));
            trials.Add(Make(rng,4,Shape.Sinusoidal,1,false,false));
            trials.Add(Make(rng,7,Shape.Curve,2,false,false));
        }
        else
        {
            for(int h=0;h<8;h++)
            for(int s=0;s<3;s++)
            for(int r=0;r<2;r++)
            {
                bool vertical=h%2==0?(h==2||h==6):(s+r)%2==0;
                int band=(h+s+r+2)%3;
                trials.Add(Make(rng,h,(Shape)s,band,vertical,false));
            }
            // Reserve eight of the sixteen fast-band trials for the final
            // twelve, interleaved with four ordinary trials. Six get a
            // modest extra speed increase; the last trial is fast.
            var fast=trials.Where(t=>t.SpeedBand==2).ToList();
            var other=trials.Where(t=>t.SpeedBand!=2).ToList();
            Shuffle(fast,rng);Shuffle(other,rng);
            var early=fast.Take(8).Concat(other.Take(28)).ToList();
            Shuffle(early,rng);
            var late=fast.Skip(8).Select((t,i)=>i<6?t with
                {CrossingSeconds=t.CrossingSeconds/1.18,LateBoost=true}:t)
                .Concat(other.Skip(28)).ToList();
            Shuffle(late,rng);
            int lastFast=late.FindLastIndex(t=>t.LateBoost);
            (late[lastFast],late[^1])=(late[^1],late[lastFast]);
            trials=early.Concat(late).ToList();
        }
        return trials.Select((t,i)=>t with{Number=i+1}).ToList();
    }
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
        double sign=rng.NextDouble()<.5?-1:1;
        double hide=.59+rng.NextDouble()*.09;
        double amplitude=sign*(45+rng.NextDouble()*25);
        if(shape==Shape.Curve&&cross!=0)
            amplitude=Math.CopySign(Math.Min(Math.Abs(amplitude),Math.Abs(drift)*hide*.72*.8/Math.PI),amplitude);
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
        double room=Math.Max(0,limit-16-Math.Abs(drift)/2-(shape==Shape.Linear?0:Math.Abs(amplitude)));
        double offset=(rng.NextDouble()*2-1)*Math.Min(room,vertical?95:65);
        return new(0,shape,heading,vertical,direction,band,travel,crossing,hide,
            offset,drift,amplitude,phase,timingOnly,cycles);
    }
    public static Result Score(Trial t,double? time,double? pos)=>new(t.Number,t.Path.ToString(),t.HeadingName,t.Vertical?"Vertical":"Horizontal",t.Direction,t.SpeedBand,t.TimingOnly,t.CrossingSeconds,t.HideSeconds,time,time-t.CrossingSeconds,t.TruePosition,pos,pos-t.TruePosition,time.HasValue&&(t.TimingOnly||pos.HasValue)?"Complete":"Incomplete",t.LateBoost);
    public static double? MedianAbsolute(IEnumerable<double?> values)
    {
        var a=values.Where(x=>x.HasValue).Select(x=>Math.Abs(x!.Value)).Order().ToArray();
        return a.Length==0?null:(a[(a.Length-1)/2]+a[a.Length/2])/2;
    }
}
