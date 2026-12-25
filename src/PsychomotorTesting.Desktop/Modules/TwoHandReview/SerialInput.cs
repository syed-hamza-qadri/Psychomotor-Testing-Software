using System.Collections.Concurrent;
using PsychomotorTesting.Desktop.Hardware;
namespace TwoHandReview;
internal sealed class SerialInput : IDisposable {
 public string Status=>ConsoleLink.Status;
 public bool Fresh=>ConsoleLink.Fresh;
 internal ConcurrentQueue<ConsoleLink.Axis> Samples=>ConsoleLink.AxisSamples;
 public bool TakeGreen(){bool down=false;while(ConsoleLink.Take(out var e))if(e is {Name:"GREEN",Down:true})down=true;return down;}
 public static string[] Ports()=>ConsoleLink.Ports();
 public void Connect(string name)=>ConsoleLink.Connect(name);
 public void Dispose()=>ConsoleLink.Clear();
}
