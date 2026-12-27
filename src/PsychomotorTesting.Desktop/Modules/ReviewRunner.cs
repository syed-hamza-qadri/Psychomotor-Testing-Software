using System.Windows;
using System.Text.Json;
using System.Windows.Threading;
using PsychomotorTesting.Desktop.Views.Preview;
using PsychomotorTesting.Desktop.Hardware;
namespace PsychomotorTesting.Desktop.Modules;

internal static class ReviewRunner
{
    internal static ReviewModuleResult Run(Window owner,string code,bool full,int practiceRuns,bool console,long checkedGeneration,bool precheckReused=false,ModuleCheckpoint? checkpoint=null)
    {
        // Modal windows keep the authenticated workspace inaccessible while
        // candidate stimuli are visible. Each is disposed before the next starts.
        // A connection change between modules requires verification rather than
        // termination of the enclosing assessment.
        if(console)
        {
            while(!ConsoleLink.TryStartCapture(checkedGeneration))
            {
                var recovery=new ConsoleRecoveryDialog(owner);
                if(recovery.ShowDialog()!=true)return ReviewModuleResult.Create(code,false,"Console verification interrupted",new{input="Console",completed=false}) with {EndReason=recovery.Reason};
                checkedGeneration=recovery.VerifiedGeneration;precheckReused=false;
            }
        }
        var start=ConsoleLink.Get();
        var stopwatch=System.Diagnostics.Stopwatch.StartNew();
        try {
        var result=code switch
        {
            "DT"=>Open(owner,new global::DtReview.MainWindow(),w=>w.BeginIntegrated(full,console,checkpoint),w=>w.CaptureIntegrated(),console),
            "SIGNAL"=>Open(owner,new global::SignalReview.MainWindow(),w=>w.BeginIntegrated(full,console,checkpoint),w=>w.CaptureIntegrated(),console),
            "2HAND"=>Open(owner,new global::TwoHandReview.MainWindow(),w=>w.BeginIntegrated(full,practiceRuns,console,checkpoint),w=>w.CaptureIntegrated(),console),
            "ZBA"=>Open(owner,new global::ZbaReview.MainWindow(),w=>w.BeginIntegrated(full,console,checkpoint),w=>w.CaptureIntegrated(),console),
            "COG"=>Open(owner,new global::CogReview.MainWindow(),w=>w.BeginIntegrated(full,console,checkpoint),w=>w.CaptureIntegrated(),console),
            _=>throw new ArgumentOutOfRangeException(nameof(code))
        };
        var end=ConsoleLink.Get();
        using var raw=JsonDocument.Parse(result.Payload);
        if(console&&ConsoleLink.CaptureFault)result=result with {Completed=false,Summary="Console interrupted; verification not completed. "+result.Summary};
        return result with {VerifiedGeneration=console&&result.Completed&&!ConsoleLink.CaptureFault?end.Generation:-1,Payload=JsonSerializer.Serialize(new{release="hardware-review-v20",scoringVersion=PsychomotorTesting.Core.Scoring.ScoringSpec.Version,resumed=checkpoint?.Resume is not null,elapsedSeconds=Math.Round(stopwatch.Elapsed.TotalSeconds,1),precheck=console?(precheckReused?"Reused same-candidate practice check":"Fresh physical check"):"Keyboard acknowledgment",input=console?"Console":"Keyboard",port=console?start.Port:null,
            transport=console?"Timestamped CDC v1.1 115200; host receipt clock":"Keyboard host clock",connectionGenerationStart=console?start.Generation:0,
            connectionGenerationEnd=console?end.Generation:0,invalidMessages=console?ConsoleLink.CaptureInvalidMessages:0,physicalTimingValidated=false,practiceSkipped=result.PracticeSkipped,endReason=result.EndReason,consoleEvidence=console?ConsoleLink.CaptureEvidence():null,record=raw.RootElement})};
        }finally{ConsoleLink.EndCapture();}
    }
    private static ReviewModuleResult Open<T>(Window owner,T module,Action<T> begin,Func<T,ReviewModuleResult> capture,bool console) where T:Window
    {
        module.Owner=owner;module.ShowInTaskbar=false;
        var monitor=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
        bool recovering=false;
        monitor.Tick+=(_,_)=>{
            if(!console||recovering||!module.IsActive||!module.IsLoaded||ConsoleLink.Fresh||!ConsoleLink.CaptureFault)return;
            recovering=true;
            try
            {
                ModuleFlow.PauseForConnection(module);
                var recovery=new ConsoleRecoveryDialog(module);
                if(recovery.ShowDialog()==true)ModuleFlow.ResumeAfterConnection(module);
                else{ModuleFlow.MarkEnd(module,recovery.Reason);module.Close();}
            }
            finally{recovering=false;}
        };
        try
        {
            begin(module);if(console)monitor.Start();module.ShowDialog();
            var result=capture(module);var reason=ModuleFlow.Reason(module);
            return result with { Completed=result.Completed&&reason is null, PracticeSkipped=ModuleFlow.Skipped(module),EndReason=reason };
        }
        finally{monitor.Stop();if(module.IsLoaded&&module.IsVisible)module.Close();}
    }
}
