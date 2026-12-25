namespace PsychomotorTesting.Desktop.Hardware;

// The permit is deliberately memory-only and owned by the signed-in workspace.
// A fresh, error-free stream from the same port/generation is required.
internal sealed record PracticeConsoleCheck(string CandidateId,string Port,long Generation)
{
    internal bool IsCurrent(string port,long generation,bool fresh,long invalid,int seen,int required)=>
        fresh&&generation==Generation&&string.Equals(port,Port,StringComparison.OrdinalIgnoreCase)
        &&invalid==0&&seen==required;
    internal bool CanReuse(string candidateId,bool full,bool forceCheck,string port,long generation,
        bool fresh,long invalid,int seen,int required)=>
        !full&&!forceCheck&&candidateId==CandidateId&&IsCurrent(port,generation,fresh,invalid,seen,required);
}

internal static class RecoveryCheckPolicy
{
    internal static bool Ready(bool fresh,long generation,long expectedGeneration,long invalid,bool neutral,int seen,int required,
        int x,int y,int minX,int maxX,int minY,int maxY)
        => fresh&&generation==expectedGeneration&&invalid==0&&neutral&&seen==required
        &&x is >1600 and <2500&&y is >1600 and <2500
        &&minX<1600&&maxX>2500&&minY<1600&&maxY>2500;
}
