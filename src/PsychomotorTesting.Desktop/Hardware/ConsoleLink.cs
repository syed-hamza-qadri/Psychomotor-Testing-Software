using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace PsychomotorTesting.Desktop.Hardware;

// Windows CDC serial connection. The prototype protocol is explicitly unframed;
// host receipt timestamps are not calibrated physical response times.
internal static class ConsoleLink
{
    internal record Edge(string Name,bool Down,long Tick,uint DeviceMicros);
    internal record Axis(int X,int Y,long Tick,uint DeviceMicros);
    internal record Snapshot(string Port,string Status,bool Fresh,bool Neutral,int X,int Y,string[] Seen,string[] Held,long Invalid,long Generation);
    private static readonly object Gate=new();
    private static readonly ConcurrentQueue<Edge> Edges=new();
    internal static readonly ConcurrentQueue<Axis> AxisSamples=new();
    private static readonly HashSet<string> Held=new(),Seen=new(),Pressed=new();
    internal static readonly string[] Controls=ConsoleProtocol.Controls;
    private static CancellationTokenSource? stop;
    private static Task? worker;
    private static string port="", status="Console not connected";
    private static long last,invalid,generation,invalidTotal,captureInvalidStart;
    private static int x=2048,y=2048;
    private static bool capture,connected,captureFault;
    private static uint? firstDeviceAxisMicros,lastDeviceAxisMicros;
    private static long axisCount,droppedTrace;
    private static readonly List<Edge> EdgeTrace=new();
    private static readonly List<object> CaptureInterruptions=new(),CaptureRecoveries=new(),CaptureTolerated=new();
    // The firmware sends joystick data every 10 ms. A real cable pull is seen at once by the read error.
    // This window only catches a silent stall, so it is wide enough to ignore short Windows delays.
    private const double StallSeconds=2.0;
    private static bool RawFresh()=>connected&&last!=0&&Stopwatch.GetElapsedTime(last).TotalSeconds<StallSeconds;
    private static void MarkFault(string reason)
    {
        // All callers hold Gate. Never admit input until operator verification.
        if(!capture||captureFault)return;
        captureFault=true;
        CaptureInterruptions.Add(new{reason,port,generation,hostTick=Stopwatch.GetTimestamp(),edgeOffset=EdgeTrace.Count,axisCount});
        Seen.Clear();Pressed.Clear();Clear();
    }
    // A damaged line is dropped and recorded in the evidence. It never stops a test.
    private static void InvalidMessage(){invalidTotal++;if(capture)Tolerate("Invalid console message");}
    private static void Tolerate(string reason)
    {
        // All callers hold Gate.
        if(CaptureTolerated.Count<200)CaptureTolerated.Add(new{reason,port,generation,hostTick=Stopwatch.GetTimestamp(),edgeOffset=EdgeTrace.Count,axisCount});
    }
    internal static long CaptureInvalidMessages {get{lock(Gate)return invalidTotal-captureInvalidStart;}}

    internal static object CaptureEvidence()
    {
        lock(Gate)return new{hostTickFrequency=Stopwatch.Frequency,axisCount,firstDeviceAxisMicros,lastDeviceAxisMicros,
            captureFault,droppedTrace,invalidMessages=invalidTotal-captureInvalidStart,interruptions=CaptureInterruptions.ToArray(),recoveries=CaptureRecoveries.ToArray(),toleratedAnomalies=CaptureTolerated.ToArray(),buttonEvents=EdgeTrace.ToArray()};
    }
    internal static string[] Ports()
    {
        using var key=Registry.LocalMachine.OpenSubKey(@"HARDWARE\DEVICEMAP\SERIALCOMM");
        return key?.GetValueNames().Select(n=>key.GetValue(n) as string).OfType<string>()
            .Where(ValidPort).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n=>n).ToArray()??[];
    }
    private static bool ValidPort(string n)=>n.StartsWith("COM",StringComparison.OrdinalIgnoreCase)&&int.TryParse(n.AsSpan(3),out var no)&&no>0&&no<=65535;
    internal static Snapshot Get()
    {
        lock(Gate)
        {
            bool fresh=RawFresh();
            if(!fresh)MarkFault("Console input stream interrupted");
            if(capture&&captureFault)fresh=false;
            return new(port,capture&&captureFault?"Console interrupted — awaiting recovery":fresh?"Console connected":status=="Console connected"?"Waiting for input stream":status,fresh,Held.Count==0,x,y,Seen.ToArray(),Held.ToArray(),invalid,generation);
        }
    }
    internal static bool CaptureFault {get{lock(Gate)return captureFault;}}
    internal static bool Fresh
    {
        get{lock(Gate){bool fresh=RawFresh();
            if(!fresh)MarkFault("Console input stream interrupted");return fresh&&(!capture||!captureFault);}}
    }
    // Raw state for diagnostics only. Normal module input stays gated by captureFault.
    internal static Snapshot GetRecovery()
    {
        lock(Gate)
        {
            bool fresh=RawFresh();
            if(!fresh)MarkFault("Console input stream interrupted");
            return new(port,fresh?"Console connected — verification required":status,fresh,Held.Count==0,x,y,Seen.ToArray(),Held.ToArray(),invalid,generation);
        }
    }
    internal static bool BeginRecoveryCheck(long expectedGeneration)
    {
        lock(Gate)
        {
            if(!RawFresh()||generation!=expectedGeneration||(capture&&!captureFault))return false;
            Seen.Clear();Pressed.Clear();Clear();return true;
        }
    }
    internal static bool TryCompleteRecovery(long expectedGeneration,int minX,int maxX,int minY,int maxY)
    {
        lock(Gate)
        {
            if(capture&&!captureFault)return false;
            if(!RecoveryCheckPolicy.Ready(RawFresh(),generation,expectedGeneration,invalid,Held.Count==0,Seen.Count,Controls.Length,x,y,minX,maxX,minY,maxY))return false;
            Clear();
            if(capture)
            {
                CaptureRecoveries.Add(new{port,generation,hostTick=Stopwatch.GetTimestamp(),edgeOffset=EdgeTrace.Count,axisCount});
                captureFault=false;
            }
            return true;
        }
    }
    internal static bool Neutral{get{lock(Gate){_=Fresh;return Held.Count==0;}}}
    internal static string Status=>Get().Status;
    internal static bool Take(out Edge? e)=>Edges.TryDequeue(out e);
    internal static void Clear(){lock(Gate){while(Edges.TryDequeue(out _)){}while(AxisSamples.TryDequeue(out _)){}}}
    internal static void ResetDiagnosticEvidence()
    {
        lock(Gate)
        {
            if(capture)throw new InvalidOperationException("Cannot reset checks during a module.");
            Seen.Clear();Pressed.Clear();
        }
    }
    internal static bool TryStartCapture(long expectedGeneration)
    {
        lock(Gate)
        {
            if(capture||!connected||last==0||Stopwatch.GetElapsedTime(last).TotalSeconds>=StallSeconds||
                generation!=expectedGeneration||Held.Count!=0||Seen.Count!=Controls.Length||invalid!=0||(x is <=1600 or >=2500)||(y is <=1600 or >=2500))return false;
            Clear();capture=true;captureFault=false;firstDeviceAxisMicros=lastDeviceAxisMicros=null;
            axisCount=droppedTrace=0;captureInvalidStart=invalidTotal;EdgeTrace.Clear();CaptureInterruptions.Clear();CaptureRecoveries.Clear();CaptureTolerated.Clear();return true;
        }
    }
    internal static void EndCapture(){lock(Gate){if(captureFault){generation++;Seen.Clear();Pressed.Clear();}capture=false;captureFault=false;Clear();EdgeTrace.Clear();CaptureInterruptions.Clear();CaptureRecoveries.Clear();CaptureTolerated.Clear();}}
    private static readonly object LinkOperation=new();
    // Operator-selected COM port recovery preserves the current capture and its
    // interruption history. The old worker must stop before a replacement starts.
    internal static void SwitchRecoveryPort(string name)
    {
        if(!ValidPort(name))throw new ArgumentException("Select a valid serial port.");
        lock(LinkOperation)
        {
            Task? old;CancellationTokenSource? cancel;
            lock(Gate)
            {
                if(capture&&!captureFault)throw new InvalidOperationException("Pause the capture before changing ports.");
                old=worker;cancel=stop;cancel?.Cancel();
            }
            if(old!=null&&!old.Wait(2000))throw new InvalidOperationException("Console is still closing. Retry.");
            lock(Gate)
            {
                if(capture&&!captureFault)throw new InvalidOperationException("Capture changed.");
                cancel?.Dispose();connected=false;last=0;generation++;port=name;status="Connecting";
                invalid=0;Seen.Clear();Pressed.Clear();Held.Clear();Clear();
                stop=new();var token=stop.Token;worker=Task.Run(()=>Loop(name,token));
            }
        }
    }
    internal static void Connect(string name)
    {lock(LinkOperation){ConnectCore(name);}}
    private static void ConnectCore(string name)
    {
        if(!ValidPort(name))throw new ArgumentException("Select a valid serial port.");
        Disconnect();
        lock(Gate)
        {
            port=name;status="Connecting";invalid=0;Seen.Clear();Pressed.Clear();Held.Clear();
            stop=new();var token=stop.Token;worker=Task.Run(()=>Loop(name,token));
        }
    }
    internal static void Disconnect()
    {lock(LinkOperation){DisconnectCore();}}
    private static void DisconnectCore()
    {
        Task? old;CancellationTokenSource? cancel;
        lock(Gate){cancel=stop;old=worker;cancel?.Cancel();}
        if(old!=null&&!old.Wait(2000))throw new InvalidOperationException("Console is still closing. Wait before reconnecting.");
        lock(Gate){cancel?.Dispose();stop=null;worker=null;connected=false;last=0;port="";status="Console not connected";capture=false;Held.Clear();Seen.Clear();Pressed.Clear();Clear();}
    }
    private static void Loop(string name,CancellationToken token)
    {
        while(!token.IsCancellationRequested)
        {
            try
            {
                using var handle=CreateFile(@"\\.\"+name,0xC0000000,0,IntPtr.Zero,3,0,IntPtr.Zero);
                if(handle.IsInvalid)throw new IOException("Port unavailable");
                var dcb=new Dcb{Length=(uint)Marshal.SizeOf<Dcb>()};
                if(!GetCommState(handle,ref dcb))throw new IOException("Port configuration unavailable");
                dcb.Baud=115200;dcb.Flags=0x1011;dcb.ByteSize=8;dcb.Parity=0;dcb.StopBits=0;
                if(!SetCommState(handle,ref dcb))throw new IOException("Port configuration failed");
                var timeouts=new Timeouts{ReadInterval=uint.MaxValue,ReadMultiplier=uint.MaxValue,ReadConstant=100};
                if(!SetCommTimeouts(handle,ref timeouts))throw new IOException("Port timeout configuration failed");
                if(!PurgeComm(handle,0x0008))throw new IOException("Port buffer reset failed");
                lock(Gate){connected=true;last=0;generation++;invalid=0;status="Waiting for input stream";Clear();Pressed.Clear();Seen.Clear();Held.Clear();}
                long opened=Stopwatch.GetTimestamp();
                var buf=new byte[256];var line=new System.Text.StringBuilder(96);bool discard=true; // first line may be partial after PurgeComm
                while(!token.IsCancellationRequested)
                {
                    if(!ReadFile(handle,buf,(uint)buf.Length,out uint count,IntPtr.Zero))throw new IOException("Port disconnected");
                    for(int i=0;i<count;i++)
                    {
                        char c=(char)buf[i];
                        if(c=='\n')
                        {
                            if(!discard&&line.Length>0)Parse(line.ToString().Trim(),Stopwatch.GetTimestamp());
                            line.Clear();discard=false;
                        }
                        else if(c!='\r'&&!discard)
                        {
                            if(c<32||c>126||line.Length>=96){discard=true;lock(Gate){InvalidMessage();}}
                            else line.Append(c);
                        }
                    }
                    lock(Gate)
                    {
                        if(Stopwatch.GetElapsedTime(last!=0?last:opened).TotalSeconds>=3)throw new IOException("Input stream stopped");
                    }
                }
            }
            catch(Exception){lock(Gate)status="Console not connected — reconnecting";}
            finally{lock(Gate){connected=false;last=0;MarkFault("Console disconnected");Clear();}}
            if(token.WaitHandle.WaitOne(800))break;
        }
    }
    private static void Parse(string line,long tick)
    {
        var packet=ConsoleProtocol.Parse(line);
        lock(Gate)
        {
            switch(packet.Type)
            {
                case ConsoleProtocol.Kind.Ready:
                    // A boot banner in an already active stream indicates a reset.
                    if(last!=0)throw new IOException("Console restarted");
                    return;
                case ConsoleProtocol.Kind.Format:
                    return;
                case ConsoleProtocol.Kind.Axis:
                    if(last!=0&&Stopwatch.GetElapsedTime(last).TotalSeconds>=StallSeconds)
                    {
                        MarkFault("Console stream timing gap");
                        generation++;Seen.Clear();Pressed.Clear();Held.Clear();Clear();
                    }
                    x=packet.X;y=packet.Y;last=tick;status="Console connected";
                    if(capture&&!captureFault)
                    {
                        firstDeviceAxisMicros??=packet.DeviceMicros;lastDeviceAxisMicros=packet.DeviceMicros;axisCount++;
                        AxisSamples.Enqueue(new(x,y,tick,packet.DeviceMicros));
                        while(AxisSamples.Count>300)AxisSamples.TryDequeue(out _);
                    }
                    return;
                case ConsoleProtocol.Kind.Edge:
                    var n=packet.Name;bool down=packet.Down;
                    if(down){Pressed.Add(n);if(!Held.Add(n))return;}
                    else{if(Pressed.Remove(n))Seen.Add(n);if(!Held.Remove(n))return;}
                    if(capture&&!captureFault)
                    {
                        if(!RawFresh()){MarkFault("Console edge received without fresh stream");return;}
                        if(Edges.Count>=256)throw new IOException("Input queue overflow");
                        var edge=new Edge(n,down,tick,packet.DeviceMicros);
                        Edges.Enqueue(edge);
                        if(EdgeTrace.Count<16384)EdgeTrace.Add(edge);else droppedTrace++;
                    }
                    return;
                default:
                    InvalidMessage();
                    return;
            }
        }
    }
    [StructLayout(LayoutKind.Sequential)] private struct Dcb
    {
        public uint Length,Baud,Flags;public ushort Reserved,XonLimit,XoffLimit;
        public byte ByteSize,Parity,StopBits;public sbyte Xon,Xoff,Error,Eof,Event;public ushort Reserved1;
    }
    [StructLayout(LayoutKind.Sequential)] private struct Timeouts{public uint ReadInterval,ReadMultiplier,ReadConstant,WriteMultiplier,WriteConstant;}
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] private static extern SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
    [DllImport("kernel32.dll",SetLastError=true)] private static extern bool GetCommState(SafeFileHandle h,ref Dcb d);
    [DllImport("kernel32.dll",SetLastError=true)] private static extern bool SetCommState(SafeFileHandle h,ref Dcb d);
    [DllImport("kernel32.dll",SetLastError=true)] private static extern bool SetCommTimeouts(SafeFileHandle h,ref Timeouts t);
    [DllImport("kernel32.dll",SetLastError=true)] private static extern bool PurgeComm(SafeFileHandle h,uint flags);
    [DllImport("kernel32.dll",SetLastError=true)] private static extern bool ReadFile(SafeFileHandle h,[Out] byte[] bytes,uint length,out uint read,IntPtr overlapped);
}
