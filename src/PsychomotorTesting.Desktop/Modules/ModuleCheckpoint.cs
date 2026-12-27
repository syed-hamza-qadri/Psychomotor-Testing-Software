namespace PsychomotorTesting.Desktop.Modules;

// Progress of the module that is running. A module saves its state after each completed unit and,
// when the session is resumed, receives the last saved state back.
internal sealed class ModuleCheckpoint
{
    private readonly Action<string>? save;
    internal string? Resume{get;}
    internal ModuleCheckpoint(string? resume,Action<string>? save){Resume=string.IsNullOrEmpty(resume)?null:resume;this.save=save;}
    internal void Save(string json)=>save?.Invoke(json);
}

// Writes checkpoints in the background so a stimulus is never delayed by storage. Only the newest state is kept.
internal sealed class CheckpointWriter
{
    private readonly Action<string,string> sink;
    private readonly object gate=new();
    private (string Code,string Json)? pending;
    private bool running;
    internal CheckpointWriter(Action<string,string> sink){this.sink=sink;}
    internal void Post(string code,string json)
    {
        lock(gate){pending=(code,json);if(running)return;running=true;}
        Task.Run(Pump);
    }
    private void Pump()
    {
        while(true)
        {
            (string Code,string Json) item;
            lock(gate){if(pending is null){running=false;return;}item=pending.Value;pending=null;}
            try{sink(item.Code,item.Json);}
            catch(Exception ex){DiagnosticLog.Fault("checkpoint-write",ex);}
        }
    }
    internal async Task FlushAsync()
    {
        while(true)
        {
            lock(gate){if(!running&&pending is null)return;}
            await Task.Delay(20);
        }
    }
}

// Reasons offered when the operator ends a session. A valid reason keeps the session so it can be resumed.
internal static class EndReasons
{
    internal static readonly string[] All=["Candidate requested a break","Candidate unwell","Technical or timing issue","Operator ended review","Candidate withdrew","Invalid or accidental attempt","Other"];
    internal const int Default=3,OtherIndex=6;
    private static readonly string[] Resumable=["Candidate requested a break","Candidate unwell","Technical or timing issue","Other"];
    internal static bool CanResume(string? reason)=>reason is not null&&Resumable.Any(r=>reason.StartsWith(r,StringComparison.Ordinal));
}
