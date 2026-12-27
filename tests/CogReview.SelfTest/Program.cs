using CogReview;
void Check(bool pass,string reason){if(!pass)throw new Exception(reason);}
var rules=new Rules();rules.Validate();
for(int seed=0;seed<100;seed++)
{
    var p=Generator.Create(seed);
    Check(p.Guided.Length==2&&p.Guided[0].Match&&!p.Guided[1].Match,"Guide");
    Check(p.Practice.Length==10&&p.Practice.Count(t=>t.Match)==4,"Practice");
    Check(p.Scored.Length==200&&p.Scored.Count(t=>t.Match)==80,"Count");
    Check(p.Scored.Take(100).All(t=>t.Lower.Nodes.Length==4&&Generator.DiagonalCount(t.Lower)<=1),"Simple initial items");
    Check(p.Scored.Skip(100).Take(50).All(t=>t.Lower.Nodes.Length==4&&Generator.DiagonalCount(t.Lower)>1),"Intermediate items");
    Check(p.Scored.Skip(150).All(t=>t.Lower.Nodes.Length==5),"Advanced final items");
    Check(p.Scored.Select(t=>t.Number).SequenceEqual(Enumerable.Range(1,200)),"Number");
    Check(p.Scored.Select(t=>t.Lower.Id).Distinct().Count()==200,"Unique lower figures");
    Check(p.Scored.Where(t=>t.Match).GroupBy(t=>t.MatchIndex).All(g=>g.Count()==20),"Position balance");
    foreach(var g in p.Scored.GroupBy(t=>t.Group))
    {
        Check(g.Count()==10&&g.Count(t=>t.Match)==4,"Group distribution");
        Check(g.All(t=>t.Upper.Select(x=>x.Id).SequenceEqual(g.First().Upper.Select(x=>x.Id))),"Stable upper");
        Check(g.First().Upper.Select(x=>x.Id).Distinct().Count()==4,"Distinct upper figures");
    }
    var rows=p.Scored.Select(t=>Response.Create(t,t.Match,4.86)).ToArray();
    var m=Scoring.Calculate(rows,rules);
    Check(m.Correct==200&&m.Grade=="A"&&m.SpeedInterpretable&&Math.Abs(m.WorkingMinutes-16.2)<1e-8,"Perfect");
    Check(m.SpeedComment.StartsWith("Slightly delayed"),"Speed comment");
    var sample=p.Scored.Select(t=>Response.Create(t,t.Number<=8?!t.Match:t.Match,4.86)).ToArray();
    m=Scoring.Calculate(sample,rules);
    Check(m.Correct==192&&m.Accuracy==96&&m.Grade=="A"&&m.SpeedInterpretable,"Reference example");
    var fast=p.Scored.Select(t=>Response.Create(t,t.Match,1.9)).ToArray();
    Check(Scoring.Calculate(fast,rules).SpeedComment.StartsWith("Very quick"),"Fast");
    var guesses=p.Scored.Select(t=>Response.Create(t,false,.8)).ToArray();
    Check(!Scoring.Calculate(guesses,rules).SpeedInterpretable,"Accuracy gate");
    var missing=p.Scored.Select(t=>Response.Create(t,t.Number==1?null:t.Match,t.Number==1?null:3d)).ToArray();
    Check(Scoring.Calculate(missing,rules).Omitted==1&&!Scoring.Calculate(missing,rules).SpeedInterpretable,"Omissions");
    Check(Scoring.Calculate(rows.Take(50).ToArray(),rules).Grade=="Incomplete","Partial");
}
{
    // Saved progress: responses survive a JSON round trip and the plan is rebuilt identically from the seed.
    var p=Generator.Create(777);
    var rows=p.Scored.Take(60).Select(t=>Response.Create(t,t.Match,1.5,t.Number==10?1:0)).ToList();
    var back=System.Text.Json.JsonSerializer.Deserialize<List<Response>>(System.Text.Json.JsonSerializer.Serialize(rows))!;
    Check(back.Count==60&&back.Zip(rows).All(x=>x.First.Number==x.Second.Number&&x.First.Outcome==x.Second.Outcome&&x.First.Seconds==x.Second.Seconds&&x.First.Restarts==x.Second.Restarts&&x.First.LowerId==x.Second.LowerId),"Saved Cognitrone responses round trip");
    var again=Generator.Create(777);
    Check(again.Scored.Length==p.Scored.Length&&again.Scored.Zip(p.Scored).All(x=>x.First.Number==x.Second.Number&&x.First.Lower.Id==x.Second.Lower.Id&&x.First.Match==x.Second.Match),"Cognitrone plan is rebuilt from the seed");
}
Console.WriteLine("PASS — 100 seeded plans; counts, stability, uniqueness, match balance, accuracy and speed rules.");
