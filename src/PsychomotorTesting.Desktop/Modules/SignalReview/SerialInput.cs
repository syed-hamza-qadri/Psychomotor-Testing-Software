using PsychomotorTesting.Desktop.Hardware;
namespace SignalReview;
internal record ConsoleEvent(string Name,bool Down,long Tick);
internal sealed class SerialInput : IDisposable {
 public string Status=>ConsoleLink.Status;
 public bool Fresh=>ConsoleLink.Fresh;
 public bool Neutral=>ConsoleLink.Neutral;
 public static string[] Ports()=>ConsoleLink.Ports();
 public bool Take(out ConsoleEvent? e){if(ConsoleLink.Take(out var edge)&&edge!=null){e=new(edge.Name,edge.Down,edge.Tick);return true;}e=null;return false;}
 public void Clear()=>ConsoleLink.Clear();
 public void Connect(string name)=>ConsoleLink.Connect(name);
 public void Dispose()=>ConsoleLink.Clear();
}
