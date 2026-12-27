using SignalReview;
void Check(bool pass,string reason){if(!pass)throw new Exception(reason);}
for(int seed=0;seed<40;seed++)
foreach(bool practice in new[]{false,true})
{
    var p=Plan.Create(seed,practice);
    Check(p.Length==(practice?15:240)&&p.Count(t=>t.Target)==(practice?3:40),"Counts");
    if(!practice)
    {
        Check(p.Length*Plan.Cycle==600,"10 minute test");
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
