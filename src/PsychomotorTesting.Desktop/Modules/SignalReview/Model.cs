namespace SignalReview;
public record Cell(int X,int Y);
public record Square(Cell A,Cell B,Cell C,Cell D)
{
    public Cell[] Corners=>new[]{A,B,C,D};
}
public record Frame(Cell[] Dots,Square? Target);
public record Trial(int Number,bool Target,Frame[] Frames);
public record Result(int Number,bool Target,double[] PressSeconds,int Restarts)
{
    public string Outcome=>Target?(PressSeconds.Length>0?"Hit":"Miss"):(PressSeconds.Length>0?"False alarm":"Correct inaction");
}
public static class Plan
{
    public const int Cols=22,Rows=13,DotCount=20;
    public const double Step=.5,Cycle=2.5;
    public const int Intervals=240;
    public static readonly Cell[] Cells=(from y in Enumerable.Range(0,Rows) from x in Enumerable.Range(0,Cols) select new Cell(x,y)).ToArray();
    private static readonly Square[] UnitSquares=(from y in Enumerable.Range(0,Rows-1) from x in Enumerable.Range(0,Cols-1) select new Square(new(x,y),new(x+1,y),new(x,y+1),new(x+1,y+1))).ToArray();
    public static bool Valid(HashSet<Cell> dots,Square? target)
    {
        // Reject ANY unintended exact square, including larger/rotated lattice squares.
        var allowed=target?.Corners.ToHashSet();
        if(allowed!=null&&!allowed.IsSubsetOf(dots))return false;
        foreach(var a in dots)foreach(var b in dots)
        {
            if(a==b)continue;
            int dx=b.X-a.X,dy=b.Y-a.Y;
            var c=new Cell(a.X-dy,a.Y+dx);var d=new Cell(b.X-dy,b.Y+dx);
            if(dots.Contains(c)&&dots.Contains(d))
            {
                if(allowed==null||!allowed.Contains(a)||!allowed.Contains(b)||!allowed.Contains(c)||!allowed.Contains(d))return false;
            }
        }
        return true;
    }
    public static Trial[] Create(int seed,bool practice)
    {
        var rng=new Random(seed);
        int n=practice?15:Intervals;
        var order=new bool[n];
        if(practice)
        {
            order[0]=true;
            foreach(var i in Enumerable.Range(1,n-1).OrderBy(_=>rng.Next()).Take(2))order[i]=true;
            if(order[1]&&order[2]){order[2]=false;order[4]=true;}
        }
        else
        {
            // 40 targets in 240 intervals: 10 in each quarter of 60 intervals, the first one early.
            // A target is never closer than 3 intervals to the next one, and the last 5 intervals have no target.
            const int quarter=60,perQuarter=10,minGap=3,tail=5;
            var picked=new List<int>();
            for(int q=0;q<n/quarter;q++)
            {
                int low=q*quarter,high=low+quarter-1-(q==n/quarter-1?tail:0);
                while(true)
                {
                    var set=new List<int>();
                    int from=low;
                    if(q==0){set.Add(1);from=1+minGap;}
                    int need=perQuarter-set.Count,range=high-from+1-(need-1)*(minGap-1);
                    var pool2=Enumerable.Range(0,range).ToArray();rng.Shuffle(pool2.AsSpan());
                    var chosen=pool2.Take(need).Order().ToArray();
                    for(int k=0;k<need;k++)set.Add(from+chosen[k]+k*(minGap-1));
                    if(picked.Count>0&&set[0]-picked[^1]<minGap)continue;
                    picked.AddRange(set);break;
                }
            }
            foreach(int position in picked)order[position]=true;
        }
        var dots=new HashSet<Cell>();
        var pool=Cells.ToArray();rng.Shuffle(pool.AsSpan());
        foreach(var c in pool){dots.Add(c);if(!Valid(dots,null))dots.Remove(c);if(dots.Count==DotCount)break;}
        if(dots.Count!=DotCount)throw new InvalidOperationException("Could not create dot field.");
        Frame Snapshot(Square? s)=>new(dots.OrderBy(p=>p.Y).ThenBy(p=>p.X).ToArray(),s);
        void Swap(Square? current,HashSet<Cell>? keep=null,Cell? required=null,HashSet<Cell>? forbidden=null,Cell? remove=null)
        {
            var removals=dots.Where(p=>(keep==null||!keep.Contains(p))&&(remove==null||p==remove)).ToArray();
            var additions=required==null?Cells.Where(p=>!dots.Contains(p)&&(forbidden==null||!forbidden.Contains(p))).ToArray():new[]{required!};
            rng.Shuffle(removals.AsSpan());rng.Shuffle(additions.AsSpan());
            foreach(var a in removals)foreach(var b in additions)
            {
                if(dots.Contains(b))continue;
                dots.Remove(a);dots.Add(b);
                if(Valid(dots,current))return;
                dots.Remove(b);dots.Add(a);
            }
            throw new InvalidOperationException("Could not safely update field.");
        }
        Frame[] prep=Array.Empty<Frame>();
        (Square square,Cell missing,Cell[] anchors) PrepareTarget(int swaps)
        {
            var original=dots.ToArray();
            var candidates=UnitSquares.Where(s=>s.Corners.Count(dots.Contains)>=1).ToArray();rng.Shuffle(candidates.AsSpan());
            foreach(var sq in candidates)
            {
                foreach(var missing in sq.Corners.Where(c=>!dots.Contains(c)))
                {
                    var anchors=sq.Corners.Where(c=>c!=missing).ToArray();
                    var absent=anchors.Where(c=>!dots.Contains(c)).ToArray();if(absent.Length>swaps)continue;
                    var keep=anchors.ToHashSet();var forbid=new HashSet<Cell>{missing};
                    var frames=new List<Frame>();
                    try
                    {
                        foreach(var a in absent){Swap(null,keep,a,forbid);frames.Add(Snapshot(null));}
                        while(frames.Count<swaps){Swap(null,keep,null,forbid);frames.Add(Snapshot(null));}
                        var before=dots.ToArray();
                        Swap(sq,keep,missing);
                        dots=new HashSet<Cell>(before);
                        prep=frames.ToArray();return(sq,missing,anchors);
                    }
                    catch(InvalidOperationException){dots=new HashSet<Cell>(original);}
                }
            }
            throw new InvalidOperationException("Could not prepare an unambiguous target.");
        }
        // Produced preparation frames are consumed by the preceding background interval.
        // Each target is formed by adding ONE missing corner.
        (Square square,Cell missing,Cell[] anchors)? next=null;
        if(order[0])next=PrepareTarget(3);
        var result=new List<Trial>();
        for(int i=0;i<n;i++)
        {
            var frames=new Frame[5];Square? active=null;Cell? missingCorner=null;
            if(order[i])
            {
                var t=next??throw new InvalidOperationException("Target preparation absent.");
                Swap(t.square,t.anchors.ToHashSet(),t.missing);active=t.square;missingCorner=t.missing;
            }
            else if(i>0)Swap(null);
            frames[0]=Snapshot(active);
            Swap(active,active?.Corners.ToHashSet());frames[1]=Snapshot(active);
            // Target lasts 1 second. Remove exactly the newly added corner.
            if(active!=null)Swap(null,null,null,new HashSet<Cell>{missingCorner!},missingCorner);
            else Swap(null);
            frames[2]=Snapshot(null);
            next=null;
            if(i+1<n&&order[i+1])
            {
                next=PrepareTarget(2);frames[3]=prep[0];frames[4]=prep[1];
            }
            else
            {
                Swap(null);frames[3]=Snapshot(null);Swap(null);frames[4]=Snapshot(null);
            }
            result.Add(new(i+1,order[i],frames));
        }
        return result.ToArray();
    }
}
public record Metrics(int Completed,int Targets,int Distractors,int Hits,int Misses,int FalseAlarmTrials,int FalseAlarmPresses,int ExtraTargetPresses,int CorrectInactions,double? HitRate,double? FalseAlarmRate,double? MeanHitSeconds,double? MedianHitSeconds);
public static class Scoring
{
    public static Metrics Calculate(IReadOnlyList<Result> rows)
    {
        int t=rows.Count(x=>x.Target),d=rows.Count-t,h=rows.Count(x=>x.Target&&x.PressSeconds.Length>0),f=rows.Count(x=>!x.Target&&x.PressSeconds.Length>0);
        var times=rows.Where(x=>x.Target&&x.PressSeconds.Length>0).Select(x=>x.PressSeconds[0]).Order().ToArray();
        return new(rows.Count,t,d,h,t-h,f,rows.Where(x=>!x.Target).Sum(x=>x.PressSeconds.Length),rows.Where(x=>x.Target).Sum(x=>Math.Max(0,x.PressSeconds.Length-1)),d-f,t>0?100d*h/t:null,d>0?100d*f/d:null,times.Length>0?times.Average():null,times.Length>0?(times[(times.Length-1)/2]+times[times.Length/2])/2:null);
    }
}
