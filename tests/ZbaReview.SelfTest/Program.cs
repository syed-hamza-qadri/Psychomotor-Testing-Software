using ZbaReview;
void Check(bool value,string message){if(!value)throw new Exception(message);}
for(int seed=0;seed<1000;seed++)
{
 var plan=Plan.Create(seed,false);
 Check(plan.Count==48,"Scored count");
 Check(plan.Select(t=>t.Number).SequenceEqual(Enumerable.Range(1,48)),"Trial numbering");
 Check(plan.GroupBy(t=>t.Path).Count()==3&&plan.GroupBy(t=>t.Path).All(g=>g.Count()==16),"Paths balanced");
 Check(plan.Take(24).All(t=>t.TimingOnly)&&plan.Skip(24).All(t=>!t.TimingOnly),"Phase 1 is 24 time only trials, phase 2 is 24 time and direction trials");
 foreach(var half in new[]{plan.Take(24),plan.Skip(24)})
  Check(half.GroupBy(t=>t.Path).Count()==3&&half.GroupBy(t=>t.Path).All(g=>g.Count()==8)&&half.GroupBy(t=>t.Heading).All(g=>g.Count()==3),"Each phase has 8 straight, 8 diagonal and 8 sinusoidal paths over all headings");
 Check(plan.Where(t=>t.Path==Shape.Straight).All(t=>t.Heading%2==0&&t.Drift==0)&&plan.Where(t=>t.Path==Shape.Diagonal).All(t=>t.Heading%2==1&&t.Drift!=0),"Straight uses axis headings, diagonal uses diagonal headings");
 Check(plan.GroupBy(t=>t.SpeedBand).Count()==3&&plan.GroupBy(t=>t.SpeedBand).All(g=>g.Count()>=14&&g.Count()<=18),"Speed bands about balanced");
 Check(plan.GroupBy(t=>t.Heading).Count()==8&&plan.GroupBy(t=>t.Heading).All(g=>g.Count()==6),"Headings balanced");
 Check(plan.Take(42).All(t=>!t.LateBoost)&&plan.Skip(42).Count(t=>t.LateBoost)>=2&&plan[^1].LateBoost&&plan[^1].SpeedBand==2,"Late speed progression");
 Check(plan.Count(t=>t.Vertical)>=18&&plan.Count(t=>t.Vertical)<=30,"Both axes used");
 Check(plan.SequenceEqual(Plan.Create(seed,false)),"Seed reproducibility");
 foreach(var t in plan.Concat(Plan.Create(seed,true)))
 {
  Check(t.HideSeconds>0 && t.HideSeconds<t.CrossingSeconds,"Hide before crossing");
  if(t.Path!=Shape.Sinusoidal)
  {
   var (sx,sy)=t.Screen(0);var (ex,ey)=t.Screen(1);
   for(int i=0;i<=100;i++)
   {
    var (px,py)=t.Screen(i/100.0);double k=i/100.0;
    Check(Math.Abs(px-(sx+k*(ex-sx)))<1e-8&&Math.Abs(py-(sy+k*(ey-sy)))<1e-8,"A straight or diagonal path is one straight line before and after hiding");
   }
   Check((t.Path==Shape.Diagonal)==(Math.Abs(ex-sx)>1&&Math.Abs(ey-sy)>1),"Diagonal moves on both axes, straight on one");
  }
  if(t.Path==Shape.Sinusoidal)
  {
   Check(t.Cycles*t.HideFraction>=3.2-1e-9&&t.Cycles*t.HideFraction<=3.45+1e-9,"Compact three-plus visible cycles");
   double wavelength=t.Travel/t.Cycles;
   Check(Math.Abs(t.Amplitude)>=Math.Min(t.Vertical?65:90,.46*wavelength)-1e-9&&Math.Abs(t.Amplitude)<=Math.Min(t.Vertical?65:90,.51*wavelength)+1e-9,"Compact proportional amplitude");
   double Residual(double f)=>t.Across(f)-(t.Offset+t.Drift*(f-.5));
   double period=1/t.Cycles;
   double omega=2*Math.PI*t.Cycles;
   double Slope(double f)=>t.Drift+t.Amplitude*omega*Math.Cos(t.Phase+omega*f);
   Check(Math.Abs(Slope(1))<1e-8,"Crossing is the end of the final hidden lobe");
   Check((1-t.HideFraction)*t.Cycles>=.65-1e-9&&(1-t.HideFraction)*t.Cycles<=.78+1e-9,"Hidden interval shorter than one wave");
   int reversals=0;
   double prior=Slope(t.HideFraction);
   for(int i=1;i<=999;i++)
   {
    double f=t.HideFraction+(1-t.HideFraction)*i/1000.0;
    double slope=Slope(f);
    if(slope*prior<0)reversals++;
    if(Math.Abs(slope)>1e-10)prior=slope;
   }
   Check(reversals==1,"One hidden reversal, no new upward/downward lobe before crossing");
   for(int i=0;i<=100;i++)
   {
    double f=t.HideFraction+(1-t.HideFraction)*i/100.0;
    Check(Math.Abs(Residual(f)-Residual(f-period))<1e-8,"Exact periodic continuation in hidden portion");
   }
  }
  if(t.Path==Shape.Diagonal)
  {
   for(int i=1;i<=100;i++)
    Check(Math.Sign(t.Across(i/100.0)-t.Across((i-1)/100.0))==Math.Sign(t.Drift),"Diagonal never reverses cross-axis direction");
  }
  Check(t.CrossingSeconds>=6&&t.CrossingSeconds<=16,"Time range");
  Check(t.Travel>=(t.Vertical?440:730),"Expanded movement field");
  Check(t.Direction is 1 or -1,"Valid motion axis");
  Check(Math.Abs(t.TruePosition)<t.MarkerLimit,"Crossing position reachable");
  for(int i=0;i<=100;i++)
  {
   var (x,y)=t.Screen(i/100.0);
   Check(x>=20&&x<=980&&y>=20&&y<=580,"Trajectory within canvas");
   Check(Math.Abs(t.Across(i/100.0))<t.MarkerLimit,"Position inside line span");
  }
  var exact=Plan.Score(t,t.CrossingSeconds,t.TimingOnly?null:t.TruePosition);
  Check(exact.TimeErrorS==0 && (t.TimingOnly?exact.PositionError==null:exact.PositionError==0) && exact.Status=="Complete","Exact response scoring");
  var early=Plan.Score(t,t.CrossingSeconds-.25,t.TruePosition+20);
  Check(Math.Abs(early.TimeErrorS!.Value+.25)<1e-9 && Math.Abs(early.PositionError!.Value-20)<1e-9,"Signed deviations");
  Check(Math.Abs(exact.HiddenS-(t.CrossingSeconds-t.HideSeconds))<1e-9&&exact.HiddenS>0&&Math.Abs(exact.LineLength-2*t.MarkerLimit)<1e-9&&exact.LineLength>0,"Hidden travel time and line length stored");
  Check(Plan.Score(t,null,null).TimeErrorS==null && Plan.Score(t,null,null).Status=="Incomplete","Timeout not fabricated");
 }
 var practice=Plan.Create(seed,true);
 Check(practice.Count==6&&practice.Take(2).All(x=>x.TimingOnly)&&practice.Skip(2).All(x=>!x.TimingOnly),"Practice sequence");
 Check(Math.Abs(Limits.TimeDeadlineSeconds-60)<1e-9&&Math.Abs(Limits.PositionSeconds-60)<1e-9&&Limits.PhaseTrials*2==Limits.ScoredTrials,"Limits");
}
Check(Plan.MedianAbsolute(new double?[]{-3,1,2,null})==2,"Median absolute signed errors");
Check(Plan.MedianAbsolute(new double?[]{-1,3})==2,"Even median");
Check(Plan.MedianAbsolute(new double?[]{null})==null,"No fabricated median");
Check(MarkerMotion.Tap(0,1,450)==2,"Fine tap");
Check(MarkerMotion.Tap(0,-1,260)==-2,"Reverse tap");
Check(MarkerMotion.Tap(449,1,450)==450,"Tap clamp");
Check(MarkerMotion.Hold(2,1,450,.20,.016)==2,"No held movement during tap delay");
Check(Math.Abs(MarkerMotion.Hold(2,1,450,.26,.016)-2.75)<1e-9,"Partial repeat frame");
Check(Math.Abs(MarkerMotion.Hold(2,1,450,.5,.016)-3.2)<1e-9,"Smooth repeat");
Check(MarkerMotion.Hold(2,1,450,3,3)==5.75,"Stalled frame is capped");
Check(MarkerMotion.Hold(-259,-1,260,.5,.05)==-260,"Hold clamp");
{
    // Saved progress: results survive a JSON round trip and the schedule is rebuilt identically from the seed.
    var plan=Plan.Create(2468,false);
    var rows=plan.Take(30).Select(t=>Plan.Score(t,t.CrossingSeconds+.1,t.TimingOnly?null:t.TruePosition+3)).ToList();
    var back=System.Text.Json.JsonSerializer.Deserialize<List<Result>>(System.Text.Json.JsonSerializer.Serialize(rows))!;
    Check(back.Count==30&&back.Zip(rows).All(x=>x.First.Trial==x.Second.Trial&&x.First.Status==x.Second.Status&&x.First.TimeErrorS==x.Second.TimeErrorS&&x.First.PositionError==x.Second.PositionError),"Saved ZBA results round trip");
    Check(rows.Select((r,i)=>r.Trial==plan[i].Number).All(x=>x),"Result numbers follow the schedule");
    var again=Plan.Create(2468,false);
    Check(again.Count==plan.Count&&again.Zip(plan).All(x=>x.First.Number==x.Second.Number&&x.First.Path==x.Second.Path&&x.First.Heading==x.Second.Heading&&x.First.CrossingSeconds==x.Second.CrossingSeconds),"ZBA schedule is rebuilt from the seed");
}
Console.WriteLine("PASS — 1000 schedules, eight headings, balance, slower trajectories, straight, diagonal and sine paths that continue unchanged after hiding, bounds, practice flow, scoring and medians.");
