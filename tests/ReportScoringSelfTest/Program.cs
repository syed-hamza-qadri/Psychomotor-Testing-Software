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
var runs=Enumerable.Range(1,10).Select(i=>new{Run=i,Attempt=1,Practice=false,Comparable=true,TotalSeconds=40.0-i,ErrorDurationPct=5.0-i*0.2,Status="Completed"}).ToArray();
var dt=M("DT",new{scoredResults=new{Phases=new[]{new{Phase="Normal",Correct=126,Total=135},new{Phase="Stress",Correct=112,Total=135},new{Phase="Recovery",Correct=127,Total=135}}}});
var signal=M("SIGNAL",new{scored=new[]{1},metrics=new{Completed=480,Targets=40,Distractors=440,Hits=37,Misses=3,FalseAlarmTrials=2}});
var hand=M("2HAND",new{Runs=runs});
var zba=M("ZBA",new{metrics=new{medianTimeS=0.72,medianPosition=36.0}});
var cog=M("COG",new{metrics=new{Completed=200,Correct=192,Accuracy=96.0}});
var all=new[]{dt,signal,hand,zba,cog};

double? d=ReportScoring.SignalDPrime(signal);
double? direct=SignalScoring.DPrime(37,40,2,440);
Check(d is not null&&direct is not null&&Math.Abs(d.Value-direct.Value)<1e-12,"d prime from a saved Signal payload equals the direct calculation ("+d?.ToString("0.000")+")");
Check(ReportScoring.SignalDPrime(M("SIGNAL",new{scored=(int[]?)null,metrics=new{Targets=40,Distractors=440,Hits=37,FalseAlarmTrials=2}}))is null,"practice Signal payload gives no d prime");
Check(ReportScoring.SignalDPrime(M("SIGNAL",new{scored=new[]{1},metrics=new{Targets=40,Distractors=440,Hits=37,FalseAlarmTrials=2}},completed:false))is null,"incomplete Signal gives no d prime");
Check(ReportScoring.SignalDPrime(M("SIGNAL",new{scored=new[]{1},metrics=new{Targets=39,Distractors=440,Hits=37,FalseAlarmTrials=2}}))is null,"wrong target count gives no d prime");

var means=ReportScoring.TwoHandMeansOf(hand);
Check(means is not null&&Math.Abs(means.MeanDurationSeconds-34.5)<1e-9&&Math.Abs(means.MeanErrorPercent-3.9)<1e-9,"Two Hand means of ten runs (34.5 s, 3.9 %)");
var nineRuns=M("2HAND",new{Runs=runs.Take(9).ToArray()});
Check(ReportScoring.TwoHandMeansOf(nineRuns)is null,"nine runs give no mean");
var retry=runs.Select(r=>r).ToList();
var withRetry=M("2HAND",new{Runs=runs.Concat([new{Run=3,Attempt=2,Practice=false,Comparable=true,TotalSeconds=10.0,ErrorDurationPct=1.0,Status="Completed"}]).ToArray()});
var retryMeans=ReportScoring.TwoHandMeansOf(withRetry);
Check(retryMeans is not null&&Math.Abs(retryMeans.MeanDurationSeconds-(34.5*10-37+10)/10)<1e-9,"a later attempt of a run replaces the earlier one");
Check(ReportScoring.TwoHandMeansOf(M("2HAND",new{Runs=runs.Select(r=>new{r.Run,r.Attempt,r.Practice,Comparable=r.Run!=4,r.TotalSeconds,r.ErrorDurationPct,r.Status}).ToArray()}))is null,"a run that is not comparable blocks the mean");

var practice=ReportScoring.Combined(all,"Practice");
Check(practice.Summary=="Not applicable","practice session: combined score not applicable");
var noReference=ReportScoring.Combined(all,"Full assessment");
Check(noReference.Summary=="Not available"&&noReference.Status.Contains("No validated reference data"),"no reference file: Not available, reason given ("+noReference.Status+")");
var missing=ReportScoring.Combined(new[]{dt,signal,hand,zba},"Full assessment");
Check(missing.Summary=="Not available"&&string.Join(" ",missing.Lines).Contains("Cognitrone"),"a missing module gives no partial grade");
var example=ReportScoring.Example();
Check(example.Summary.StartsWith("77.00 %")&&example.Summary.Contains("Grade B"),"fictional example is 77.00 %, grade B");

// A reference file with 40 results per measure.
string dir=Path.Combine(temp,"EnduraLogics","ARSL-Psychomotor","ReferenceData");Directory.CreateDirectory(dir);
var rnd=new Random(7);
double[] Values(double centre,double spread)=>Enumerable.Range(0,40).Select(_=>Math.Round(centre+(rnd.NextDouble()-.5)*spread,3)).ToArray();
var results=new Dictionary<string,double[]>{["DtAccuracy"]=Values(80,20),["SignalDPrime"]=Values(3,2),["TwoHandDuration"]=Values(40,20),["TwoHandError"]=Values(5,4),["ZbaMdt"]=Values(.8,.6),["ZbaMdd"]=Values(40,30),["CogAccuracy"]=Values(90,12)};
File.WriteAllText(Path.Combine(dir,"reference_results.json"),JsonSerializer.Serialize(new{version="test-reference",results}));
var withReference=ReportScoring.Combined(all,"Full assessment");
Check(withReference.Summary.Contains("Grade")&&withReference.Summary.Contains("%"),"with a reference file the combined score and grade are shown ("+withReference.Summary+")");
Check(withReference.Lines.Length==7&&withReference.Status.Contains("test-reference"),"five module scores and two notes listed, reference version shown");
var thin=new Dictionary<string,double[]>(results){["CogAccuracy"]=Values(90,12).Take(10).ToArray()};
File.WriteAllText(Path.Combine(dir,"reference_results.json"),JsonSerializer.Serialize(new{version="thin",results=thin}));
Check(ReportScoring.Combined(all,"Full assessment").Summary=="Not available","a reference list with too few results is not accepted");
File.WriteAllText(Path.Combine(dir,"reference_results.json"),"{ not json");
Check(ReportScoring.Combined(all,"Full assessment").Summary=="Not available","a broken reference file gives Not available, no crash");
try{Directory.Delete(temp,true);}catch{}
Console.WriteLine(failures==0?"Report scoring self test passed.":failures+" failure(s).");
return failures==0?0:1;
