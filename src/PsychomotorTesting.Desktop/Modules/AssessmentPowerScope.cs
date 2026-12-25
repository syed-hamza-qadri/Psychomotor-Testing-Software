using System.Runtime;
using System.Runtime.InteropServices;

namespace PsychomotorTesting.Desktop.Modules;

// Held for the whole assessment. Acquire and release on the same WPF UI thread. No global power-plan changes.
// 1. Keeps Windows and the screen awake (the console is not keyboard or mouse input, so Windows would think the PC is idle).
// 2. Asks Windows for a 1 ms timer step so screen timers fire on time during the test.
// 3. Asks the runtime to avoid long memory clean up pauses while a test is running.
internal sealed class AssessmentPowerScope : IDisposable
{
    private const uint Continuous=0x80000000, SystemRequired=0x1, DisplayRequired=0x2;
    [DllImport("kernel32.dll", ExactSpelling=true)]
    private static extern uint SetThreadExecutionState(uint flags);
    [DllImport("winmm.dll", ExactSpelling=true)]
    private static extern uint timeBeginPeriod(uint milliseconds);
    [DllImport("winmm.dll", ExactSpelling=true)]
    private static extern uint timeEndPeriod(uint milliseconds);
    private bool disposed, timerRaised;
    private GCLatencyMode previousLatency;
    private bool latencyChanged;
    private AssessmentPowerScope() { }
    internal static AssessmentPowerScope? TryAcquire()
    {
        if(SetThreadExecutionState(Continuous|SystemRequired|DisplayRequired)==0)return null;
        var scope=new AssessmentPowerScope();
        try{scope.timerRaised=timeBeginPeriod(1)==0;}catch(Exception ex) when (ex is DllNotFoundException||ex is EntryPointNotFoundException){}
        try
        {
            scope.previousLatency=GCSettings.LatencyMode;
            GCSettings.LatencyMode=GCLatencyMode.SustainedLowLatency;
            scope.latencyChanged=true;
        }
        catch(InvalidOperationException){}
        return scope;
    }
    public void Dispose()
    {
        if(disposed)return;
        disposed=true;
        if(SetThreadExecutionState(Continuous)==0)System.Diagnostics.Trace.TraceWarning("Could not clear assessment power request.");
        if(timerRaised)timeEndPeriod(1);
        if(latencyChanged){try{GCSettings.LatencyMode=previousLatency;}catch(InvalidOperationException){}}
    }
}
