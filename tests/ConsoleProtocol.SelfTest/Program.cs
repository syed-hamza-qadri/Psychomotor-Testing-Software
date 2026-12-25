using PsychomotorTesting.Desktop.Hardware;
using static PsychomotorTesting.Desktop.Hardware.ConsoleProtocol;
void Check(bool valid,string name){if(!valid)throw new Exception("FAIL: "+name);}
var names=new[]{"Red","Green","Blue","Yellow","White","AudioHigh","AudioLow","PedalL","PedalR"};
var expected=new[]{"RED","GREEN","BLUE","YELLOW","WHITE","AUDIOHIGH","AUDIOLOW","PEDALLEFT","PEDALRIGHT"};
for(int i=0;i<names.Length;i++)
{
    var press=Parse($"E,{names[i]},P,123456");
    Check(press.Type==Kind.Edge&&press.Name==expected[i]&&press.Down&&press.DeviceMicros==123456,names[i]+" press");
    var release=Parse($"E,{names[i]},R,4294967295");
    Check(release.Type==Kind.Edge&&release.Name==expected[i]&&!release.Down&&release.DeviceMicros==uint.MaxValue,names[i]+" release");
}
var j=Parse("J,2048,2070,345678");
Check(j.Type==Kind.Axis&&j.X==2048&&j.Y==2070&&j.DeviceMicros==345678,"joysticks");
Check(Parse("J,0,4095,0").Type==Kind.Axis,"axis boundaries and timestamp wrap");
Check(Parse("READY,EnduraLogics,v1.1").Type==Kind.Ready,"ready banner");
Check(Parse("FORMAT,E,<name>,<P|R>,<micros>").Type==Kind.Format,"event header");
Check(Parse("FORMAT,J,<x>,<y>,<micros>").Type==Kind.Format,"axis header");
foreach(var invalid in new[]{"E,Green,P","E,Green,X,123","E,Orange,P,123","E,Green,P,-1","E,Green,P,4294967296","J,4096,0,123","J,-1,0,123","J,1,2,not-time","J,1,2,3,4","J,1,2,3*00","READY,Unknown,v1.1","H","E,Green,P,123*FF"})
    Check(Parse(invalid).Type==Kind.Invalid,invalid);
Console.WriteLine("PASS: all nine mappings, press/release, joystick boundaries, timestamps and startup messages; malformed packets rejected.");

var permit=new PracticeConsoleCheck("ARSL-000001","COM4",12);
bool Reuse(string id="ARSL-000001",bool full=false,bool force=false,string port="COM4",long generation=12,bool fresh=true,long invalid=0,int seen=9)
    =>permit.CanReuse(id,full,force,port,generation,fresh,invalid,seen,9);
Check(Reuse(),"same-candidate practice reuses check");
Check(Reuse(port:"com4"),"port comparison");
Check(!Reuse(full:true),"full assessment always requires fresh check");
Check(!Reuse(force:true),"optional manual recheck");
Check(!Reuse(id:"ARSL-000002"),"different candidate");
Check(!Reuse(port:"COM5"),"different port");
Check(!Reuse(generation:13),"reconnect or interrupted stream");
Check(!Reuse(fresh:false),"stale connection");
Check(!Reuse(invalid:1),"protocol fault");
Check(!Reuse(seen:8),"incomplete button check");
Console.WriteLine("PASS: same-candidate practice precheck policy and mandatory full-assessment verification.");

// Recovery gate: every check must be freshly completed for the current connection.
bool Recover(bool fresh=true,long generation=13,long expected=13,long invalid=0,bool neutral=true,int seen=9,
    int x=2048,int y=2048,int minX=1000,int maxX=3000,int minY=1000,int maxY=3000)
    => RecoveryCheckPolicy.Ready(fresh,generation,expected,invalid,neutral,seen,9,x,y,minX,maxX,minY,maxY);
Check(Recover(),"verified replacement stream");
Check(!Recover(fresh:false),"disconnected");
Check(!Recover(generation:14),"second disconnect invalidates check");
Check(!Recover(invalid:1),"malformed stream");
Check(!Recover(neutral:false),"button held");
Check(!Recover(seen:8),"all nine controls required");
Check(!Recover(x:1200),"left joystick not centred");
Check(!Recover(y:2800),"right joystick not centred");
Check(!Recover(minX:1800),"left travel not checked");
Check(!Recover(maxY:2400),"right travel not checked");
Console.WriteLine("PASS: recovery checks require fresh matching generation, valid stream, all controls and complete joystick travel/neutral.");
