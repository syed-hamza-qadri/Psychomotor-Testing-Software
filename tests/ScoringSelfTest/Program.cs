using PsychomotorTesting.Core.Scoring;
void Check(bool pass,string reason){if(!pass)throw new Exception(reason);}
bool Near(double? a,double b,double tolerance=1e-9)=>a.HasValue&&Math.Abs(a.Value-b)<=tolerance;
Check(ScoringSpec.Version=="EL-PILOT-3.0","scoring version");

// DT: 100 x on time correct / 135. Example 120 of 135 = 88.89, grade A.
Check(Near(DtScoring.PhaseScore(120,135),88.8888888888889,1e-9)&&Grades.Round2(DtScoring.PhaseScore(120,135)!.Value)==88.89&&Grades.Lookup(DtScoring.PhaseScore(120,135)!.Value).Grade=="A","DT 88.89 A");
Check(DtScoring.PhaseScore(135,135)==100&&DtScoring.PhaseScore(0,135)==0&&DtScoring.PhaseScore(136,135) is null&&DtScoring.PhaseScore(10,100) is null,"DT bounds");

// Signal: clamp(100 x (H/40 - F/200), 0, 100). Example 36 hits and 4 false alarm intervals = 88, grade A.
Check(Near(SignalScoring.Score(36,4),88)&&Grades.Lookup(88).Grade=="A","Signal 88 A");
Check(SignalScoring.Score(40,0)==100&&SignalScoring.Score(0,0)==0&&SignalScoring.Score(5,200)==0&&SignalScoring.Score(41,0) is null&&SignalScoring.Score(5,201) is null&&SignalScoring.Score(-1,0) is null,"Signal bounds");

// Two Hand: D anchors, A = clamp(100 - 2E), run score = sqrt(D x A), mean of ten runs.
foreach(var (t,d) in new[]{(10d,100d),(20,100),(25,95),(30,90),(37.5,85),(45,80),(52.5,75),(60,70),(75,65),(90,60),(135,30),(180,0)})
    Check(Near(TwoHandScoring.Duration(t),d),"duration score at "+t);
Check(Near(TwoHandScoring.Accuracy(10),80)&&TwoHandScoring.Accuracy(0)==100&&TwoHandScoring.Accuracy(60)==0,"accuracy score");
var one=TwoHandScoring.ScoreRun(new(1,30,10,false));
Check(Near(one.Duration,90)&&Near(one.Accuracy,80)&&Near(one.Score,Math.Sqrt(90*80))&&Grades.Round2(one.Score)==84.85,"run score 84.85");
var timeout=TwoHandScoring.ScoreRun(new(1,180,40,true));
Check(timeout.Duration==0&&timeout.Accuracy==0&&timeout.Score==0,"timeout gives zero");
var runs=Enumerable.Range(1,10).Select(i=>new TwoHandRun(i,30,10,false,2)).ToList();
var result=TwoHandScoring.Evaluate(runs);
Check(result is not null&&Grades.Round2(result.Score)==84.85&&Near(result.MeanDuration,90)&&Near(result.MeanAccuracy,80)&&result.Timeouts==0,"ten identical runs 84.85");
var varied=Enumerable.Range(1,10).Select(i=>new TwoHandRun(i,50-i*2,12-i*0.5,false,5-i/3)).ToList();
var v=TwoHandScoring.Evaluate(varied)!;
Check(Near(v.Trainability.DurationPercent,100*(48.0-30)/48)&&Near(v.Trainability.ErrorPoints,(12-0.5)-(12-5.0))&&v.Trainability.FirstCompleted&&v.Trainability.LastCompleted,"trainability");
var withTimeout=TwoHandScoring.Evaluate(runs.Select(r=>r.Run==10?r with{Seconds=180,TimedOut=true}:r).ToList())!;
Check(withTimeout.Timeouts==1&&Near(withTimeout.Score,0.9*Math.Sqrt(90*80))&&withTimeout.Trainability.DurationPercent is null&&!withTimeout.Trainability.LastCompleted,"timeout run: zero score, no duration claim");
Check(TwoHandScoring.Evaluate(runs.Take(9).ToList()) is null&&TwoHandScoring.Evaluate(runs.Select(r=>r.Run==10?r with{Run=9}:r).ToList()) is null&&TwoHandScoring.Evaluate(runs.Select(r=>r.Run==4?r with{Seconds=double.NaN}:r).ToList()) is null,"incomplete or invalid runs give no result");

// ZBA
Check(ZbaScoring.Median([3,1,2])==2&&ZbaScoring.Median([1,2,3,4])==2.5&&ZbaScoring.Median([])is null,"median");
Check(Near(ZbaScoring.TimeScore(5,4),75)&&ZbaScoring.TimeScore(9,4)==0&&ZbaScoring.TimeScore(4,4)==100&&ZbaScoring.TimeScore(4,0) is null,"time score, true hidden 4 s estimate 5 s = 75");
Check(Near(ZbaScoring.DirectionScore(50,1000),80)&&ZbaScoring.DirectionScore(-500,1000)==0&&ZbaScoring.DirectionScore(0,1000)==100&&ZbaScoring.DirectionScore(0,0) is null,"direction score, 5 % of L = 80");
ZbaTrial[] Full(Func<bool,ZbaTrial> make)=>Enumerable.Range(0,48).Select(i=>make(i<24)).ToArray();
var perfect=ZbaScoring.Evaluate(Full(only=>new(only,4,1000,4,0)))!;
Check(perfect.Final==100&&perfect.T1==100&&perfect.T2==100&&perfect.D2==100&&perfect.Phase2==100,"perfect ZBA");
var sparse=ZbaScoring.Evaluate(Enumerable.Range(0,48).Select(i=>i<24?new ZbaTrial(true,4,1000,null,null):new ZbaTrial(false,4,1000,i==24?4:null,i==24?0:null)).ToArray())!;
Check(Near(sparse.T2,100.0/24)&&Near(sparse.D2,100.0/24)&&Grades.Round2(sparse.D2)==4.17&&sparse.T1==0&&Near(sparse.Final,(0+100.0/24+2*100.0/24)/4),"one perfect and 23 omissions = 4.17");
var noPosition=ZbaScoring.Evaluate(Full(only=>new(only,4,1000,5,only?null:null)))!;
Check(Near(noPosition.T2,75)&&noPosition.D2==0&&Near(noPosition.Phase2,37.5)&&noPosition.PositionMissing==24,"position timeout keeps the time score");
Check(ZbaScoring.Evaluate(Full(only=>new(only,0,1000,4,0))) is null&&ZbaScoring.Evaluate(Full(only=>new(only,4,only?1000:0,4,0))) is null&&ZbaScoring.Evaluate(Full(only=>new(only,4,1000,4,0)).Take(47).ToArray()) is null,"invalid geometry or wrong count gives no result");
var mixed=ZbaScoring.Evaluate(Full(only=>new(only,4,1000,only?3:6,only?null:100)))!;
Check(mixed.Early==24&&mixed.Late==24&&Near(mixed.TimeBias,0.5)&&Near(mixed.MedianTimeError,1.5)&&Near(mixed.MedianPositionError,100),"raw ZBA metrics");

// Cognitrone: 50 x (M/80 + R/120)
Check(Near(CogScoring.Score(76,116),95.83333333333333,1e-9)&&Grades.Round2(CogScoring.Score(76,116)!.Value)==95.83&&Near(CogScoring.Score(0,120),50)&&CogScoring.Score(81,0) is null,"COG 95.83 and always non match 50");
Check(CogScoring.Accuracy(70,110)==90&&CogScoring.Accuracy(81,0) is null,"COG accuracy");
Check(CogScoring.SpeedRemark(1.9,200,0,0,70,110).Remark=="Very quick"&&CogScoring.SpeedRemark(2.5,200,0,0,70,110).Remark=="Good"
    &&CogScoring.SpeedRemark(3.5,200,0,0,70,110).Remark=="Normal"&&CogScoring.SpeedRemark(4.5,200,0,0,70,110).Remark=="Slightly delayed"
    &&CogScoring.SpeedRemark(5.5,200,0,0,70,110).Remark=="Delayed"&&CogScoring.SpeedRemark(6.1,200,0,0,70,110).Remark=="Significantly delayed"
    &&CogScoring.SpeedRemark(2,200,0,0,70,110).Remark=="Very quick"&&CogScoring.SpeedRemark(3,200,0,0,70,110).Remark=="Good","speed remark bands");
Check(CogScoring.SpeedRemark(2,199,0,0,70,110).Remark is null&&CogScoring.SpeedRemark(2,200,1,0,70,110).Remark is null
    &&CogScoring.SpeedRemark(2,200,0,1,70,110).Remark is null&&CogScoring.SpeedRemark(2,200,0,0,67,110).Remark is null
    &&CogScoring.SpeedRemark(2,200,0,0,70,101).Remark is null&&CogScoring.SpeedRemark(2,200,0,0,68,102).Remark=="Very quick","speed remark is withheld with a reason");

// Grade bands and their edges, rounded to 2 decimals half up before the lookup
foreach(var (score,grade) in new[]{(100d,"A+"),(90d,"A+"),(89.995,"A+"),(89.994,"A"),(85d,"A"),(84.995,"A"),(84.994,"B+"),(80d,"B+"),(79.995,"B+"),(79.994,"B"),(70d,"B"),(69.995,"B"),(69.994,"C+"),(60d,"C+"),(59.995,"C+"),(59.994,"C"),(0d,"C")})
    Check(Grades.Lookup(score).Grade==grade,$"grade of {score} is {grade}, got {Grades.Lookup(score).Grade}");
Check(Grades.Lookup(77).Performance=="Average"&&Grades.Lookup(95).Performance=="Excellent"&&Grades.Lookup(10).Performance=="Poor","performance text");
Check(Grades.Round2(77.005)==77.01&&Grades.Round2(77.004)==77.00,"round half up");

// Overall: (80 + 75 + 85 + 65 + 80) / 5 = 77.00, B, Average. No partial overall.
var overall=AssessmentScoring.Overall([80,75,85,65,80]);
Check(overall is not null&&Grades.Round2(overall.Score)==77.00&&overall.Grade=="B"&&overall.Performance=="Average","overall example 77.00 B");
Check(AssessmentScoring.Overall([80,75,85,65,null]) is null&&AssessmentScoring.Overall([80,75,85,65]) is null&&AssessmentScoring.Overall([80,75,85,65,101]) is null,"no partial overall score");

// All five modules together
var hands=TwoHandScoring.Evaluate(runs)!;
var zba=ZbaScoring.Evaluate(Full(only=>new(only,4,1000,5,only?null:50)))!;
var scored=AssessmentScoring.Score(new(new(88,80,90),88,hands,zba,CogScoring.Score(76,116)));
Check(scored.Overall is not null&&scored.Modules.All(x=>x is not null)&&scored.Modules[0]!.Components.Count==3&&scored.Modules[2]!.Components.Count==2&&scored.Modules[3]!.Components.Count==4,"all modules scored with components");
var missing=AssessmentScoring.Score(new(new(88,80,90),88,hands,null,CogScoring.Score(76,116)));
Check(missing.Overall is null&&missing.Modules[3] is null&&missing.Modules[0] is not null,"a missing module gives no overall, other modules are kept");

// Joystick indicators of the pre check: a released joystick inside the deadzone is Center
Check(PsychomotorTesting.Core.JoystickState.Horizontal(2048)=="Center"&&PsychomotorTesting.Core.JoystickState.Horizontal(2048+120)=="Center"&&PsychomotorTesting.Core.JoystickState.Horizontal(2048-120)=="Center","deadzone is Center");
Check(PsychomotorTesting.Core.JoystickState.Horizontal(2048+140)=="Moving Right"&&PsychomotorTesting.Core.JoystickState.Horizontal(0)=="Moving Left"&&PsychomotorTesting.Core.JoystickState.Horizontal(4095)=="Moving Right","horizontal direction");
Check(PsychomotorTesting.Core.JoystickState.Vertical(2048-140)=="Moving Up"&&PsychomotorTesting.Core.JoystickState.Vertical(4095)=="Moving Down"&&PsychomotorTesting.Core.JoystickState.Vertical(2000)=="Center","vertical direction");
Console.WriteLine("Scoring self test passed.");
