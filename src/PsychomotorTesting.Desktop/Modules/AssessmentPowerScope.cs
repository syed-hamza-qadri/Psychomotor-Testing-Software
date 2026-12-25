using System.Runtime.InteropServices;

namespace PsychomotorTesting.Desktop.Modules;

// Acquire and release on the same WPF UI thread. No global power-plan changes.
internal sealed class AssessmentPowerScope : IDisposable
{
    private const uint Continuous=0x80000000, SystemRequired=0x1, DisplayRequired=0x2;
    [DllImport("kernel32.dll", ExactSpelling=true)]
    private static extern uint SetThreadExecutionState(uint flags);
    private bool disposed;
    private AssessmentPowerScope() { }
    internal static AssessmentPowerScope? TryAcquire()
        => SetThreadExecutionState(Continuous|SystemRequired|DisplayRequired)==0?null:new AssessmentPowerScope();
    public void Dispose()
    {
        if(disposed)return;
        disposed=true;
        if(SetThreadExecutionState(Continuous)==0)System.Diagnostics.Trace.TraceWarning("Could not clear assessment power request.");
    }
}
