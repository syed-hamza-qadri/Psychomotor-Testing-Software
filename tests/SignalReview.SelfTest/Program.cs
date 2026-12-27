using SignalReview;
void Check(bool pass,string reason){if(!pass)throw new Exception(reason);}
for(int seed=0;seed<40;seed++)
foreach(bool practice in new[]{false,true})
{
    var p=Plan.Create(seed,practice);
    Check(p.Length==(practice?15:240)&&p.Count(t=>t.Target)==(practice?3:40),"Counts");
    if(!practice)
    {
        var targetIndices=p.Select((t,i)=>(t,i)).Where(x=>x.t.Target).Select(x=>x.i).ToArray();
        var gaps=targetIndices.Zip(targetIndices.Skip(1),(a,b)=>b-a).ToArray();
        Check(p.Length*Plan.Cycle==600&&gaps.All(x=>x>=3),"10 minute test, targets at least 3 intervals apart");
        Check(Enumerable.Range(0,4).All(q=>targetIndices.Count(i=>i/60==q)==10)&&targetIndices[0]==1&&targetIndices[^1]<=234,"10 targets in each quarter, early first target, none in the last 5 intervals");
        Check(p.Length-p.Count(t=>t.Target)==200,"200 non targets");
    }
    Frame? previous=null;
    foreach(var t in p)
    {
        Check(t.Frames.Length==5,"Frame count");
        for(int i=0;i<5;i++)
        {
            var f=t.Frames[i];
            Check(f.Dots.Length==Plan.DotCount&&f.Dots.Distinct().Count()==Plan.DotCount,"Constant distinct dots");
            Check((f.Target!=null)==(t.Target&&i<2),"Target timing");
            Check(Plan.Valid(f.Dots.ToHashSet(),f.Target),"Unintended square");
            if(previous!=null)Check(previous.Dots.Intersect(f.Dots).Count()==Plan.DotCount-1,"Only one dot replaced per update");
            previous=f;
        }
    }
    Check(!Enumerable.Range(0,p.Length-2).Any(i=>p[i].Target&&p[i+1].Target&&p[i+2].Target),"Max target streak");
    var m=Scoring.Calculate(p.Select(t=>new Result(t.Number,t.Target,t.Target?new[]{.45}:Array.Empty<double>(),0)).ToArray());
    Check(m.Hits==(practice?3:40)&&m.Misses==0&&m.FalseAlarmPresses==0&&m.HitRate==100,"Scoring");
}
{
    // Saved progress: results survive a JSON round trip and the schedule is rebuilt identically from the seed.
    var plan=Plan.Create(4321,false);
    var rows=plan.Take(37).Select(t=>new Result(t.Number,t.Target,t.Target?new[]{.45,1.1}:Array.Empty<double>(),t.Number%7==0?1:0)).ToList();
    var back=System.Text.Json.JsonSerializer.Deserialize<List<Result>>(System.Text.Json.JsonSerializer.Serialize(rows))!;
    Check(back.Count==37&&back.Zip(rows).All(x=>x.First.Number==x.Second.Number&&x.First.Target==x.Second.Target&&x.First.Restarts==x.Second.Restarts&&x.First.PressSeconds.SequenceEqual(x.Second.PressSeconds)),"Saved Signal results round trip");
    var again=Plan.Create(4321,false);
    Check(again.Length==Plan.Intervals&&again.Zip(plan).All(x=>x.First.Target==x.Second.Target&&x.First.Frames.Length==x.Second.Frames.Length),"Signal schedule is rebuilt from the seed");
}
Console.WriteLine("PASS — counts, exact square validity, continuously persistent background, target windows and basic scoring.");
