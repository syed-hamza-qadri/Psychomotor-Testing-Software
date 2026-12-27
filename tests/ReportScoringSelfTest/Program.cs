using System.Text.Json;
using PsychomotorTesting.Core.Scoring;
using PsychomotorTesting.Desktop.Views.Preview;
using PsychomotorTesting.Infrastructure.Authentication;

// Checks ReportScoring with payloads shaped like the ones the five modules save.
int failures=0;
void Check(bool ok,string message){if(!ok){failures++;Console.WriteLine("FAIL: "+message);}else Console.WriteLine("PASS: "+message);}
string temp=Path.Combine(Path.GetTempPath(),"arsl-scoring-test-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(temp);
Environment.SetEnvironmentVariable("XDG_DATA_HOME",temp);
Environment.SetEnvironmentVariable("HOME",temp);

AssessmentModuleSummary M(string code,object payload,bool completed=true)=>new(code,completed,"x",JsonSerializer.Serialize(payload));
var runs=Enumerable.Range(1,10).Select(i=>new{Run=i,Attempt=1,Practice=false,TotalSeconds=40.0-i,ErrorDurationPct=5.0-i*0.2,Status="Completed"}).ToArray();
var dt=M("DT",new{input="Serial host receipt",scoredResults=new{Phases=new[]{new{Phase="Normal",Correct=126,Total=135},new{Phase="Stress",Correct=112,Total=135},new{Phase="Recovery",Correct=127,Total=135}}}});
var signal=M("SIGNAL",new{scored=new[]{1},metrics=new{Completed=240,Targets=40,Distractors=200,Hits=36,Misses=4,FalseAlarmTrials=4}});
var hand=M("2HAND",new{capSeconds=90.0,Runs=runs});
var zbaRows=Enumerable.Range(1,48).Select(i=>new{Trial=i,TimingOnly=i<=24,TimeErrorS=(double?)(i%2==0?0.5:-0.3),PositionError=i<=24?(double?)null:(double?)(i%3==0?-20.0:10.0)}).ToArray();
var zba=M("ZBA",new{test=zbaRows,metrics=new{timingGraceSeconds=60.0,positionSeconds=60.0}});
var cog=M("COG",new{scored=Enumerable.Range(1,200).Select(i=>new{Restarts=0}).ToArray(),metrics=new{Completed=200,Hits=70,CorrectRejections=110,Omitted=0,MeanSeconds=2.5,WorkingMinutes=8.3}});
var all=new[]{dt,signal,hand,zba,cog};

// Signal
double? d=ReportScoring.SignalDPrime(signal);
double? direct=SignalScoring.DPrime(36,40,4,200);
Check(d is not null&&direct is not null&&Math.Abs(d.Value-direct.Value)<1e-12&&Math.Round(d.Value,2)==3.23,"d prime from a saved Signal payload (36 hits, 4 false alarms) is 3.23");
Check(ReportScoring.SignalDPrime(M("SIGNAL",new{scored=(int[]?)null,metrics=new{Targets=40,Distractors=200,Hits=36,FalseAlarmTrials=4}}))is null,"practice Signal payload gives no d prime");
Check(ReportScoring.SignalDPrime(M("SIGNAL",new{scored=new[]{1},metrics=new{Targets=40,Distractors=200,Hits=36,FalseAlarmTrials=4}},completed:false))is null,"incomplete Signal gives no d prime");
Check(ReportScoring.SignalDPrime(M("SIGNAL",new{scored=new[]{1},metrics=new{Targets=40,Distractors=440,Hits=37,FalseAlarmTrials=2}}))is null,"a legacy 20 minute record is not graded");

// Two Hand
var result=ReportScoring.TwoHandOf(hand);
Check(result is not null&&result.Runs.Count==10&&result.Timeouts==0,"Two Hand ten runs evaluated");
var timedOut=M("2HAND",new{capSeconds=90.0,Runs=runs.Select(r=>r.Run==3?new{r.Run,r.Attempt,r.Practice,TotalSeconds=90.0,ErrorDurationPct=30.0,Status="TimedOut"}:r).ToArray()});
var timedOutResult=ReportScoring.TwoHandOf(timedOut);
Check(timedOutResult is not null&&timedOutResult.Timeouts==1&&timedOutResult.Runs[2].Seconds==90&&timedOutResult.Runs[2].ErrorPercent==100,"a timeout is kept as the cap and 100 % error");
Check(ReportScoring.TwoHandOf(M("2HAND",new{capSeconds=90.0,Runs=runs.Take(9).ToArray()}))is null,"nine runs give no result");
Check(ReportScoring.TwoHandOf(M("2HAND",new{Runs=runs}))is null,"a record without its time limit is not graded");
var interrupted=M("2HAND",new{capSeconds=90.0,Runs=runs.Concat([new{Run=3,Attempt=2,Practice=false,TotalSeconds=5.0,ErrorDurationPct=0.0,Status="Interrupted"}]).ToArray()});
Check(ReportScoring.TwoHandOf(interrupted) is not null&&Math.Abs(ReportScoring.TwoHandOf(interrupted)!.Runs[2].Seconds-ReportScoring.TwoHandOf(hand)!.Runs[2].Seconds)<1e-12,"an interrupted attempt is excluded");

// ZBA
var z=ReportScoring.ZbaOf(zba);
Check(z is not null&&z.TimeValid==48&&z.DirectionValid==24&&z.Mdt is not null&&z.Mdd is not null,"ZBA valid counts 48 and 24");
var missing24=M("ZBA",new{test=zbaRows.Select(r=>r.Trial<=10?new{r.Trial,r.TimingOnly,TimeErrorS=(double?)null,r.PositionError}:r).ToArray(),metrics=new{}});
Check(ReportScoring.ZbaOf(missing24)!.TimeValid==38,"missing time responses are counted");
Check(ReportScoring.ZbaOf(M("ZBA",new{test=zbaRows.Select(r=>new{r.Trial,TimingOnly=false,r.TimeErrorS,r.PositionError}).ToArray(),metrics=new{}}))is null,"a record of the earlier single phase form is not graded");

// COG
var c=ReportScoring.CogOf(cog);
Check(c is not null&&c.Accuracy==90&&c.Restarted==0,"COG accuracy 90 %");
Check(ReportScoring.CogOf(M("COG",new{metrics=new{Completed=199,Hits=70,CorrectRejections=110}}))is null,"fewer than 200 items give no accuracy");

// Report sections
var practice=ReportScoring.Combined(ReportScoring.Evaluate(all,"Practice"));
Check(practice.Summary=="Not applicable","practice session: overall score not applicable");
var noReference=ReportScoring.Combined(ReportScoring.Evaluate(all,"Full assessment"));
Check(noReference.Summary=="Not available"&&noReference.Status.Contains("no approved reference profile"),"no reference file: Not available, reason given ("+noReference.Status+")");
var missing=ReportScoring.Combined(ReportScoring.Evaluate(new[]{dt,signal,hand,zba},"Full assessment"));
Check(missing.Summary=="Not available"&&string.Join(" ",missing.Lines).Contains("Cognitrone"),"a missing module gives no partial grade");
var example=ReportScoring.Example();
Check(example.Summary.StartsWith("77.00 %")&&example.Summary.Contains("Grade B")&&example.Summary.Contains("Average"),"fictional example is 77.00 %, grade B");

// A reference file with 40 results per measure
string dir=Path.Combine(temp,"EnduraLogics","ARSL-Psychomotor","ReferenceData");Directory.CreateDirectory(dir);
var rnd=new Random(7);
double[] Values(double centre,double spread)=>Enumerable.Range(0,40).Select(_=>Math.Round(centre+(rnd.NextDouble()-.5)*spread,3)).ToArray();
var results=new Dictionary<string,double[]>{["DtNormal"]=Values(88,20),["DtStress"]=Values(80,20),["DtRecovery"]=Values(88,20),["SignalDPrime"]=Values(3,2),["TwoHandDuration"]=Values(40,20),["TwoHandError"]=Values(20,10),["ZbaMdt"]=Values(.8,.6),["ZbaMdd"]=Values(40,30),["CogAccuracy"]=Values(90,12)};
object Profile(bool approved=true,string version="EL-PILOT-2.0",string mode="Hardware console")=>new{version="set 1",normGroup="group 1",occupation="Operators",inputMode=mode,testForm=ScoringSpec.TestForm,scoringVersion=version,approved,approvedBy="Approver"};
void Write(object profile,object res)=>File.WriteAllText(Path.Combine(dir,"reference_results.json"),JsonSerializer.Serialize(new{profile,results=res}));
Write(Profile(),results);
var withReference=ReportScoring.Combined(ReportScoring.Evaluate(all,"Full assessment"));
Check(withReference.Summary.Contains("Grade")&&withReference.Summary.Contains("%"),"with an approved reference file the overall score and grade are shown ("+withReference.Summary+")");
Check(withReference.Status.Contains("EL-PILOT-2.0")&&withReference.Status.Contains("group 1")&&withReference.Status.Contains("set 1"),"scoring version, norm group and reference set are shown");
Check(withReference.Lines.Count(l=>l.Contains("| A")||l.Contains("| B")||l.Contains("| C"))==5+3+2+2,"every module and component row has a grade");
var lines=ReportScoring.ModuleLines("ZBA",zba,ReportScoring.Evaluate(all,"Full assessment"));
Check(lines.Any(l=>l.Contains("Valid responses"))&&lines.Any(l=>l.Contains("Signed timing bias"))&&lines.Any(l=>l.Contains("Score, ")),"ZBA lines show counts, bias and scores");
var cogLines=ReportScoring.ModuleLines("COG",cog,ReportScoring.Evaluate(all,"Full assessment"));
Check(cogLines.Any(l=>l.Contains("Decision speed remark: Good."))&&cogLines.Any(l=>l.Contains("Measured mean decision time")),"COG speed remark shown with the measured mean");
var lateCog=M("COG",new{scored=Enumerable.Range(1,200).Select(i=>new{Restarts=i==5?1:0}).ToArray(),metrics=new{Completed=200,Hits=70,CorrectRejections=110,Omitted=0,MeanSeconds=2.5,WorkingMinutes=8.3}});
Check(ReportScoring.ModuleLines("COG",lateCog,ReportScoring.Evaluate(new[]{dt,signal,hand,zba,lateCog},"Full assessment")).Any(l=>l.Contains("withheld")),"a restarted scored exposure withholds the speed remark");
Write(Profile(approved:false),results);
Check(ReportScoring.Combined(ReportScoring.Evaluate(all,"Full assessment")).Summary=="Not available","an unapproved profile gives no grade");
Write(Profile(version:"EL-PILOT-1.0"),results);
Check(ReportScoring.Combined(ReportScoring.Evaluate(all,"Full assessment")).Summary=="Not available","a profile of the old scoring version gives no grade");
Write(Profile(mode:"Keyboard"),results);
Check(ReportScoring.Combined(ReportScoring.Evaluate(all,"Full assessment")).Summary=="Not available","a profile of another input mode gives no grade");
var thin=new Dictionary<string,double[]>(results){["CogAccuracy"]=Values(90,12).Take(10).ToArray()};
Write(Profile(),thin);
Check(ReportScoring.Combined(ReportScoring.Evaluate(all,"Full assessment")).Summary=="Not available","a reference list with too few results is not accepted");
File.WriteAllText(Path.Combine(dir,"reference_results.json"),JsonSerializer.Serialize(new{version="old",results}));
var old=ReportScoring.Combined(ReportScoring.Evaluate(all,"Full assessment"));
Check(old.Summary=="Not available"&&old.Status.Contains("no approved reference profile")&&string.Join(" ",old.Lines).Contains("earlier scoring version"),"an old format file is refused with a reason");
File.WriteAllText(Path.Combine(dir,"reference_results.json"),"{ not json");
Check(ReportScoring.Combined(ReportScoring.Evaluate(all,"Full assessment")).Summary=="Not available","a broken reference file gives Not available, no crash");
try{Directory.Delete(temp,true);}catch{}
Console.WriteLine(failures==0?"Report scoring self test passed.":failures+" failure(s).");
return failures==0?0:1;
