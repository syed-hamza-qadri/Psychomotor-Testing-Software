using ZbaReview;
void Check(bool value,string message){if(!value)throw new Exception(message);}
for(int seed=0;seed<1000;seed++)
{
 var plan=Plan.Create(seed,false);
 Check(plan.Count==48,"Scored count");
 Check(plan.Select(t=>t.Number).SequenceEqual(Enumerable.Range(1,48)),"Trial numbering");
 Check(plan.GroupBy(t=>t.Path).Count()==3&&plan.GroupBy(t=>t.Path).All(g=>g.Count()==16),"Paths balanced");
 Check(plan.GroupBy(t=>t.SpeedBand).Count()==3&&plan.GroupBy(t=>t.SpeedBand).All(g=>g.Count()==16),"Speed bands balanced");
 Check(plan.GroupBy(t=>t.Heading).Count()==8&&plan.GroupBy(t=>t.Heading).All(g=>g.Count()==6),"Headings balanced");
 Check(plan.GroupBy(t=>t.Heading).All(g=>g.GroupBy(t=>t.Path).All(h=>h.Count()==2)&&g.GroupBy(t=>t.SpeedBand).All(h=>h.Count()==2)),"Heading/path/speed balance");
 Check(plan.Skip(36).Count(t=>t.SpeedBand==2)==8&&plan.Take(36).All(t=>!t.LateBoost)&&plan.Skip(36).Count(t=>t.LateBoost)==6&&plan[^1].LateBoost,"Late speed progression");
 Check(plan.Count(t=>t.Vertical)==24,"Axes balanced");
 Check(plan.SequenceEqual(Plan.Create(seed,false)),"Seed reproducibility");
 foreach(var t in plan.Concat(Plan.Create(seed,true)))
 {
  Check(t.HideSeconds>0 && t.HideSeconds<t.CrossingSeconds,"Hide before crossing");
  if(t.Path!=Shape.Sinusoidal) {
  Check((t.HideFraction-t.StraightFromFraction)*t.CrossingSeconds>=1,"Visible straight approach for at least one second");
  var (hx,hy)=t.Screen(t.HideFraction);
  var (sx,sy)=t.Screen(t.StraightFromFraction);
  for(int i=0;i<=100;i++)
  {
   double f=t.StraightFromFraction+(1-t.StraightFromFraction)*i/100.0;
   var (px,py)=t.Screen(f);
   double k=(f-t.StraightFromFraction)/(t.HideFraction-t.StraightFromFraction);
   Check(Math.Abs(px-(sx+k*(hx-sx)))<1e-8&&Math.Abs(py-(sy+k*(hy-sy)))<1e-8,"Constant heading and velocity before and after hiding");
  }
  }
  if(t.Path==Shape.Curve)
  {
   double a=t.StraightFromFraction;
   var mid=t.Across(a*.5);
   Check(Math.Abs(mid-(t.Across(0)+t.Across(a))*.5)>1,"Curvature is visible before straight approach");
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
  if(t.Drift!=0&&t.Path!=Shape.Sinusoidal)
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
  Check(Plan.Score(t,null,null).TimeErrorS==null && Plan.Score(t,null,null).Status=="Incomplete","Timeout not fabricated");
 }
 var practice=Plan.Create(seed,true);
 Check(practice.Count==6&&practice.Take(2).All(x=>x.TimingOnly)&&practice.Skip(2).All(x=>!x.TimingOnly),"Practice sequence");
 Check(plan.All(x=>!x.TimingOnly),"Both responses required for each scored trial");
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
Console.WriteLine("PASS — 1000 schedules, eight headings, balance, slower trajectories, visible curvature, predictable hidden motion, bounds, practice flow, scoring and medians.");
