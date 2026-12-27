using System.Text.Json;
using PsychomotorTesting.Core.Scoring;
using PsychomotorTesting.Desktop.Views.Preview;
using PsychomotorTesting.Infrastructure.Authentication;

// Checks ReportScoring with payloads shaped like the ones the five modules save.
int failures=0;
void Check(bool ok,string message){if(!ok){failures++;Console.WriteLine("FAIL: "+message);}else Console.WriteLine("PASS: "+message);}

AssessmentModuleSummary M(string code,object payload,bool completed=true)=>new(code,completed,"x",JsonSerializer.Serialize(payload));
var runs=Enumerable.Range(1,10).Select(i=>new{Run=i,Attempt=1,Practice=false,TotalSeconds=40.0-i,ErrorDurationPct=5.0-i*0.2,Excursions=3,Status="Completed"}).ToArray();
var dt=M("DT",new{input="Serial host receipt",scoredResults=new{Phases=new[]{new{Phase="Normal",Correct=120,Total=135,Delayed=5,Incorrect=4,Missed=6,ExtraPresses=1},new{Phase="Stress",Correct=112,Total=135,Delayed=8,Incorrect=5,Missed=10,ExtraPresses=0},new{Phase="Recovery",Correct=127,Total=135,Delayed=3,Incorrect=2,Missed=3,ExtraPresses=2}}}});
var signal=M("SIGNAL",new{scored=new[]{1},metrics=new{Completed=240,Targets=40,Distractors=200,Hits=36,Misses=4,FalseAlarmTrials=4,FalseAlarmPresses=5,ExtraTargetPresses=1}});
var hand=M("2HAND",new{capSeconds=180.0,Runs=runs});
var zbaRows=Enumerable.Range(1,48).Select(i=>new{Trial=i,TimingOnly=i<=24,HideTimeS=3.0,ResponseTimeS=(double?)(i%2==0?3.0+4.5:3.0+3.7),HiddenS=4.0,LineLength=900.0,PositionError=i<=24?(double?)null:(double?)(i%3==0?-20.0:10.0)}).ToArray();
var zba=M("ZBA",new{test=zbaRows,metrics=new{timeDeadlineSeconds=60.0,positionSeconds=60.0}});
var cog=M("COG",new{scored=Enumerable.Range(1,200).Select(i=>new{Restarts=0}).ToArray(),metrics=new{Completed=200,Hits=76,CorrectRejections=116,Omitted=0,MeanSeconds=2.5,WorkingMinutes=8.3}});
var all=new[]{dt,signal,hand,zba,cog};

// DT
var d=ReportScoring.DtOf(dt);
Check(d is not null&&Math.Abs(d.Scores.Normal-100.0*120/135)<1e-9&&Grades.Round2(d.Scores.Normal)==88.89&&d.OnTime[1]==112,"DT phase scores from a saved payload (120 of 135 = 88.89)");
Check(ReportScoring.DtOf(M("DT",new{scoredResults=new{Phases=new[]{new{Phase="Normal",Correct=120,Total=100}}}}))is null,"a DT phase without 135 cues is not graded");

// Signal
var sg=ReportScoring.SignalOf(signal);
Check(sg is not null&&Math.Abs(sg.Score-88)<1e-9&&sg.ExtraPresses==6&&sg.Misses==4,"Signal score from a saved payload (36 hits, 4 false alarms) is 88");
Check(ReportScoring.SignalOf(M("SIGNAL",new{scored=(int[]?)null,metrics=new{Targets=40,Distractors=200,Hits=36,FalseAlarmTrials=4}}))is null,"practice Signal payload gives no score");
Check(ReportScoring.SignalOf(M("SIGNAL",new{scored=new[]{1},metrics=new{Targets=40,Distractors=200,Hits=36,FalseAlarmTrials=4}},completed:false))is null,"incomplete Signal gives no score");
Check(ReportScoring.SignalOf(M("SIGNAL",new{scored=new[]{1},metrics=new{Targets=40,Distractors=440,Hits=37,FalseAlarmTrials=2}}))is null,"a record of the earlier 20 minute test is not graded");

// Two Hand
var result=ReportScoring.TwoHandOf(hand);
Check(result is not null&&result.Runs.Count==10&&result.Timeouts==0,"Two Hand ten runs evaluated");
var timedOut=M("2HAND",new{capSeconds=180.0,Runs=runs.Select(r=>r.Run==3?new{r.Run,r.Attempt,r.Practice,TotalSeconds=180.0,ErrorDurationPct=30.0,r.Excursions,Status="TimedOut"}:r).ToArray()});
var timedOutResult=ReportScoring.TwoHandOf(timedOut);
Check(timedOutResult is not null&&timedOutResult.Timeouts==1&&timedOutResult.Runs[2].Score==0&&timedOutResult.Runs[2].Duration==0,"a timeout scores zero");
Check(ReportScoring.TwoHandOf(M("2HAND",new{capSeconds=180.0,Runs=runs.Take(9).ToArray()}))is null,"nine runs give no result");
var interrupted=M("2HAND",new{capSeconds=180.0,Runs=runs.Concat([new{Run=3,Attempt=2,Practice=false,TotalSeconds=5.0,ErrorDurationPct=0.0,Excursions=0,Status="Interrupted"}]).ToArray()});
Check(ReportScoring.TwoHandOf(interrupted) is not null&&Math.Abs(ReportScoring.TwoHandOf(interrupted)!.Runs[2].Score-ReportScoring.TwoHandOf(hand)!.Runs[2].Score)<1e-12,"an interrupted attempt is excluded");

// ZBA
var z=ReportScoring.ZbaOf(zba);
Check(z is not null&&z.Trials==48&&Math.Abs(z.Result.T1-(12*(100-100*0.5/4)+12*(100-100*0.3/4))/24)<1e-9,"ZBA time score from saved rows");
Check(z!.Result.D2>0&&z.Result.Final>0&&z.Result.PositionMissing==0,"ZBA direction score from saved rows");
var missing24=M("ZBA",new{test=zbaRows.Select(r=>r.Trial<=10?new{r.Trial,r.TimingOnly,r.HideTimeS,ResponseTimeS=(double?)null,r.HiddenS,r.LineLength,r.PositionError}:r).ToArray(),metrics=new{}});
Check(ReportScoring.ZbaOf(missing24)!.Result.TimeMissing==10,"missing time responses are counted and score zero");
Check(ReportScoring.ZbaOf(M("ZBA",new{test=zbaRows.Select(r=>new{r.Trial,TimingOnly=false,r.HideTimeS,r.ResponseTimeS,r.HiddenS,r.LineLength,r.PositionError}).ToArray(),metrics=new{}}))is null,"a record of the earlier single phase form is not graded");
Check(ReportScoring.ZbaOf(M("ZBA",new{test=zbaRows.Select(r=>new{r.Trial,r.TimingOnly,r.HideTimeS,r.ResponseTimeS,HiddenS=0.0,r.LineLength,r.PositionError}).ToArray(),metrics=new{}}))is null,"invalid geometry gives no ZBA score");

// COG
var c=ReportScoring.CogOf(cog);
Check(c is not null&&Math.Abs(c.Score-95.8333333333333)<1e-9&&c.Restarted==0,"COG score 95.83");
Check(ReportScoring.CogOf(M("COG",new{metrics=new{Completed=199,Hits=70,CorrectRejections=110}}))is null,"fewer than 200 items give no score");

// Report sections
var practice=ReportScoring.Combined(ReportScoring.Evaluate(all,"Practice"));
Check(practice.Summary=="Not applicable","practice session: overall score not applicable");
var full=ReportScoring.Combined(ReportScoring.Evaluate(all,"Full assessment"));
Check(full.Summary.Contains("Grade")&&full.Summary.Contains("%")&&full.Status.Contains("EL-PILOT-3.0")&&full.Status.Contains("Input mode"),"the overall score, grade, scoring version and input mode are shown ("+full.Summary+")");
Check(full.Lines.Count(l=>l.Contains("| A")||l.Contains("| B")||l.Contains("| C"))==5+3+2+4,"every module and component row has a grade");
var missing=ReportScoring.Combined(ReportScoring.Evaluate(new[]{dt,signal,hand,zba},"Full assessment"));
Check(missing.Summary=="Not available"&&string.Join(" ",missing.Lines).Contains("Cognitrone")&&string.Join(" ",missing.Lines).Contains("never calculated from fewer than five"),"a missing module gives no partial grade");
var example=ReportScoring.Example();
Check(example.Summary.StartsWith("77.00 %")&&example.Summary.Contains("Grade B")&&example.Summary.Contains("Average"),"fictional example is 77.00 %, grade B");
var lines=ReportScoring.ModuleLines("ZBA",zba,ReportScoring.Evaluate(all,"Full assessment"));
Check(lines.Any(l=>l.Contains("Missing responses"))&&lines.Any(l=>l.Contains("Signed time bias"))&&lines.Any(l=>l.Contains("Phase 2 direction (D2)")),"ZBA lines show counts, bias and component scores");
var cogLines=ReportScoring.ModuleLines("COG",cog,ReportScoring.Evaluate(all,"Full assessment"));
Check(cogLines.Any(l=>l.Contains("Decision speed remark: Good."))&&cogLines.Any(l=>l.Contains("Measured mean decision time")),"COG speed remark shown with the measured mean");
var lateCog=M("COG",new{scored=Enumerable.Range(1,200).Select(i=>new{Restarts=i==5?1:0}).ToArray(),metrics=new{Completed=200,Hits=76,CorrectRejections=116,Omitted=0,MeanSeconds=2.5,WorkingMinutes=8.3}});
Check(ReportScoring.ModuleLines("COG",lateCog,ReportScoring.Evaluate(new[]{dt,signal,hand,zba,lateCog},"Full assessment")).Any(l=>l.Contains("withheld")),"a restarted scored exposure withholds the speed remark");
var handLines=ReportScoring.ModuleLines("2HAND",hand,ReportScoring.Evaluate(all,"Full assessment"));
Check(handLines.Any(l=>l.Contains("Trainability"))&&handLines.Any(l=>l.Contains("Mean duration score (D)")),"Two Hand lines show trainability and component scores");
var lowSignal=M("SIGNAL",new{scored=new[]{1},metrics=new{Completed=240,Targets=40,Distractors=200,Hits=10,Misses=30,FalseAlarmTrials=4}});
Check(ReportScoring.Combined(ReportScoring.Evaluate(new[]{dt,lowSignal,hand,zba,cog},"Full assessment")).Lines.Any(l=>l.Contains("Areas requiring review: Signal Detection")),"a C module is flagged for review");
Console.WriteLine(failures==0?"Report scoring self test passed.":failures+" failure(s).");
return failures==0?0:1;
