using TwoHandReview.Core;
static void Check(bool condition,string name)
{
    if(!condition)throw new Exception("FAIL: "+name);
    Console.WriteLine("PASS: "+name);
}
Check(Track.Points[0]==new Coord(780,401) && Track.Points[^1]==new Coord(316,426),"prototype endpoints");
Check(!Track.Outside(new Coord(780,300)) && Track.Outside(new Coord(760,300)),"17 px centre tolerance");
Check(Track.Axis(2048,2048)==0 && Track.Axis(2100,2048)==0 && Track.Axis(4095,2048)>.99,"ADC/deadzone");
var trial=new TrackingRun();
for(int i=0;i<20;i++)trial.Advance(.01,-1,0,0,2048);
Check(trial.Excursions==1 && trial.OutsideSeconds>0,"off-track entry and duration");
for(int i=0;i<20;i++)trial.Advance(.01,1,0,4095,2048);
Check(!trial.IsOutside && trial.Excursions==1,"return to track");
for(int i=0;i<20;i++)trial.Advance(.01,-1,0,0,2048);
Check(trial.Excursions==2,"second excursion");
var timeout=new TrackingRun();
string? status=null;
for(int i=0;i<(int)(Track.Limit*10)+20 && status==null;i++)status=timeout.Advance(.1,0,0,2048,2048);
Check(status=="TimedOut"&&Math.Abs(timeout.Elapsed-Track.Limit)<.00001,"time limit equals the cap constant");
var perfect=new TrackingRun();
string? completed=null;
for(int i=1;i<Track.Points.Length && completed==null;i++)
{
    var a=Track.Points[i-1];var b=Track.Points[i];var len=a.Distance(b);
    if(len==0)continue;
    int count=(int)Math.Ceiling(len/(Track.Speed*.01));
    for(int j=0;j<count && completed==null;j++)completed=perfect.Advance(len/(Track.Speed*count),(b.X-a.X)/len,(b.Y-a.Y)/len,2048,2048);
}
var p=perfect.Result(1,1,false,completed??"Missing",2048,2048);
Check(completed=="Completed"&&p.CoveragePct>=95&&p.Excursions==0,"full path and diagnostic coverage");
var baseRun=p with {TotalSeconds=40,OutsideSeconds=4,ErrorDurationPct=10,Excursions=5};
var later=p with {Run=10,TotalSeconds=30,OutsideSeconds=1.5,ErrorDurationPct=5,Excursions=3};
var improvement=ProgressMath.Compare(baseRun,later);
Check(improvement==new Improvement(25,5,2),"25% faster, 5 percentage-point error improvement, 2 fewer errors");
Check(ProgressMath.Compare(baseRun,later with {Status="TimedOut"}).TimeImprovementPct is null,"timeout exclusion");
Check(ProgressMath.Compare(baseRun,later with {CoveragePct=40}).TimeImprovementPct is null,"shortcut exclusion");
Check(ProgressMath.Compare(baseRun with {ErrorDurationPct=0},later).ErrorImprovementPoints==-5,"zero baseline error handled");

{
    // Saved progress: recorded runs, including their samples, survive a JSON round trip.
    var run=new TrackingRun();
    for(int i=0;i<40;i++)run.Advance(.05,1,0,3000,2048);
    var saved=new List<RunResult>{run.Result(1,1,false,"Completed",2048,2048,"")};
    var back=System.Text.Json.JsonSerializer.Deserialize<List<RunResult>>(System.Text.Json.JsonSerializer.Serialize(saved))!;
    Check(back.Count==1&&back[0].Run==1&&back[0].Status=="Completed"&&!back[0].Practice&&back[0].Samples.Count==saved[0].Samples.Count&&back[0].TotalSeconds==saved[0].TotalSeconds,"Saved Two-Hand runs round trip");
}
