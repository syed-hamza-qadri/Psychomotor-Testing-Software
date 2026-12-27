using PsychomotorTesting.Core.Scoring;
void Check(bool pass,string reason){if(!pass)throw new Exception(reason);}
bool Near(double? a,double b,double tolerance=1e-9)=>a.HasValue&&Math.Abs(a.Value-b)<=tolerance;

Check(Near(NormalDistribution.InverseCdf(0.5),0),"z(0.5)");
Check(Near(NormalDistribution.InverseCdf(0.975),1.959963984540054,1e-12),"z(0.975)");
Check(Near(NormalDistribution.InverseCdf(0.025),-1.959963984540054,1e-12),"z(0.025)");
Check(Near(NormalDistribution.InverseCdf(0.999999),4.753424308817089,1e-9),"z tail");
foreach(var bad in new[]{0d,1d,-0.1,1.1,double.NaN})
{
    bool threw=false;try{NormalDistribution.InverseCdf(bad);}catch(ArgumentOutOfRangeException){threw=true;}
    Check(threw,"z rejects "+bad);
}

// Signal: (hits + 0.5) / 41 and (false alarm intervals + 0.5) / 201. Specification example: 36 hits, 4 false alarms = 3.23.
var example=SignalScoring.DPrime(36,40,4,200);
Check(example is not null&&Math.Round(example.Value,2)==3.23,"d prime example 3.23, got "+example);
Check(Near(SignalScoring.DPrime(20,40,100,200),0,1e-12),"d prime chance");
Check(SignalScoring.DPrime(40,40,0,200)>SignalScoring.DPrime(39,40,0,200),"d prime rises with hits");
Check(SignalScoring.DPrime(41,40,0,200) is null&&SignalScoring.DPrime(5,0,0,200) is null&&SignalScoring.DPrime(5,40,-1,200) is null&&SignalScoring.DPrime(5,40,201,200) is null,"d prime rejects impossible counts");
Check(Near(SignalScoring.DPrime(37,40,2,440),3.901965651222824,1e-9),"a legacy 20 minute record keeps its own denominator");

// Two Hand: adjusted T = T + (90 - T) x E / 100. Example 14.13 s and 72.06 % gives 68.80 s.
var adjusted=TwoHandScoring.Adjust(new(1,14.13,72.06,false),90);
Check(Math.Round(adjusted.Seconds,2)==68.80&&adjusted.ErrorPercent==72.06,"adjusted T example 68.80");
var timeout=TwoHandScoring.Adjust(new(1,90,40,true),90);
Check(timeout.Seconds==90&&timeout.ErrorPercent==100,"timeout gives T = cap and E = 100");
var cap300=TwoHandScoring.Adjust(new(1,100,50,false),300);
Check(Near(cap300.Seconds,200),"the cap is a parameter");
var runs=Enumerable.Range(1,10).Select(i=>new TwoHandRun(i,30+i,4+i*0.1,false)).ToList();
var result=TwoHandScoring.Evaluate(runs,90);
Check(result is not null&&result.Timeouts==0&&result.Runs.Count==10,"ten runs evaluated");
var first=TwoHandScoring.Adjust(runs[0],90);var last=TwoHandScoring.Adjust(runs[9],90);
Check(Near(result!.TrainabilityTimePercent,100*(first.Seconds-last.Seconds)/first.Seconds)&&Near(result.TrainabilityErrorPoints,first.ErrorPercent-last.ErrorPercent),"trainability");
var withTimeout=TwoHandScoring.Evaluate(runs.Select(r=>r.Run==5?r with{Seconds=90,TimedOut=true}:r).ToList(),90);
Check(withTimeout is not null&&withTimeout.Timeouts==1,"a timed out run is included");
Check(TwoHandScoring.Evaluate(runs.Take(9).ToList(),90) is null,"nine runs give no result");
Check(TwoHandScoring.Evaluate(runs.Select(r=>r.Run==10?r with{Run=9}:r).ToList(),90) is null,"repeated run number gives no result");
Check(TwoHandScoring.Evaluate(runs.Select(r=>r.Run==4?r with{Seconds=double.NaN}:r).ToList(),90) is null,"NaN gives no result");
Check(TwoHandScoring.Evaluate(runs.Select(r=>r.Run==4?r with{ErrorPercent=0}:r).ToList(),90) is not null,"a run without errors is accepted");

// ZBA
Check(ZbaScoring.Median([3,1,2])==2&&ZbaScoring.Median([1,2,3,4])==2.5&&ZbaScoring.Median([])is null,"median");
Check(Near(ZbaScoring.ComponentScore(80,24,48),40)&&ZbaScoring.ComponentScore(80,0,48)==0&&ZbaScoring.ComponentScore(null,10,48)==0,"valid count penalty and no response");
Check(Near(ZbaScoring.ComponentScore(80,24,ZbaScoring.DirectionTrials),80),"direction uses its own number of trials");

// Cognitrone
Check(CogScoring.Accuracy(70,110)==90&&CogScoring.Accuracy(81,0) is null,"COG accuracy");
Check(CogScoring.SpeedRemark(1.9,200,0,0,70,110).Remark=="Very quick"&&CogScoring.SpeedRemark(2.5,200,0,0,70,110).Remark=="Good"
    &&CogScoring.SpeedRemark(3.5,200,0,0,70,110).Remark=="Normal"&&CogScoring.SpeedRemark(4.5,200,0,0,70,110).Remark=="Slightly delayed"
    &&CogScoring.SpeedRemark(5.5,200,0,0,70,110).Remark=="Delayed"&&CogScoring.SpeedRemark(6.1,200,0,0,70,110).Remark=="Significantly delayed"
    &&CogScoring.SpeedRemark(2,200,0,0,70,110).Remark=="Very quick"&&CogScoring.SpeedRemark(3,200,0,0,70,110).Remark=="Good","speed remark bands");
Check(CogScoring.SpeedRemark(2,199,0,0,70,110).Remark is null&&CogScoring.SpeedRemark(2,200,1,0,70,110).Remark is null
    &&CogScoring.SpeedRemark(2,200,0,1,70,110).Remark is null&&CogScoring.SpeedRemark(2,200,0,0,67,110).Remark is null
    &&CogScoring.SpeedRemark(2,200,0,0,70,101).Remark is null&&CogScoring.SpeedRemark(2,200,0,0,68,102).Remark=="Very quick","speed remark is withheld with a reason");

// DT
Check(DtScoring.PhaseAccuracy(126,135)==100.0*126/135&&DtScoring.PhaseAccuracy(10,100) is null,"DT phase accuracy");

// Normalisation anchors. P = 50 gives 76.00.
Check(Near(Normalisation.ToScore(50),76)&&Normalisation.ToScore(0)==0&&Normalisation.ToScore(20)==60&&Normalisation.ToScore(35)==70
    &&Normalisation.ToScore(60)==80&&Normalisation.ToScore(75)==85&&Normalisation.ToScore(90)==90&&Normalisation.ToScore(100)==100,"anchors");
Check(Normalisation.ToScore(-5)==0&&Normalisation.ToScore(120)==100&&Near(Normalisation.ToScore(10),30),"clamp and interpolation");
double previous=-1;for(double p=0;p<=100;p+=0.5){double s=Normalisation.ToScore(p);Check(s>=previous,"monotonic");previous=s;}

// Grade bands and their edges, rounded to 2 decimals half up before the lookup
foreach(var (score,grade) in new[]{(100d,"A+"),(90d,"A+"),(89.995,"A+"),(89.994,"A"),(85d,"A"),(84.995,"A"),(84.994,"B+"),(80d,"B+"),(79.995,"B+"),(79.994,"B"),(70d,"B"),(69.995,"B"),(69.994,"C+"),(60d,"C+"),(59.995,"C+"),(59.994,"C"),(0d,"C")})
    Check(Grades.Lookup(score).Grade==grade,$"grade of {score} is {grade}, got {Grades.Lookup(score).Grade}");
Check(Grades.Lookup(77).Performance=="Average"&&Grades.Lookup(95).Performance=="Excellent"&&Grades.Lookup(10).Performance=="Poor","performance text");
Check(Grades.Round2(77.005)==77.01&&Grades.Round2(77.004)==77.00,"round half up");

// Overall: (80 + 75 + 85 + 65 + 80) / 5 = 77.00, B, Average. No partial overall.
var overall=AssessmentScoring.Overall([80,75,85,65,80]);
Check(overall is not null&&Grades.Round2(overall.Score)==77.00&&overall.Grade=="B"&&overall.Performance=="Average","overall example 77.00 B");
Check(AssessmentScoring.Overall([80,75,85,65,null]) is null&&AssessmentScoring.Overall([80,75,85,65]) is null&&AssessmentScoring.Overall([80,75,85,65,101]) is null,"no partial overall score");

// Reference profile and scoring through reference data
var profile=new ReferenceProfile("set 1","norm group 1","Operators","Hardware console",ScoringSpec.TestForm,ScoringSpec.Version,true,"Approver");
IReadOnlyDictionary<ScoreMetric,IReadOnlyList<double>> Lists(int count)=>Enum.GetValues<ScoreMetric>().ToDictionary(m=>m,m=>(IReadOnlyList<double>)Enumerable.Range(1,count).Select(i=>(double)i).ToList());
Check(ReferenceData.Create(profile,Lists(40),"Hardware console",ScoringSpec.TestForm,out _) is not null,"approved matching profile accepted");
Check(ReferenceData.Create(profile with{Approved=false},Lists(40),"Hardware console",ScoringSpec.TestForm,out var why1) is null&&why1.Contains("approved"),"unapproved profile refused");
Check(ReferenceData.Create(profile with{ScoringVersion="EL-PILOT-1.0"},Lists(40),"Hardware console",ScoringSpec.TestForm,out var why2) is null&&why2.Contains("EL-PILOT-1.0"),"old scoring version refused");
Check(ReferenceData.Create(profile,Lists(40),"Keyboard",ScoringSpec.TestForm,out var why3) is null&&why3.Contains("input mode"),"other input mode refused");
Check(ReferenceData.Create(profile,Lists(40),"Hardware console","Other form",out var why4) is null&&why4.Contains("test form"),"other test form refused");
Check(ReferenceData.Create(profile,Lists(29),"Hardware console",ScoringSpec.TestForm,out _) is null,"too few results refused");
Check(ReferenceData.Create(profile with{ApprovedBy=""},Lists(40),"Hardware console",ScoringSpec.TestForm,out _) is null,"approver required");
var reference=ReferenceData.Create(profile,Lists(100),"Hardware console",ScoringSpec.TestForm,out _)!;
Check(Near(reference.Percentile(ScoreMetric.CogAccuracy,50,false),49.5)&&Near(reference.Percentile(ScoreMetric.ZbaMdt,50,true),50.5),"midrank percentile with a tie counting half");
Check(Near(reference.Percentile(ScoreMetric.CogAccuracy,200,false),100)&&Near(reference.Percentile(ScoreMetric.CogAccuracy,-5,false),0),"best and worst");
var scored=AssessmentScoring.Score(reference,new(new(95,60,70),3.0,new(30,4),new(0.7,40,36,10),92));
Check(scored.Overall is not null&&scored.Modules.All(x=>x is not null)&&scored.Modules[0]!.Components.Count==3&&scored.Modules[2]!.Components.Count==2&&scored.Modules[3]!.Components.Count==2,"all modules scored with components");
var noZba=AssessmentScoring.Score(reference,new(new(95,60,70),3.0,new(30,4),null,92));
Check(noZba.Overall is null&&noZba.Modules[3] is null&&noZba.Modules[0] is not null,"a missing module gives no overall, other modules are kept");
var noAnswers=AssessmentScoring.Score(reference,new(new(95,60,70),3.0,new(30,4),new(null,0,null,0),92));
Check(noAnswers.Modules[3]!.Score==0&&noAnswers.Overall is not null,"ZBA without any valid response scores 0");

// Joystick indicators of the pre check: a released joystick inside the deadzone is Center
Check(PsychomotorTesting.Core.JoystickState.Horizontal(2048)=="Center"&&PsychomotorTesting.Core.JoystickState.Horizontal(2048+120)=="Center"&&PsychomotorTesting.Core.JoystickState.Horizontal(2048-120)=="Center","deadzone is Center");
Check(PsychomotorTesting.Core.JoystickState.Horizontal(2048+140)=="Moving Right"&&PsychomotorTesting.Core.JoystickState.Horizontal(0)=="Moving Left"&&PsychomotorTesting.Core.JoystickState.Horizontal(4095)=="Moving Right","horizontal direction");
Check(PsychomotorTesting.Core.JoystickState.Vertical(2048-140)=="Moving Up"&&PsychomotorTesting.Core.JoystickState.Vertical(4095)=="Moving Down"&&PsychomotorTesting.Core.JoystickState.Vertical(2000)=="Center","vertical direction");
Console.WriteLine("Scoring self test passed.");
