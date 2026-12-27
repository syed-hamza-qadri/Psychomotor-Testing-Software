using DtReview;
static void Check(bool good,string message){if(!good)throw new Exception(message);}
for(int seed=0;seed<1000;seed++)
{
    var test=Plan.Test(seed);
    Check(test.Length==405,"405 trials");
    Check(test.Sum(t=>t.IntervalMs)==540000,"9 minutes");
    Check(test.Zip(test.Skip(1),(a,b)=>a.Target!=b.Target).All(x=>x),"No consecutive repeats");
    var byPhase=test.GroupBy(t=>t.Phase).ToArray();
    Check(byPhase.Select(g=>g.Key).SequenceEqual(new[]{"Normal","Stress","Recovery"}),"Phase order");
    Check(byPhase.Select(g=>g.Count()).SequenceEqual(new[]{135,135,135}),"Phase counts");
    Check(byPhase.Select(g=>g.Sum(t=>t.IntervalMs)).SequenceEqual(new[]{202500,135000,202500}),"Phase times");
    foreach(var phase in byPhase)
    {
        var groups=phase.GroupBy(t=>t.Target).Select(g=>g.Count()).ToArray();
        Check(groups.Length==9&&groups.All(n=>n==15),"Balanced controls");
    }
    foreach(int i in new[]{0,2,3,4})
    {
        var p=Plan.Practice(i,seed);
        Check(p.Length==new[]{10,8,8,18,18}[i],"Practice count");
        Check(p.All(t=>(i switch{0=>Plan.Colours,2=>Plan.Pedals,_=>Plan.All}).Contains(t.Target)),"Practice category");
        Check(p.All(t=>t.IntervalMs==(i==4?1000:1500)),"Practice interval");
        if(i is 3 or 4)Check(p.GroupBy(t=>t.Target).Count()==9&&p.GroupBy(t=>t.Target).All(g=>g.Count()==2),"Balanced mixed practice");
    }
}
try { Plan.Practice(1,42); throw new Exception("Audio-only drill must be disabled"); }
catch(ArgumentOutOfRangeException) {}
var exposures=new[]{
    new Exposure(new(1,"Normal","RED",0,2000),0),
    new Exposure(new(2,"Normal","BLUE",0,2000),2000),
    new Exposure(new(3,"Normal","WHITE",0,2000),4000),
    new Exposure(new(4,"Normal","GREEN",0,2000),6000),
    new Exposure(new(5,"Stress","AUDIOLOW",0,1000),8000),
    new Exposure(new(6,"Stress","PEDALLEFT",0,1000),9000)
};
var presses=new[]{new Press("RED",2100),new Press("BLUE",2200),new Press("BLUE",2250),new Press("YELLOW",4200),new Press("PEDALLEFT",9200)};
var m=Scoring.Evaluate(exposures,presses,10000);
Check(m.Overall.Correct==2&&m.Overall.Delayed==1&&m.Overall.Incorrect==1&&m.Overall.Missed==2&&m.Overall.ExtraPresses==1,"Classification fixture");
Check(m.Outcomes[0].ReactionMs==2100,"Delayed latency");
Check(m.Overall.MeanCorrectMs==200,"Mean latency");
Check(Math.Abs(m.Overall.AccuracyPercent!.Value-100.0/3)<1e-9,"Accuracy");
var boundary=Scoring.Evaluate(exposures,[new Press("GREEN",8100)],10000);
Check(boundary.Outcomes[3].Classification=="Missed"&&boundary.Outcomes[4].Classification=="Incorrect","No late association across phases");
var exact=Scoring.Evaluate(exposures,[new Press("RED",2000),new Press("BLUE",2001)],10000);
Check(exact.Outcomes[0].Classification=="Delayed"&&exact.Outcomes[1].Classification=="Correct","Boundary attribution");
var jitter=Scoring.Evaluate([exposures[0],new Exposure(exposures[1].Trial,2010)],[new Press("RED",2005)],4000);
Check(jitter.Outcomes[0].Classification=="Delayed","Matching cue after nominal deadline before render");
var empty=Scoring.Evaluate([],[],0);
Check(empty.Overall.Total==0&&empty.Overall.AccuracyPercent==null,"No invalid percentage for empty");
var full=new List<Exposure>();double at=0;
foreach(var trial in Plan.Test(42)){full.Add(new(trial,at));at+=trial.IntervalMs;}
var perfect=Scoring.Evaluate(full,full.Select(x=>new Press(x.Trial.Target,x.OnsetMs+250)).ToArray(),at);
Check(perfect.Overall.Correct==405&&perfect.Overall.AccuracyPercent==100&&perfect.Overall.MeanCorrectMs==250,"Perfect full run");
var missed=Scoring.Evaluate(full,[],at);
Check(missed.Overall.Missed==405&&missed.Overall.AccuracyPercent==0&&missed.Overall.MeanCorrectMs==null,"All missed");
var wrong=Scoring.Evaluate(full,full.Select(x=>new Press(Plan.All.First(n=>n!=x.Trial.Target&&(x.Trial.Number==1||n!=full[x.Trial.Number-2].Trial.Target)),x.OnsetMs+250)).ToArray(),at);
Check(wrong.Overall.Incorrect==405&&wrong.Overall.AccuracyPercent==0,"All incorrect");
foreach(var result in new[]{m,perfect,missed,wrong})
{
    var o=result.Overall;
    Check(o.Total==o.Correct+o.Delayed+o.Incorrect+o.Missed,"Mutually exclusive outcomes");
    Check(result.Phases.Sum(p=>p.Total)==o.Total,"Phase sum");
}
// Pause at trial 2, preserve trial 1 and discard trial 2's response.
var checkpointRows=new List<Exposure>{exposures[0],exposures[1]};
var checkpointPresses=new List<Press>{new("RED",250),new("BLUE",2250)};
int nextIndex=2;
double? pending=Interruption.Rewind(checkpointRows,checkpointPresses,ref nextIndex,null);
Check(pending==2000&&nextIndex==1&&checkpointRows.Count==1&&checkpointPresses.Count==1,"Pause keeps prior trial and removes interrupted trial");
pending=Interruption.Rewind(checkpointRows,checkpointPresses,ref nextIndex,pending);
Check(pending==2000&&nextIndex==1&&checkpointRows.Count==1,"Repeated pause before exposure does not remove another trial");
checkpointRows.Add(new(exposures[1].Trial,pending!.Value));
nextIndex++;
checkpointPresses.Add(new("BLUE",2250));
var resumed=Scoring.Evaluate(checkpointRows,checkpointPresses,4000);
Check(resumed.Overall.Correct==2&&resumed.Overall.MeanCorrectMs==250,"Resume preserves response latency and counts each trial once");
var firstRows=new List<Exposure>{exposures[0]};
var firstPresses=new List<Press>{new("RED",250)};
int firstIndex=1;
Check(Interruption.Rewind(firstRows,firstPresses,ref firstIndex,null)==0&&firstIndex==0&&firstRows.Count==0&&firstPresses.Count==0,"First trial restarts at zero");
{
    // Saved progress: exposures are stored as numbers and times, presses as records, and the schedule is rebuilt from the seed.
    var plan=Plan.Test(1357);
    var savedExposures=plan.Take(62).Select((t,i)=>new Exposure(t,i*1400.0)).ToList();
    var savedPresses=new List<Press>{new("RED",300),new("AUDIOLOW",1800.5)};
    var numbers=savedExposures.Select(x=>x.Trial.Number).ToArray();var onsets=savedExposures.Select(x=>x.OnsetMs).ToArray();
    var pressBack=System.Text.Json.JsonSerializer.Deserialize<Press[]>(System.Text.Json.JsonSerializer.Serialize(savedPresses.ToArray()))!;
    Check(pressBack.Length==2&&pressBack[1]==savedPresses[1],"Saved presses round trip");
    var again=Plan.Test(1357);
    Check(again.Length==plan.Length&&again.Zip(plan).All(x=>x.First==x.Second),"DT schedule is rebuilt from the seed");
    var restored=numbers.Select((n,i)=>new Exposure(again[n-1],onsets[i])).ToList();var restoredPresses=pressBack.ToList();int restoredIndex=restored.Count;
    double due=Interruption.Rewind(restored,restoredPresses,ref restoredIndex,null)!.Value;
    Check(restored.Count==61&&restoredIndex==61&&due==61*1400.0&&again[restoredIndex].Number==62,"Resume repeats the last saved stimulus");
}
Console.WriteLine("PASS — 1000 schedules, phase timing, practice separation, boundaries, delayed/incorrect/missed, perfect and zero-score runs.");
