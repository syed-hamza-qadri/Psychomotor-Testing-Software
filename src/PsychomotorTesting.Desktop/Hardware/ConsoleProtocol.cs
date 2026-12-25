using System.Globalization;

namespace PsychomotorTesting.Desktop.Hardware;

// Exact prototype firmware v1.1 wire format. The µs field is an unsigned
// 32-bit device clock, not a synchronized PC clock. Do not compare the two.
internal static class ConsoleProtocol
{
    internal enum Kind { Invalid, Ready, Format, Edge, Axis }
    internal readonly record struct Packet(Kind Type,string Name="",bool Down=false,int X=0,int Y=0,uint DeviceMicros=0);
    internal static readonly string[] Controls=["RED","GREEN","BLUE","YELLOW","WHITE","AUDIOLOW","AUDIOHIGH","PEDALLEFT","PEDALRIGHT"];
    internal static Packet Parse(string line)
    {
        if(line=="READY,EnduraLogics,v1.1")return new(Kind.Ready);
        if(line=="FORMAT,E,<name>,<P|R>,<micros>"||line=="FORMAT,J,<x>,<y>,<micros>")return new(Kind.Format);
        string[] fields=line.Split(',');
        if(fields.Length!=4||!uint.TryParse(fields[3],NumberStyles.None,CultureInfo.InvariantCulture,out uint micros))return default;
        if(fields[0]=="J"&&int.TryParse(fields[1],NumberStyles.None,CultureInfo.InvariantCulture,out int x)
            &&int.TryParse(fields[2],NumberStyles.None,CultureInfo.InvariantCulture,out int y)&&x is >=0 and <=4095&&y is >=0 and <=4095)
            return new(Kind.Axis,X:x,Y:y,DeviceMicros:micros);
        if(fields[0]=="E")
        {
            string name=fields[1].ToUpperInvariant() switch
            {
                "PEDALL"=>"PEDALLEFT",
                "PEDALR"=>"PEDALRIGHT",
                var n=>n
            };
            if(Controls.Contains(name)&&(fields[2] is "P" or "R"))
                return new(Kind.Edge,Name:name,Down:fields[2]=="P",DeviceMicros:micros);
        }
        return default;
    }
}
