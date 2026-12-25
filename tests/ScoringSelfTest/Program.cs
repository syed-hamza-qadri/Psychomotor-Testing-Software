using PsychomotorTesting.Core.Scoring;
void Check(bool pass,string reason){if(!pass)throw new Exception(reason);}
bool Near(double? a,double b,double tolerance=1e-9)=>a.HasValue&&Math.Abs(a.Value-b)<=tolerance;

// z scores (reference values from an independent library)
Check(Near(NormalDistribution.InverseCdf(0.5),0),"z(0.5)");
Check(Near(NormalDistribution.InverseCdf(0.975),1.959963984540054,1e-12),"z(0.975)");
Check(Near(NormalDistribution.InverseCdf(0.025),-1.959963984540054,1e-12),"z(0.025)");
Check(Near(NormalDistribution.InverseCdf(0.999999),4.753424308817089,1e-9),"z tail");
foreach(var bad in new[]{0d,1d,-0.1,1.1,double.NaN})
{
    bool threw=false;try{NormalDistribution.InverseCdf(bad);}catch(ArgumentOutOfRangeException){threw=true;}
    Check(threw,"z rejects "+bad);
}

// d prime with the log linear correction: (hits + 0.5) / 41 and (false alarm intervals + 0.5) / 441
Check(Near(SignalScoring.DPrime(37,40,2,440),3.901965651222824,1e-9),"d prime 37 of 40, 2 false alarms");
Check(Near(SignalScoring.DPrime(40,40,0,440),5.303672246213548,1e-9),"d prime perfect");
Check(Near(SignalScoring.DPrime(20,40,220,440),0,1e-12),"d prime chance");
Check(Near(SignalScoring.DPrime(0,40,440,440),-5.303672246213559,1e-9),"d prime worst");
Check(SignalScoring.DPrime(41,40,0,440) is null&&SignalScoring.DPrime(5,0,0,440) is null&&SignalScoring.DPrime(5,40,-1,440) is null&&SignalScoring.DPrime(5,40,441,440) is null,"d prime rejects impossible counts");

// Two Hand means: all ten runs, once each, comparable
var runs=Enumerable.Range(1,10).Select(i=>new TwoHandRunMeasure(i,true,30+i,4+i*0.1)).ToList();
var means=TwoHandScoring.Means(runs);
Check(means is not null&&Near(means.MeanDurationSeconds,35.5)&&Near(means.MeanErrorPercent,4.55),"Two Hand means");
Check(TwoHandScoring.Means(runs.Take(9).ToList()) is null,"nine runs give no result");
Check(TwoHandScoring.Means(runs.Select(r=>r.Run==3?r with{Comparable=false}:r).ToList()) is null,"a run that is not comparable gives no result");
Check(TwoHandScoring.Means(runs.Select(r=>r.Run==10?r with{Run=9}:r).ToList()) is null,"repeated run number gives no result");
Check(TwoHandScoring.Means(runs.Select(r=>r.Run==4?r with{DurationSeconds=double.NaN}:r).ToList()) is null,"NaN gives no result");

// Overall index: the fictional example of the client document
var example=OverallScoring.Combine(new double?[]{80,75,85,65,80});
Check(example is not null&&example.Index==77.00&&example.Grade=="B"&&example.Performance=="Average","example 77.00 percent, grade B, Average");
// Grade bands and their edges
foreach(var (index,grade,performance) in new[]{(100d,"A+","Excellent"),(90d,"A+","Excellent"),(89.99,"A","Very Good"),(85d,"A","Very Good"),(84.99,"B+","Good"),
    (80d,"B+","Good"),(79.99,"B","Average"),(70d,"B","Average"),(69.99,"C+","Below Average"),(60d,"C+","Below Average"),(59.99,"C","Poor"),(0d,"C","Poor")})
{
    var r=OverallScoring.Lookup(index);Check(r.Grade==grade&&r.Performance==performance,"grade "+index);
}
// Rounding once to two decimals before the grade is looked up
var edge=OverallScoring.Combine(new double?[]{89.99,90,90,90,90});
Check(edge is not null&&edge.Grade=="A+"&&edge.Index==90.00,"89.998 rounds to 90.00 and is A+");
// No partial grade
Check(OverallScoring.Combine(new double?[]{80,75,null,65,80}) is null,"missing module");
Check(OverallScoring.Combine(new double?[]{80,75,85,65}) is null,"four modules");
Check(OverallScoring.Combine(new double?[]{80,75,85,65,101}) is null&&OverallScoring.Combine(new double?[]{80,75,85,65,-1}) is null,"score out of range");
Check(OverallScoring.Combine(new double?[]{80,75,85,65,double.NaN}) is null,"NaN score");

// Reference midrank: percentage worse plus half of the ties
Dictionary<ScoreMetric,IReadOnlyList<double>> Make(Func<ScoreMetric,IReadOnlyList<double>> values)=>Enum.GetValues<ScoreMetric>().ToDictionary(m=>m,values);
var ten=Enumerable.Range(1,ReferenceData.MinimumResults).Select(i=>(double)i).ToList();   // 1 to 30
var data=ReferenceData.Create("test",Make(_=>ten),out var problem);
Check(data is not null&&problem=="","reference accepted");
// value 10, higher is better: 20 results are lower. 9 worse, 1 tie => (9+0.5)/30
Check(Near(data!.Midrank(ScoreMetric.DtAccuracy,10,false),100*9.5/30),"midrank higher is better");
// lower is better: 20 results are higher
Check(Near(data.Midrank(ScoreMetric.TwoHandDuration,10,true),100*20.5/30),"midrank lower is better");
Check(Near(data.Midrank(ScoreMetric.CogAccuracy,100,false),100)&&Near(data.Midrank(ScoreMetric.CogAccuracy,0,false),0),"midrank edges");
Check(Near(data.Midrank(ScoreMetric.CogAccuracy,0,true),100*30.0/30),"lowest value is best when lower is better");
// ties only: all results equal the value => 50
var same=ReferenceData.Create("same",Make(_=>Enumerable.Repeat(5d,ReferenceData.MinimumResults).ToList()),out _);
Check(same is not null&&Near(same.Midrank(ScoreMetric.ZbaMdt,5,true),50),"all ties give 50");
// Reference data that is too small or invalid is refused
Check(ReferenceData.Create("small",Make(_=>ten.Take(ReferenceData.MinimumResults-1).ToList()),out var small)is null&&small!="","too few results");
Check(ReferenceData.Create("nan",Make(m=>m==ScoreMetric.ZbaMdd?ten.Select(x=>x==3?double.NaN:x).ToList():ten),out var nan)is null&&nan.Contains("ZbaMdd"),"NaN in reference");
var partial=Make(_=>ten);partial.Remove(ScoreMetric.SignalDPrime);
Check(ReferenceData.Create("partial",partial,out var missing)is null&&missing.Contains("SignalDPrime"),"missing metric");

// Module scores: Two Hand and Time and Movement are the average of their two measures
var scores=NormalisedScoring.ModuleScores(data,new ModuleMeasures(10,10,10,20,10,20,10));
Check(Near(scores[0],100*9.5/30)&&Near(scores[1],100*9.5/30),"DT and Signal scores");
Check(Near(scores[2],(100*20.5/30+100*10.5/30)/2),"Two Hand score is the average of duration and error");
Check(Near(scores[3],(100*20.5/30+100*10.5/30)/2),"ZBA score is the average of MDT and MDD");
Check(Near(scores[4],100*9.5/30),"COG score");
var withGap=NormalisedScoring.ModuleScores(data,new ModuleMeasures(10,null,10,10,10,10,10));
Check(withGap[1] is null&&OverallScoring.Combine(withGap) is null,"a missing measure gives no combined score");
var oneOfTwo=NormalisedScoring.ModuleScores(data,new ModuleMeasures(10,10,10,null,10,10,10));
Check(oneOfTwo[2] is null,"Two Hand needs both measures");
Console.WriteLine("Scoring self test passed.");
